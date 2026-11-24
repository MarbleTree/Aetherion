namespace Aetherion.Research.Fingerprinting;

public sealed record SnapshotContentFingerprint
{
    public const string SchemaIdentifier = "aetherion.snapshot.sha256.v1";
    private const string Prefix = SchemaIdentifier + ":";

    public SnapshotContentFingerprint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!value.StartsWith(Prefix, StringComparison.Ordinal)
            || value.Length != Prefix.Length + 64
            || value[Prefix.Length..].Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("Snapshot fingerprint must be a version 1 SHA-256 identifier in lowercase hexadecimal.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}