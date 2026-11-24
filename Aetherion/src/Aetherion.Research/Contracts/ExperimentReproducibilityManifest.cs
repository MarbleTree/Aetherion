using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

public sealed record ExperimentReproducibilityManifest
{
    public const string UnknownVersion = "unknown";

    public ExperimentReproducibilityManifest(
        ExperimentSpecificationFingerprint specificationFingerprint,
        SnapshotContentFingerprint snapshotContentFingerprint,
        string modelIdentifier,
        string modelVersion,
        int specificationSchemaVersion,
        int configurationSchemaVersion,
        long? randomSeed,
        string aetherionVersion,
        string tensorSpacePackageName,
        string tensorSpacePackageVersion,
        DateTimeOffset createdAtUtc,
        string? runtimeDescription = null)
    {
        ArgumentNullException.ThrowIfNull(specificationFingerprint);
        ArgumentNullException.ThrowIfNull(snapshotContentFingerprint);
        if (specificationSchemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(specificationSchemaVersion));
        }

        if (configurationSchemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(configurationSchemaVersion));
        }

        SpecificationFingerprint = specificationFingerprint;
        SnapshotContentFingerprint = snapshotContentFingerprint;
        ModelIdentifier = NormalizeRequiredText(modelIdentifier, nameof(modelIdentifier));
        ModelVersion = NormalizeRequiredText(modelVersion, nameof(modelVersion));
        SpecificationSchemaVersion = specificationSchemaVersion;
        ConfigurationSchemaVersion = configurationSchemaVersion;
        RandomSeed = randomSeed;
        AetherionVersion = NormalizeRequiredText(aetherionVersion, nameof(aetherionVersion));
        TensorSpacePackageName = NormalizeRequiredText(tensorSpacePackageName, nameof(tensorSpacePackageName));
        TensorSpacePackageVersion = NormalizeRequiredText(tensorSpacePackageVersion, nameof(tensorSpacePackageVersion));
        ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        CreatedAtUtc = createdAtUtc;
        RuntimeDescription = NormalizeOptionalText(runtimeDescription, nameof(runtimeDescription));
    }

    public ExperimentSpecificationFingerprint SpecificationFingerprint { get; }

    public SnapshotContentFingerprint SnapshotContentFingerprint { get; }

    public string ModelIdentifier { get; }

    public string ModelVersion { get; }

    public int SpecificationSchemaVersion { get; }

    public int ConfigurationSchemaVersion { get; }

    public long? RandomSeed { get; }

    public string AetherionVersion { get; }

    public string TensorSpacePackageName { get; }

    public string TensorSpacePackageVersion { get; }

    public string SnapshotFingerprintSchema => SnapshotContentFingerprint.SchemaIdentifier;

    public string SpecificationFingerprintSchema => ExperimentSpecificationFingerprint.SchemaIdentifier;

    public DateTimeOffset CreatedAtUtc { get; }

    public string? RuntimeDescription { get; }

    public static ExperimentReproducibilityManifest Create(
        ExperimentSpecification specification,
        string aetherionVersion,
        string tensorSpacePackageName,
        string tensorSpacePackageVersion,
        DateTimeOffset createdAtUtc,
        string? runtimeDescription = null)
    {
        ArgumentNullException.ThrowIfNull(specification);
        return new ExperimentReproducibilityManifest(
            specification.Fingerprint,
            specification.SnapshotContentFingerprint,
            specification.ModelIdentifier,
            specification.ModelVersion,
            specification.SchemaVersion,
            specification.ConfigurationSchemaVersion,
            specification.RandomSeed,
            aetherionVersion,
            tensorSpacePackageName,
            tensorSpacePackageVersion,
            createdAtUtc,
            runtimeDescription);
    }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default UTC.", parameterName);
        }
    }

    private static string NormalizeRequiredText(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 512 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must contain at most 512 non-control characters.", parameterName);
        }

        return normalized;
    }

    private static string? NormalizeOptionalText(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        return NormalizeRequiredText(value, parameterName);
    }
}