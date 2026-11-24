namespace Aetherion.Research.Fingerprinting;

public sealed record A1ResearchExperimentFingerprint
{
    public const string SchemaIdentifier = "aetherion.a1.research-spec.v1";
    private const string Prefix = SchemaIdentifier + ":";

    public A1ResearchExperimentFingerprint(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!value.StartsWith(Prefix, StringComparison.Ordinal)
            || value.Length != Prefix.Length + 64
            || value[Prefix.Length..].Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("A1 experiment fingerprint must use the version 1 SHA-256 schema and lowercase hexadecimal.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}
