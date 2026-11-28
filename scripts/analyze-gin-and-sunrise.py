#!/usr/bin/env python3
"""Independent exact mean payout for the uncapped v1 classic reel game.

Uses only Python's standard library and package data, never the .NET engine.
Each line's transformed symbol marginals are independent across reels. We
enumerate their symbol combinations, then add expected line and scatter awards.
Lines and scatter types need not be mutually independent: expectation is linear.
This does not calculate whole-spin variance, hit frequency, or maximum payout.
"""

import argparse
import hashlib
import json
from collections import Counter, defaultdict
from fractions import Fraction
from itertools import product
from math import prod
from pathlib import Path
from typing import Any


def reject_unknown_fields(value: dict[str, Any], allowed: str, context: str) -> None:
    unknown = set(value) - set(allowed.split())
    if unknown:
        raise ValueError(f"Unsupported {context} fields: {', '.join(sorted(unknown))}")


def validate_supported_rules(package: dict[str, Any]) -> None:
    reject_unknown_fields(
        package,
        "schemaVersion profile layout gameId mathVersion visibleRows symbols reels "
        "paylines paytable allowedStakes wilds symbolPriority scatters expandingWilds winLimitMultiplier round gambleFeature",
        "package",
    )
    if package.get("schemaVersion") != 1 or package.get("profile") != "slot-engine-v1":
        raise ValueError("Only schema 1 / slot-engine-v1 packages are supported.")
    validate_round_rules(package)
    if package.get("winLimitMultiplier") is not None:
        raise ValueError(
            "A payout cap breaks linear decomposition; use full-stop enumeration instead."
        )
    if package.get("layout") not in (None, "gin-and-sunrise"):
        raise ValueError("Unsupported layout.")
    known_symbols = validate_symbols(package)
    validate_payline_ids(package)
    ordinary_awards = validate_paytable(package, known_symbols)
    validate_scatters(package, known_symbols, ordinary_awards)
    validate_wild_settings(package)


def validate_round_rules(package: dict[str, Any]) -> None:
    round_rules = package.get("round")
    if round_rules is not None and round_rules != {"rulesVersion": "modular-gamble-round-v2"}:
        raise ValueError("Unsupported round configuration.")
    feature = package.get("gambleFeature")
    if feature is not None:
        reject_unknown_fields(
            feature, "type rulesVersion trigger funding settings", "gamble feature"
        )
        if (
            round_rules is None
            or feature.get("type") != "higher-card"
            or feature.get("rulesVersion") != "higher-card-v1"
            or feature.get("trigger") != {"type": "any-win"}
            or feature.get("funding") != {"type": "spin-payout"}
        ):
            raise ValueError("Unsupported post-spin gamble configuration for this base-spin audit.")
        settings = feature["settings"]
        reject_unknown_fields(
            settings, "maximumAttempts maximumPayoutUnits", "higher-card settings"
        )
        if (
            type(settings.get("maximumAttempts")) is not int
            or not 1 <= settings["maximumAttempts"] <= 2**31 - 1
            or type(settings.get("maximumPayoutUnits")) is not int
            or not 2 <= settings["maximumPayoutUnits"] <= 2**63 - 1
        ):
            raise ValueError("Invalid higher-card limits.")


def validate_symbols(package: dict[str, Any]) -> set[int]:
    known_symbols = set(package["symbols"])
    if len(known_symbols) != len(package["symbols"]) or any(symbol < 0 for symbol in known_symbols):
        raise ValueError("Symbols must be unique non-negative IDs.")
    if any(symbol not in known_symbols for strip in package["reels"] for symbol in strip):
        raise ValueError("Reel strips contain undeclared symbols.")
    return known_symbols


def validate_payline_ids(package: dict[str, Any]) -> None:
    seen_ids, seen_paths = set(), set()
    for line in package["paylines"]:
        reject_unknown_fields(line, "id rows", "payline")
        if line["id"] < 0 or line["id"] in seen_ids or tuple(line["rows"]) in seen_paths:
            raise ValueError("Paylines must have unique non-negative IDs and unique paths.")
        seen_ids.add(line["id"])
        seen_paths.add(tuple(line["rows"]))


