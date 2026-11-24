namespace Aetherion.MarketData.Historical;

public sealed record HistoricalImportFingerprint
{
    public const string SchemaIdentifier = HistoricalDatasetImportSpecification.SchemaIdentifier;
    private const string Prefix = SchemaIdentifier + ":";

    public HistoricalImportFingerprint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!value.StartsWith(Prefix, StringComparison.Ordinal)
            || value.Length != Prefix.Length + 64
            || value[Prefix.Length..].Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("Historical-import fingerprint must use the version 1 SHA-256 schema and lowercase hexadecimal.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}
