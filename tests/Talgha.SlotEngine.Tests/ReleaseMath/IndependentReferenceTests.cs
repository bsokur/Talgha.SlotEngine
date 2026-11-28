using System.Text.Json;
using System.Text.Json.Nodes;
using Talgha.SlotEngine.ReleaseMath;
using Xunit;

namespace Talgha.SlotEngine.Tests.ReleaseMath;

public sealed class IndependentReferenceTests
{
    [Fact]
    public void CanonicalHash_MatchesPythonUnicodeEscapingOrderingAndIntegerPrecision()
    {
        using var value = JsonDocument.Parse("""
            {"\ud800\udc00":"astral","\ue000":"bmp","text":"<>&\"/\\\n\b\t\f\r\u007f\u00e9\ud83c\udf52","number":1234567890123456789}
            """);
        Assert.Equal("1a5e12c80d17df82d3418f45be54e548a25cff62483a8c6304e7be6157998cf3", PackageCanonicalHash.Compute(value.RootElement));
    }

    [Fact]
    public void PublishedPackageHash_MatchesIndependentPythonReport()
    {
        using var stream = typeof(IndependentReferenceTests).Assembly.GetManifestResourceStream("GinAndSunriseGame.json")!;
        using var package = JsonDocument.Parse(stream);
        Assert.Equal("16a3ed4e6f6fb35ddc25d19a7a6502397c086729b28aad730cf8131ab2824a97", PackageCanonicalHash.Compute(package.RootElement));
    }

    [Fact]
    public void RotatedReelWithSameReturnAndIdentity_RejectsOriginalReference()
    {
        using var stream = typeof(IndependentReferenceTests).Assembly.GetManifestResourceStream("PaylineGame.json")!;
        var original = JsonNode.Parse(stream)!;
        var changed = original.DeepClone();
        var reel = changed["reels"]![0]!.AsArray();
        var first = reel[0]!.DeepClone();
        reel.RemoveAt(0);
        reel.Add(first);
        var reference = JsonSerializer.SerializeToElement(new
        {
            packageCanonicalSha256 = "4cdfd847ef830b598c86f8f869a2873277ae3a3f93714c8aabfea86a29b68b7a",
            method = "independent transformed-symbol marginals and scatter-count convolution"
        });
        IndependentReference.ValidatePackage(JsonSerializer.SerializeToElement(original), reference);
        Assert.Throws<InvalidDataException>(() => IndependentReference.ValidatePackage(JsonSerializer.SerializeToElement(changed), reference));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"packageCanonicalSha256\":null}")]
    [InlineData("{\"packageCanonicalSha256\":123}")]
    public void MissingOrInvalidHash_FailsClosed(string json)
    {
        using var reference = JsonDocument.Parse(json);
        using var package = JsonDocument.Parse("{}");
        Assert.Throws<InvalidDataException>(() => IndependentReference.ValidatePackage(package.RootElement, reference.RootElement));
    }
}