def validate_paytable(
    package: dict[str, Any], known_symbols: set[int]
) -> dict[int, dict[int, int]]:
    ordinary_awards = defaultdict(dict)
    for award in package["paytable"]:
        reject_unknown_fields(award, "symbol matchCount multiplier", "paytable")
        symbol, count = award["symbol"], award["matchCount"]
        if (
            symbol not in known_symbols
            or not 0 < count <= len(package["reels"])
            or award["multiplier"] <= 0
        ):
            raise ValueError(
                "Paytable must use declared symbols, possible match counts, and positive multipliers."
            )
        if count in ordinary_awards[symbol]:
            raise ValueError("Duplicate paytable symbol/match count.")
        ordinary_awards[symbol][count] = award["multiplier"]
    for awards in ordinary_awards.values():
        multipliers = [awards[count] for count in sorted(awards)]
        if multipliers != sorted(multipliers):
            raise ValueError("Paytable awards must not decrease for longer matches.")
    return ordinary_awards


def validate_scatters(
    package: dict[str, Any], known_symbols: set[int], ordinary_awards: dict[int, dict[int, int]]
) -> None:
    scatter_symbols = set()
    for rule in package.get("scatters") or []:
        reject_unknown_fields(rule, "symbol thresholds atMostOnePerReel", "scatter")
        if (
            rule["symbol"] not in known_symbols
            or rule["symbol"] in scatter_symbols
            or rule["symbol"] in ordinary_awards
        ):
            raise ValueError(
                "Scatters must be distinct declared symbols without ordinary paytable awards."
            )
        scatter_symbols.add(rule["symbol"])
        if not isinstance(rule.get("atMostOnePerReel", True), bool):
            raise ValueError("atMostOnePerReel must be boolean.")
        maximum_count = len(package["reels"]) * (
            1 if rule.get("atMostOnePerReel", True) else package["visibleRows"]
        )
        thresholds = {}
        for threshold in rule["thresholds"]:
            reject_unknown_fields(
                threshold, "minimumCount totalStakeMultiplier", "scatter threshold"
            )
            count = threshold["minimumCount"]
            if (
                not 0 < count <= maximum_count
                or count in thresholds
                or threshold["totalStakeMultiplier"] <= 0
            ):
                raise ValueError(
                    "Scatter thresholds need unique reachable counts and positive multipliers."
                )
            thresholds[count] = threshold["totalStakeMultiplier"]
        multipliers = [thresholds[count] for count in sorted(thresholds)]
        if not multipliers or multipliers != sorted(multipliers):
            raise ValueError("Scatter thresholds must be nonempty with nondecreasing awards.")


def validate_wild_settings(package: dict[str, Any]) -> None:
    expansion = package.get("expandingWilds")
    if expansion:
        reject_unknown_fields(expansion, "symbol reels", "expanding wild")
        if not expansion["reels"] or any(
            reel < 0 or reel >= len(package["reels"]) for reel in expansion["reels"]
        ):
            raise ValueError("Invalid expansion reel indices.")
    if package.get("wilds"):
        reject_unknown_fields(package["wilds"], "symbols substitutesFor", "wild")


def stopped_windows(package: dict[str, Any]) -> list[list[tuple[int, ...]]]:
    rows = package["visibleRows"]
    return [
        [
            tuple(strip[(stop + row) % len(strip)] for row in range(rows))
            for stop in range(len(strip))
        ]
        for strip in package["reels"]
    ]


