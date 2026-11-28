using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Talgha.SlotEngine.ReleaseMath;

/// <summary>Matches Python json.dumps(sort_keys=True, separators=(",", ":"), ensure_ascii=True) for integer-valued game packages.</summary>
internal static class PackageCanonicalHash
{
    internal static string Compute(JsonElement package)
    {
        var text = new StringBuilder();
        Write(package, text);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static void Write(JsonElement value, StringBuilder text)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                text.Append('{');
                bool first = true;
                // UTF-32 ordinal ordering agrees with Python's Unicode code-point ordering.
                foreach (var property in value.EnumerateObject().OrderBy(p => p.Name, CodePointComparer.Instance))
                {
                    if (!first)
                    {
                        text.Append(',');
                    }
                    first = false;
                    WriteString(property.Name, text);
                    text.Append(':');
                    Write(property.Value, text);
                }
                text.Append('}');
                break;
            case JsonValueKind.Array:
                text.Append('[');
                for (int index = 0; index < value.GetArrayLength(); index++)
                {
                    if (index != 0)
                    {
                        text.Append(',');
                    }
                    Write(value[index], text);
                }
                text.Append(']');
                break;
            case JsonValueKind.String:
                WriteString(value.GetString()!, text);
                break;
            case JsonValueKind.Number:
                if (!BigInteger.TryParse(value.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
                {
                    throw new InvalidDataException("Independent math package hashing supports integer numbers only.");
                }
                text.Append(integer.ToString(CultureInfo.InvariantCulture));
                break;
            case JsonValueKind.True:
                text.Append("true");
                break;
            case JsonValueKind.False:
                text.Append("false");
                break;
            case JsonValueKind.Null:
                text.Append("null");
                break;
            default:
                throw new InvalidDataException("Unsupported package JSON value.");
        }
    }

    private static void WriteString(string value, StringBuilder text)
    {
        text.Append('"');
        foreach (char character in value)
        {
            string? escape = character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\f' => "\\f",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ => null
            };
            if (escape is not null)
            {
                text.Append(escape);
            }
            else if (character < 32 || character >= 127)
            {
                text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                text.Append(character);
            }
        }
        text.Append('"');
    }

    private sealed class CodePointComparer : IComparer<string>
    {
        internal static CodePointComparer Instance { get; } = new();

        public int Compare(string? x, string? y)
        {
            var left = x!.EnumerateRunes().GetEnumerator();
            var right = y!.EnumerateRunes().GetEnumerator();
            while (left.MoveNext())
            {
                if (!right.MoveNext())
                {
                    return 1;
                }
                int comparison = left.Current.Value.CompareTo(right.Current.Value);
                if (comparison != 0)
                {
                    return comparison;
                }
            }
            return right.MoveNext() ? -1 : 0;
        }
    }
}
