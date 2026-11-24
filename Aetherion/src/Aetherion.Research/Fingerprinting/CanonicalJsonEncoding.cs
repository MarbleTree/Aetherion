using System.Globalization;
using System.Text;

namespace Aetherion.Research.Fingerprinting;

internal static class CanonicalJsonEncoding
{
    private const int MaximumNumberLength = 8192;
    private const string HexDigits = "0123456789abcdef";

    public static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static void AppendStringLiteral(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (char character in value)
        {
            if (character == '"')
            {
                builder.Append("\\\"");
            }
            else if (character == '\\')
            {
                builder.Append("\\\\");
            }
            else if (character < ' ')
            {
                builder.Append("\\u00");
                builder.Append(HexDigits[character >> 4]);
                builder.Append(HexDigits[character & 0x0F]);
            }
            else
            {
                builder.Append(character);
            }
        }

        builder.Append('"');
    }

    public static string NormalizeNumber(string raw)
    {
        if (raw.Length == 0 || raw.Length > MaximumNumberLength)
        {
            throw new ArgumentException("JSON number is empty or too long.", nameof(raw));
        }

        int exponentIndex = raw.IndexOfAny(['e', 'E']);
        string mantissa = exponentIndex < 0 ? raw : raw[..exponentIndex];
        int exponent = 0;
        if (exponentIndex >= 0
            && (!int.TryParse(raw[(exponentIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)
                || Math.Abs((long)exponent) > MaximumNumberLength))
        {
            throw new ArgumentException("JSON number exponent exceeds the supported range.", nameof(raw));
        }

        bool negative = mantissa[0] == '-';
        if (negative)
        {
            mantissa = mantissa[1..];
        }

        int decimalPoint = mantissa.IndexOf('.');
        int fractionalDigits = decimalPoint < 0 ? 0 : mantissa.Length - decimalPoint - 1;
        string digits = decimalPoint < 0
            ? mantissa
            : string.Concat(mantissa.AsSpan(0, decimalPoint), mantissa.AsSpan(decimalPoint + 1));
        digits = digits.TrimStart('0');
        if (digits.Length == 0)
        {
            return "0";
        }

        int scale = fractionalDigits - exponent;
        while (digits[^1] == '0')
        {
            digits = digits[..^1];
            scale--;
        }

        string sign = negative ? "-" : string.Empty;
        if (scale <= 0)
        {
            int zeroCount = -scale;
            EnsureNumberLength(sign.Length + digits.Length + zeroCount, raw);
            return string.Concat(sign, digits, new string('0', zeroCount));
        }

        int integerDigits = digits.Length - scale;
        if (integerDigits > 0)
        {
            EnsureNumberLength(sign.Length + digits.Length + 1, raw);
            return string.Concat(sign, digits.AsSpan(0, integerDigits), ".", digits.AsSpan(integerDigits));
        }

        int leadingFractionalZeros = -integerDigits;
        EnsureNumberLength(sign.Length + 2 + leadingFractionalZeros + digits.Length, raw);
        return string.Concat(sign, "0.", new string('0', leadingFractionalZeros), digits);
    }

    public static string NormalizeDecimal(decimal value) => NormalizeNumber(value.ToString(CultureInfo.InvariantCulture));

    public static string FormatUtcTimestamp(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    private static void EnsureNumberLength(int length, string raw)
    {
        if (length > MaximumNumberLength)
        {
            throw new ArgumentException("Canonical JSON number exceeds the supported length.", nameof(raw));
        }
    }
}