def effective_marginals(
    package: dict[str, Any], windows: list[list[tuple[int, ...]]]
) -> tuple[list[list[Counter[int]]], list[int]]:
    expansion = package.get("expandingWilds")
    eligible = set(expansion["reels"]) if expansion else set()
    marginals = []
    expansion_counts = []
    for reel, reel_windows in enumerate(windows):
        counts = [Counter() for _ in range(package["visibleRows"])]
        expanded = 0
        for window in reel_windows:
            expand = reel in eligible and expansion["symbol"] in window
            expanded += expand
            for row, symbol in enumerate(window):
                counts[row][expansion["symbol"] if expand else symbol] += 1
        marginals.append(counts)
        expansion_counts.append(expanded)
    return marginals, expansion_counts


def line_award(
    symbols: tuple[int, ...],
    paytable: dict[int, list[tuple[int, int]]],
    wilds: set[int],
    targets: set[int],
) -> int:
    """Highest cash multiplier among qualifying left-anchored symbol runs."""
    best = 0
    for target, awards in paytable.items():
        count = 0
        for actual in symbols:
            if actual != target and not (actual in wilds and target in targets):
                break
            count += 1
        for required, multiplier in awards:
            if required <= count:
                best = max(best, multiplier)
    return best


def expected_line_numerators(
    package: dict[str, Any], marginals: list[list[Counter[int]]]
) -> list[tuple[int, int]]:
    paytable = defaultdict(list)
    for entry in package["paytable"]:
        paytable[entry["symbol"]].append((entry["matchCount"], entry["multiplier"]))
    wild_settings = package.get("wilds") or {}
    wilds = set(wild_settings.get("symbols", []))
    targets = set(wild_settings.get("substitutesFor", []))
    alphabets = []
    for reel in marginals:
        visible_symbols = set().union(*(set(row) for row in reel))
        alphabets.append(sorted(visible_symbols))
    if prod(map(len, alphabets)) > 2_000_000:
        raise ValueError(
            "Transformed-symbol enumeration exceeds this audit script's two-million-combination budget."
        )
    paid_patterns = []
    for pattern in product(*alphabets):
        award = line_award(pattern, paytable, wilds, targets)
        if award:
            paid_patterns.append((pattern, award))

    results = []
    for line in package["paylines"]:
        counts = [marginals[reel][row] for reel, row in enumerate(line["rows"])]
        numerator = sum(
            multiplier * prod(counts[reel][symbol] for reel, symbol in enumerate(pattern))
            for pattern, multiplier in paid_patterns
        )
        results.append((line["id"], numerator))
    return results


def combine_count_distributions(
    previous_counts: Counter[int], reel_counts: Counter[int]
) -> Counter[int]:
    """Count combinations of independent reel outcomes for each total symbol count."""
    combined = Counter()
    for previous_count, previous_ways in previous_counts.items():
        for reel_count, reel_ways in reel_counts.items():
            combined[previous_count + reel_count] += previous_ways * reel_ways
    return combined


def scatter_multiplier(rule: dict[str, Any], count: int) -> int:
    qualifying_awards = (
        threshold["totalStakeMultiplier"]
        for threshold in rule["thresholds"]
        if threshold["minimumCount"] <= count
    )
    return max(qualifying_awards, default=0)


def expected_scatter_numerators(
    package: dict[str, Any], windows: list[list[tuple[int, ...]]]
) -> list[tuple[int, int]]:
    results = []
    for rule in package.get("scatters") or []:
        combined = Counter({0: 1})
        for reel_windows in windows:
            reel_counts = Counter()
            for window in reel_windows:
                count = window.count(rule["symbol"])
                if rule.get("atMostOnePerReel", True):
                    count = min(count, 1)
                reel_counts[count] += 1
            combined = combine_count_distributions(combined, reel_counts)
        numerator = sum(ways * scatter_multiplier(rule, count) for count, ways in combined.items())
        results.append((rule["symbol"], numerator))
    return results


