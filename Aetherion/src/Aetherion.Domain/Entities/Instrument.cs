namespace Aetherion.Domain.Entities;

public sealed class Instrument : IEquatable<Instrument>
{
    public Instrument(string instrumentId, string symbol, string exchange, string currency, AssetType assetType = AssetType.Equity)
    {
        InstrumentId = NormalizeRequiredText(instrumentId, nameof(instrumentId), 256);
        Symbol = NormalizeSymbol(symbol, nameof(symbol));
        Exchange = NormalizeCode(exchange, nameof(exchange));
        Currency = NormalizeCode(currency, nameof(currency));
        if (!Enum.IsDefined(assetType))
        {
            throw new ArgumentOutOfRangeException(nameof(assetType), assetType, "Unsupported asset type.");
        }

        AssetType = assetType;
    }

    public string InstrumentId { get; }

    public string Symbol { get; }

    public string Exchange { get; }

    public string Currency { get; }

    public AssetType AssetType { get; }

    public bool Equals(Instrument? other)
    {
        return other is not null && string.Equals(InstrumentId, other.InstrumentId, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is Instrument other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(InstrumentId);

    public static bool operator ==(Instrument? left, Instrument? right) => Equals(left, right);

    public static bool operator !=(Instrument? left, Instrument? right) => !Equals(left, right);

    private static string NormalizeRequiredText(string value, string parameterName, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", parameterName);
        }

        string normalized = value.Trim();
        if (normalized.Length > maximumLength || normalized.Any(char.IsControl))
        {
            throw new ArgumentException($"Value must contain at most {maximumLength} non-control characters.", parameterName);
        }

        return normalized;
    }

    private static string NormalizeSymbol(string value, string parameterName)
    {
        string normalized = NormalizeRequiredText(value, parameterName, 64);
        if (normalized.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A ticker symbol cannot contain whitespace.", parameterName);
        }

        return normalized.ToUpperInvariant();
    }

    private static string NormalizeCode(string value, string parameterName)
    {
        string normalized = NormalizeRequiredText(value, parameterName, 32).ToUpperInvariant();
        if (normalized.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '-' and not '_' and not ':'))
        {
            throw new ArgumentException("Identifier may contain only ASCII letters, digits, '.', '-', '_', and ':'.", parameterName);
        }

        return normalized;
    }
}