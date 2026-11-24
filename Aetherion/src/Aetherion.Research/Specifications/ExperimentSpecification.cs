using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Research.Specifications;

public sealed class ExperimentSpecification
{
    public const int CurrentSchemaVersion = 1;
    public const int CurrentConfigurationSchemaVersion = 1;

    public ExperimentSpecification(
        string experimentName,
        Instrument instrument,
        SnapshotContentFingerprint snapshotContentFingerprint,
        IEnumerable<ForecastHorizon> forecastHorizons,
        string modelIdentifier,
        string modelVersion,
        CanonicalJsonConfiguration modelConfiguration,
        CanonicalJsonConfiguration evaluationConfiguration,
        long? randomSeed = null,
        int schemaVersion = CurrentSchemaVersion,
        int configurationSchemaVersion = CurrentConfigurationSchemaVersion)
    {
        ExperimentName = NormalizeDescription(experimentName, nameof(experimentName), 256);
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(snapshotContentFingerprint);
        ArgumentNullException.ThrowIfNull(forecastHorizons);
        ArgumentNullException.ThrowIfNull(modelConfiguration);
        ArgumentNullException.ThrowIfNull(evaluationConfiguration);
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Experiment specification schema version {schemaVersion} is not supported.");
        }

        if (configurationSchemaVersion != CurrentConfigurationSchemaVersion)
        {
            throw new NotSupportedException($"Experiment configuration schema version {configurationSchemaVersion} is not supported.");
        }

        ForecastHorizon[] horizons = forecastHorizons.ToArray();
        if (horizons.Length == 0)
        {
            throw new ArgumentException("At least one forecast horizon is required.", nameof(forecastHorizons));
        }

        int[] orderedHorizons = horizons.Select(horizon => horizon.TradingDays).Order().ToArray();
        if (orderedHorizons.Any(horizon => horizon <= 0))
        {
            throw new ArgumentException("Forecast horizons must be positive.", nameof(forecastHorizons));
        }

        if (orderedHorizons.Distinct().Count() != orderedHorizons.Length)
        {
            throw new ArgumentException("Forecast horizons must be unique.", nameof(forecastHorizons));
        }

        SchemaVersion = schemaVersion;
        ConfigurationSchemaVersion = configurationSchemaVersion;
        InstrumentId = instrument.InstrumentId;
        SnapshotContentFingerprint = snapshotContentFingerprint;
        ForecastHorizons = orderedHorizons.Select(horizon => new ForecastHorizon(horizon)).ToImmutableArray();
        ModelIdentifier = NormalizeIdentifier(modelIdentifier, nameof(modelIdentifier));
        ModelVersion = NormalizeIdentifier(modelVersion, nameof(modelVersion));
        ModelConfiguration = modelConfiguration;
        EvaluationConfiguration = evaluationConfiguration;
        RandomSeed = randomSeed;
        Fingerprint = ExperimentSpecificationFingerprinter.Compute(this);
    }

    public string ExperimentName { get; }

    public int SchemaVersion { get; }

    public int ConfigurationSchemaVersion { get; }

    public string InstrumentId { get; }

    public SnapshotContentFingerprint SnapshotContentFingerprint { get; }

    public ImmutableArray<ForecastHorizon> ForecastHorizons { get; }

    public string ModelIdentifier { get; }

    public string ModelVersion { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public CanonicalJsonConfiguration EvaluationConfiguration { get; }

    public long? RandomSeed { get; }

    public ExperimentSpecificationFingerprint Fingerprint { get; }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 256
            || normalized.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not '.' and not '-' and not '_' and not ':' and not '+'))
        {
            throw new ArgumentException("Identifier must be a nonempty ASCII token using letters, digits, '.', '-', '_', ':', or '+'.", parameterName);
        }

        return normalized;
    }

    private static string NormalizeDescription(string value, string parameterName, int maximumLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > maximumLength || normalized.Any(char.IsControl))
        {
            throw new ArgumentException($"Description must contain at most {maximumLength} non-control characters.", parameterName);
        }

        return normalized;
    }
}