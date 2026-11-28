"""Structured-file checks used by the Bash verification entry points."""

import argparse
import hashlib
import json
import re
import shutil
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from urllib.parse import unquote
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[1]


def package_version() -> str:
    version = ET.parse(ROOT / "Directory.Build.props").findtext(".//Version")
    if not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?", version or ""):
        raise ValueError("Expected a concrete package version in Directory.Build.props.")
    return version


def code_blocks(content: str, language: str) -> list[str]:
    return re.findall(
        r"^```" + re.escape(language) + r"[^\S\n]*\n(.*?)^```[^\S\n]*$",
        content,
        re.MULTILINE | re.DOTALL,
    )


def without_code(content: str) -> str:
    return re.sub(r"^```[^\n]*\n.*?^```[^\S\n]*$", "", content, flags=re.MULTILINE | re.DOTALL)


def heading_anchors(path: Path) -> list[str]:
    content = without_code(path.read_text(encoding="utf-8"))
    headings = re.findall(r"^#{1,6}\s+(.+?)\s*#*$", content, re.MULTILINE)
    anchors = []
    for heading in headings:
        plain_heading = re.sub(r"[^\w\-\s]", "", heading.lower())
        anchors.append(re.sub(r"\s", "-", plain_heading))
    return anchors


def check_local_link(source: Path, target: str) -> None:
    location, _, anchor = target.partition("#")
    relative = unquote(location.split("?", 1)[0])
    resolved = (source.parent / relative).resolve() if relative else source
    if not resolved.exists():
        raise ValueError(f"Broken link in {source}: {target}")
    if anchor and resolved.suffix == ".md" and unquote(anchor) not in heading_anchors(resolved):
        raise ValueError(f"Broken heading link in {source}: {target}")


def check_links() -> None:
    checked = 0
    documents = [ROOT / "README.md", *sorted((ROOT / "docs").rglob("*.md"))]
    link_pattern = r"!?\[[^\]]*\]\((<[^>]+>|[^\s)]+)(?:\s+[^)]*)?\)"
    for path in documents:
        content = without_code(path.read_text(encoding="utf-8"))
        for target in re.findall(link_pattern, content):
            target = target.strip("<>")
            if re.match(r"[a-zA-Z][a-zA-Z0-9+.-]*:|//", target):
                continue
            check_local_link(path, target)
            checked += 1
    print(f"Verified {checked} local documentation links, including heading targets.")


def check_package(archive: zipfile.ZipFile) -> None:
    required = {
        "lib/net10.0/Talgha.SlotEngine.dll",
        "lib/net10.0/Talgha.SlotEngine.xml",
        "README.md",
        "global.json",
        "docs/reference-vectors.json",
        "docs/math/gin-and-sunrise-exact.json",
        "scripts/analyze-gin-and-sunrise.py",
        "samples/TutorialExample.cs",
        "samples/GinAndSunriseGame.json",
        "samples/PaylineGame.json",
    }
    required.update(path.relative_to(ROOT).as_posix() for path in (ROOT / "docs").rglob("*.md"))
    entries = set(archive.namelist())
    for name in sorted(required):
        if name not in entries or archive.getinfo(name).file_size == 0:
            raise ValueError(f"NuGet package is missing or has empty {name}.")
    obsolete = r"(^|/)history/|(^|/)(DemoGames|CustomMultiplierExample)\.cs$|(^|/)(CascadingGame|CollectedSymbolsGame|FirstGame|FiveReelGame)\.json$"
    if any(re.search(obsolete, name) for name in entries):
        raise ValueError("NuGet package contains obsolete files.")
    if (
        len([name for name in entries if name.startswith("samples/") and name.endswith(".json")])
        != 2
    ):
        raise ValueError("NuGet package must contain exactly the two current JSON samples.")
    print(
        "Verified NuGet package contents: library, XML API documentation, current guides and samples."
    )


def write_text(path: Path, content: str) -> None:
    path.write_text(content, encoding="utf-8", newline="\n")


def host_project(reference: str) -> str:
    return f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>{reference}</ItemGroup>
