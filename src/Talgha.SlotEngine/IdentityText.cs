using System.Text;

namespace Talgha.SlotEngine;

internal static class IdentityText
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    internal static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        // JSON writers replace unpaired UTF-16 surrogates with U+FFFD, which would change an identifier on replay.
        try
        {
            _ = StrictUtf8.GetByteCount(value);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    internal static string Require(string value, string parameter)
    {
        ArgumentNullException.ThrowIfNull(value, parameter);
        if (!IsValid(value))
        {
            throw new ArgumentException("Identity text must be nonblank and contain well-formed Unicode.", parameter);
        }
        return value;
    }
}
