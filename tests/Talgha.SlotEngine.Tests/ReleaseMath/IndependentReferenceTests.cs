using System.Text.Json;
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