def analyze(package: dict[str, Any]) -> dict[str, Any]:
    validate_supported_rules(package)
    reels = package["reels"]
    lines = package["paylines"]
    if not reels or any(not strip for strip in reels) or not lines:
        raise ValueError("Nonempty strips and fixed paylines are required.")
    if any(len(line["rows"]) != len(reels) for line in lines):
        raise ValueError("Each line must select a row on every reel.")
    rows = package["visibleRows"]
    if rows <= 0 or any(row < 0 or row >= rows for line in lines for row in line["rows"]):
        raise ValueError("Invalid visible row or payline position.")
    if package.get("layout") == "gin-and-sunrise" and (
        len(reels) != 5 or rows != 4 or len(lines) != 40
    ):
        raise ValueError("gin-and-sunrise requires five reels, four rows, and forty lines.")
    if any(stake <= 0 or stake % len(lines) for stake in package["allowedStakes"]):
        raise ValueError("Allowed stakes must divide evenly over the fixed lines.")

    windows = stopped_windows(package)
    marginals, expansions = effective_marginals(package, windows)
    denominator = prod(len(strip) for strip in reels)
    line_numerators = expected_line_numerators(package, marginals)
    scatter_numerators = expected_scatter_numerators(package, windows)
    line_rtp = Fraction(sum(value for _, value in line_numerators), denominator * len(lines))
    scatter_rtp = Fraction(sum(value for _, value in scatter_numerators), denominator)
    canonical_json = json.dumps(package, sort_keys=True, separators=(",", ":"))
    non_expanding_combinations = prod(
        len(reels[reel]) - count for reel, count in enumerate(expansions)
    )
    return {
        "gameId": package["gameId"],
        "mathVersion": package["mathVersion"],
        "packageCanonicalSha256": hashlib.sha256(canonical_json.encode("utf-8")).hexdigest(),
        "packageHashDefinition": "SHA-256 of sorted-key compact JSON encoded as UTF-8; distinct from the engine GameFingerprint",
        "method": "independent transformed-symbol marginals and scatter-count convolution",
        "assumptions": [
            "uniform independent reel stops",
            "highest qualifying left-to-right line award",
            "visible wild expansion on eligible reels",
            "independent scatter rules on original windows",
            "equal fixed-line stakes",
            "no payout cap",
        ],
        "excludes": [
            "post-spin gamble outcomes",
            "whole-spin hit frequency",
            "whole-spin variance",
            "maximum attainable payout",
        ],
        "stopCombinations": denominator,
        "rtpFraction": str(line_rtp + scatter_rtp),
        "lineRtpFraction": str(line_rtp),
        "scatterRtpFraction": str(scatter_rtp),
        "rtpPercent": float((line_rtp + scatter_rtp) * 100),
        "lineRtpPercent": float(line_rtp * 100),
        "scatterRtpPercent": float(scatter_rtp * 100),
        "lineContributions": [
            {"id": line_id, "rtpPercent": float(Fraction(value, denominator * len(lines)) * 100)}
            for line_id, value in line_numerators
        ],
        "scatterContributions": [
            {"symbol": symbol, "rtpPercent": float(Fraction(value, denominator) * 100)}
            for symbol, value in scatter_numerators
        ],
        "expansionProbabilityPerReel": [
            float(Fraction(count, len(reels[reel]))) for reel, count in enumerate(expansions)
        ],
        "anyExpansionProbability": float(1 - Fraction(non_expanding_combinations, denominator)),
    }


def read_package(path: Path) -> dict[str, Any]:
    def unique_pairs(pairs):
        result = {}
        for key, value in pairs:
            if key in result:
                raise ValueError(f"Duplicate JSON property: {key}")
            result[key] = value
        return result

    return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_pairs)


