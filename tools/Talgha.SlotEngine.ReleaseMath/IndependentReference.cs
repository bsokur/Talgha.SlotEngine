using System.Text.Json;

namespace Talgha.SlotEngine.ReleaseMath;

internal static class IndependentReference
{
    internal static void ValidatePackage(JsonElement package, JsonElement reference)
    {
        if (!reference.TryGetProperty("packageCanonicalSha256", out var hash)
            || hash.ValueKind != JsonValueKind.String
            || !string.Equals(hash.GetString(), PackageCanonicalHash.Compute(package), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The independent audit packageCanonicalSha256 does not match the selected game package.");
        }
        if (!reference.TryGetProperty("method", out var method)
            || method.GetString() != "independent transformed-symbol marginals and scatter-count convolution")
        {
            throw new InvalidDataException("The independent audit uses an unsupported calculation method.");
        }
    }
}