</Project>
"""


def prepare_examples(work: Path) -> None:
    version = package_version()
    with zipfile.ZipFile(ROOT / f"artifacts/Talgha.SlotEngine.{version}.nupkg") as archive:
        check_package(archive)
        (work / "global.json").write_bytes(archive.read("global.json"))
        feed = escape(str(ROOT / "artifacts"), {'"': "&quot;"})
        write_text(
            work / "NuGet.Config",
            f"<configuration><packageSources><clear />"
            f'<add key="verified-package" value="{feed}" /></packageSources></configuration>\n',
        )
        programs = code_blocks((ROOT / "docs/integration.md").read_text(encoding="utf-8"), "csharp")
        if len(programs) != 2:
            raise ValueError("Expected both complete C# programs in integration.md.")
        for index, program in enumerate(programs):
            host = work / f"Host{index}"
            host.mkdir()
            write_text(
                host / "Host.csproj",
                host_project(
                    f'<PackageReference Include="Talgha.SlotEngine" Version="{version}" />'
                ),
            )
            write_text(host / "Program.cs", program)
            if index == 0:
                (host / "TutorialExample.cs").write_bytes(
                    archive.read("samples/TutorialExample.cs")
                )
            (host / "PaylineGame.json").write_bytes(archive.read("samples/PaylineGame.json"))
    reference = (ROOT / "docs/configuration-reference.md").read_text(encoding="utf-8")
    packages = [block for block in code_blocks(reference, "json") if '"schemaVersion"' in block]
    if len(packages) != 1:
        raise ValueError("Expected one complete JSON package in configuration-reference.md.")
    write_text(work / "DocumentedGame.json", packages[0])


def prepare_replay(package: Path, work: Path) -> None:
    with zipfile.ZipFile(package) as archive:
        games = [
            name
            for name in archive.namelist()
            if re.fullmatch(r"samples/[^/]+\.json", name)
            and json.loads(archive.read(name))["gameId"] == "gin-and-sunrise"
        ]
        if len(games) != 1:
            raise ValueError("Expected one Gin & Sunrise package.")
        (work / "Talgha.SlotEngine.dll").write_bytes(
            archive.read("lib/net10.0/Talgha.SlotEngine.dll")
        )
        (work / "game.json").write_bytes(archive.read(games[0]))
    shutil.copyfile(ROOT / "scripts/release-replay.cs", work / "Program.cs")
    shutil.copyfile(ROOT / "global.json", work / "global.json")
    write_text(
        work / "ReleaseReplay.csproj",
        host_project(
            '<Reference Include="Talgha.SlotEngine"><HintPath>Talgha.SlotEngine.dll</HintPath></Reference>'
        ),
    )


def save_replay(package: Path, work: Path, evidence: Path) -> None:
    report = json.loads((work / "recovery.json").read_text(encoding="utf-8"))
    if report.get("passed") is not True:
        raise ValueError("Recovery did not return a successful report.")
    for key, path in [
        ("packageSha256", package),
        ("dllSha256", work / "Talgha.SlotEngine.dll"),
        ("gameJsonSha256", work / "game.json"),
    ]:
        report[key] = hashlib.sha256(path.read_bytes()).hexdigest().upper()
    evidence.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(work / "checkpoint.json", evidence / "checkpoint.json")
    write_text(evidence / "report.json", json.dumps(report, indent=2) + "\n")


def cleanup(work: Path, prefix: str) -> None:
    # Only remove directories created by our mktemp entry points, never arbitrary caller paths.
    resolved = work.resolve()
    allowed_prefixes = {"talgha-package.", "talgha-replay."}
    temporary_root = Path(tempfile.gettempdir()).resolve()
    expected_name = re.escape(prefix) + r"[A-Za-z0-9]{8}"
    if (
        prefix not in allowed_prefixes
        or resolved.parent != temporary_root
        or not re.fullmatch(expected_name, resolved.name)
        or work.is_symlink()
    ):
        raise ValueError(f"Refusing to clean unexpected verification directory: {work}")
    shutil.rmtree(resolved)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("temporary-root")
    absolute = commands.add_parser("absolute-path")
    absolute.add_argument("path", type=Path)
    commands.add_parser("version")
    commands.add_parser("links")
    examples = commands.add_parser("prepare-examples")
    examples.add_argument("work", type=Path)
    replay = commands.add_parser("prepare-replay")
    replay.add_argument("package", type=Path)
    replay.add_argument("work", type=Path)
    report = commands.add_parser("save-replay")
    report.add_argument("package", type=Path)
    report.add_argument("work", type=Path)
    report.add_argument("evidence", type=Path)
    clean = commands.add_parser("cleanup")
    clean.add_argument("work", type=Path)
    clean.add_argument("prefix")
    args = parser.parse_args()
    match args.command:
        case "temporary-root":
            print(Path(tempfile.gettempdir()).as_posix(), end="")
        case "absolute-path":
            print(args.path.resolve().as_posix(), end="")
        case "version":
            print(package_version(), end="")
        case "links":
            check_links()
        case "prepare-examples":
            prepare_examples(args.work)
        case "prepare-replay":
            prepare_replay(args.package, args.work)
        case "save-replay":
            save_replay(args.package, args.work, args.evidence)
        case "cleanup":
            cleanup(args.work, args.prefix)


if __name__ == "__main__":
    main()