def self_check() -> None:
    # Three binary reels: AAA pays 4x line stake and SSS pays 2x total stake.
    # Each event has probability 1/8, giving the hand-calculated mean 3/4.
    binary = {
        "schemaVersion": 1,
        "profile": "slot-engine-v1",
        "gameId": "binary-check",
        "mathVersion": "check",
        "visibleRows": 1,
        "symbols": [1, 2],
        "reels": [[1, 2]] * 3,
        "paylines": [{"id": 0, "rows": [0, 0, 0]}],
        "paytable": [{"symbol": 1, "matchCount": 3, "multiplier": 4}],
        "allowedStakes": [1],
        "scatters": [{"symbol": 2, "thresholds": [{"minimumCount": 3, "totalStakeMultiplier": 2}]}],
    }
    if Fraction(analyze(binary)["rtpFraction"]) != Fraction(3, 4):
        raise AssertionError("Binary-reel exact check failed.")

    # A wild expands the first reel in two of its three windows. Two lines have
    # means 3/2 and 1; sharing stake gives 5/4. Original-board two-reel scatters
    # pay 2x with probability 2/3, adding 4/3. Combined mean is 31/12.
    expansion = {
        "schemaVersion": 1,
        "profile": "slot-engine-v1",
        "gameId": "expansion-check",
        "mathVersion": "check",
        "visibleRows": 2,
        "symbols": [1, 3, 9],
        "reels": [[9, 1, 3], [1, 3]],
        "paylines": [{"id": 0, "rows": [0, 0]}, {"id": 1, "rows": [1, 1]}],
        "paytable": [{"symbol": 1, "matchCount": 2, "multiplier": 3}],
        "allowedStakes": [2],
        "wilds": {"symbols": [9], "substitutesFor": [1]},
        "expandingWilds": {"symbol": 9, "reels": [0]},
        "scatters": [{"symbol": 3, "thresholds": [{"minimumCount": 2, "totalStakeMultiplier": 2}]}],
    }
    if Fraction(analyze(expansion)["rtpFraction"]) != Fraction(31, 12):
        raise AssertionError("Expansion/original-scatter exact check failed.")

    # On ternary reels, three independent symbol-specific awards have means
    # 9/27, 3/27 and 6/27. Distinct scatter counts must not be pooled.
    ternary = dict(
        binary,
        gameId="two-scatter-check",
        symbols=[1, 2, 3],
        reels=[[1, 2, 3]] * 3,
        paytable=[{"symbol": 1, "matchCount": 3, "multiplier": 9}],
        scatters=[
            {
                "symbol": symbol,
                "thresholds": [{"minimumCount": 3, "totalStakeMultiplier": multiplier}],
            }
            for symbol, multiplier in [(2, 3), (3, 6)]
        ],
    )
    if Fraction(analyze(ternary)["rtpFraction"]) != Fraction(2, 3):
        raise AssertionError("Independent scatter exact check failed.")
    for unsupported in [
        dict(binary, winLimitMultiplier=10),
        dict(binary, customEvaluator="example"),
    ]:
        try:
            analyze(unsupported)
        except ValueError:
            continue
        raise AssertionError("Unsupported math was not rejected.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "package",
        nargs="?",
        type=Path,
        default=Path(__file__).resolve().parents[1] / "samples" / "GinAndSunriseGame.json",
    )
    parser.add_argument(
        "--json", action="store_true", help="include exact fraction and per-award contributions"
    )
    parser.add_argument("--output", type=Path, help="save the JSON result as UTF-8 to this path")
    parser.add_argument(
        "--self-check",
        action="store_true",
        help="first verify hand-calculated fixtures and unsupported-rule rejection",
    )
    args = parser.parse_args()
    if args.self_check:
        self_check()
    result = analyze(read_package(args.package))
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    if args.json:
        print(json.dumps(result, indent=2))
    else:
        print(f"{result['gameId']} / {result['mathVersion']}")
        print(f"Exact RTP: {result['rtpPercent']:.9f}% ({result['rtpFraction']})")
        print(
            f"Lines: {result['lineRtpPercent']:.9f}%; scatters: {result['scatterRtpPercent']:.9f}%"
        )
        print(f"Uniform independent stop combinations: {result['stopCombinations']:,}")
        print(
            "Exact mean only; no claim about whole-spin hit frequency, variance, or maximum payout."
        )


if __name__ == "__main__":
    main()
