using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Research.Specifications;

public sealed record A1ResearchModelSpecification
{
    public A1ResearchModelSpecification(
        ForecastModelIdentity identity,
        CanonicalJsonConfiguration configuration,
        long? seed)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(configuration);
        Identity = identity;
        Configuration = configuration;
        Seed = seed;
    }

    public ForecastModelIdentity Identity { get; }

    public CanonicalJsonConfiguration Configuration { get; }

    public long? Seed { get; }
}

public sealed class A1ResearchExperimentSpecification
{
    public const int CurrentSchemaVersion = 1;

    public A1ResearchExperimentSpecification(
        Instrument instrument,
        SnapshotContentFingerprint marketDataFingerprint,
        PriceAdjustmentPolicy adjustmentPolicy,
        string sourceId,
        string? datasetId,
        string datasetVersion,
        string? providerAdjustmentDescription,
        string calendarIdentifier,
        string calendarVersion,
        CanonicalJsonConfiguration calendarConfiguration,
        string sessionPolicyVersion,
        WalkForwardSpecification walkForward,
        IEnumerable<A1ResearchModelSpecification> models,
        DateTimeOffset evaluationAsOfUtc,
        SnapshotContentFingerprint outcomeSnapshotFingerprint,
        string outcomeSourceId,
        string? outcomeDatasetId,
        string outcomeDatasetVersion,
        string? outcomeAdjustmentMetadata,
        CanonicalJsonConfiguration algorithmIdentities,
        int schemaVersion = CurrentSchemaVersion)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(marketDataFingerprint);
        ArgumentNullException.ThrowIfNull(calendarConfiguration);
        ArgumentNullException.ThrowIfNull(walkForward);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(outcomeSnapshotFingerprint);
        ArgumentNullException.ThrowIfNull(algorithmIdentities);
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"A1 research specification version {schemaVersion} is not supported.");
        }

        if (!Enum.IsDefined(adjustmentPolicy) || adjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(adjustmentPolicy), adjustmentPolicy, "A known adjustment policy is required.");
        }

        if (evaluationAsOfUtc == default || evaluationAsOfUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Evaluation-as-of must be a non-default UTC timestamp.", nameof(evaluationAsOfUtc));
        }

        ImmutableArray<A1ResearchModelSpecification> copiedModels = models.ToImmutableArray();
        if (copiedModels.IsEmpty || copiedModels.Any(model => model is null))
        {
            throw new ArgumentException("At least one non-null model identity is required.", nameof(models));
        }

        if (copiedModels.Select(model => (model.Identity.ModelIdentifier, model.Identity.ModelVersion,
                Metadata: model.Identity.ImplementationMetadata?.CanonicalJson ?? string.Empty,
                model.Configuration.CanonicalJson, model.Seed))
            .Distinct().Count() != copiedModels.Length)
        {
            throw new ArgumentException("Model identities/configurations/seeds must be unique.", nameof(models));
        }

        SchemaVersion = schemaVersion;
        InstrumentId = instrument.InstrumentId;
        MarketDataFingerprint = marketDataFingerprint;
        AdjustmentPolicy = adjustmentPolicy;
        SourceId = Normalize(sourceId, nameof(sourceId));
        DatasetId = NormalizeOptional(datasetId, nameof(datasetId));
        DatasetVersion = Normalize(datasetVersion, nameof(datasetVersion));
        ProviderAdjustmentDescription = NormalizeOptional(providerAdjustmentDescription, nameof(providerAdjustmentDescription));
        CalendarIdentifier = Normalize(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = Normalize(calendarVersion, nameof(calendarVersion));
        CalendarConfiguration = calendarConfiguration;
        SessionPolicyVersion = Normalize(sessionPolicyVersion, nameof(sessionPolicyVersion));
        WalkForward = walkForward;
        Models = copiedModels
            .OrderBy(model => model.Identity.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(model => model.Identity.ModelVersion, StringComparer.Ordinal)
            .ThenBy(model => model.Identity.ImplementationMetadata?.CanonicalJson ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(model => model.Configuration.CanonicalJson, StringComparer.Ordinal)
            .ThenBy(model => model.Seed)
            .ToImmutableArray();
        EvaluationAsOfUtc = evaluationAsOfUtc;
        OutcomeSnapshotFingerprint = outcomeSnapshotFingerprint;
        OutcomeSourceId = Normalize(outcomeSourceId, nameof(outcomeSourceId));
        OutcomeDatasetId = NormalizeOptional(outcomeDatasetId, nameof(outcomeDatasetId));
        OutcomeDatasetVersion = Normalize(outcomeDatasetVersion, nameof(outcomeDatasetVersion));
        OutcomeAdjustmentMetadata = NormalizeOptional(outcomeAdjustmentMetadata, nameof(outcomeAdjustmentMetadata));
        AlgorithmIdentities = algorithmIdentities;
        CanonicalJson = SerializeCanonical(this);
        byte[] hash = SHA256.HashData(new UTF8Encoding(false, true).GetBytes(CanonicalJson));
        Fingerprint = new A1ResearchExperimentFingerprint($"{A1ResearchExperimentFingerprint.SchemaIdentifier}:{Convert.ToHexString(hash).ToLowerInvariant()}");
    }

    public int SchemaVersion { get; }

    public string InstrumentId { get; }

    public SnapshotContentFingerprint MarketDataFingerprint { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy { get; }

    public string SourceId { get; }

    public string? DatasetId { get; }

    public string DatasetVersion { get; }

    public string? ProviderAdjustmentDescription { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public CanonicalJsonConfiguration CalendarConfiguration { get; }

    public string SessionPolicyVersion { get; }

    public WalkForwardSpecification WalkForward { get; }

    public ImmutableArray<A1ResearchModelSpecification> Models { get; }

    public DateTimeOffset EvaluationAsOfUtc { get; }

    public SnapshotContentFingerprint OutcomeSnapshotFingerprint { get; }

    public string OutcomeSourceId { get; }

    public string? OutcomeDatasetId { get; }

    public string OutcomeDatasetVersion { get; }

    public string? OutcomeAdjustmentMetadata { get; }

    public CanonicalJsonConfiguration AlgorithmIdentities { get; }

    public string CanonicalJson { get; }

    public A1ResearchExperimentFingerprint Fingerprint { get; }

    private static string SerializeCanonical(A1ResearchExperimentSpecification specification)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("fingerprintSchema", A1ResearchExperimentFingerprint.SchemaIdentifier);
            writer.WriteNumber("specificationSchemaVersion", specification.SchemaVersion);
            writer.WriteString("instrumentId", specification.InstrumentId);
            writer.WriteString("marketDataFingerprint", specification.MarketDataFingerprint.Value);
            writer.WriteString("adjustmentPolicy", specification.AdjustmentPolicy.ToString());
            writer.WriteString("sourceId", specification.SourceId);
            WriteNullableString(writer, "datasetId", specification.DatasetId);
            writer.WriteString("datasetVersion", specification.DatasetVersion);
            WriteNullableString(writer, "providerAdjustmentDescription", specification.ProviderAdjustmentDescription);
            writer.WriteString("calendarIdentifier", specification.CalendarIdentifier);
            writer.WriteString("calendarVersion", specification.CalendarVersion);
            WriteConfiguration(writer, "calendarConfiguration", specification.CalendarConfiguration);
            writer.WriteString("sessionPolicyVersion", specification.SessionPolicyVersion);
            WriteWalkForward(writer, specification.WalkForward);
            writer.WriteStartArray("models");
            foreach (A1ResearchModelSpecification model in specification.Models)
            {
                writer.WriteStartObject();
                writer.WriteString("modelIdentifier", model.Identity.ModelIdentifier);
                writer.WriteString("modelVersion", model.Identity.ModelVersion);
                WriteNullableConfiguration(writer, "implementationMetadata", model.Identity.ImplementationMetadata);
                WriteConfiguration(writer, "configuration", model.Configuration);
                if (model.Seed.HasValue)
                {
                    writer.WriteNumber("seed", model.Seed.Value);
                }
                else
                {
                    writer.WriteNull("seed");
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteNumber("evaluationSchemaVersion", specification.WalkForward.Evaluation.SchemaVersion);
            writer.WriteString("evaluationAsOfUtc", specification.EvaluationAsOfUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", System.Globalization.CultureInfo.InvariantCulture));
            WriteEvaluation(writer, specification.WalkForward.Evaluation);
            writer.WriteString("outcomeSnapshotFingerprint", specification.OutcomeSnapshotFingerprint.Value);
            writer.WriteString("outcomeSourceId", specification.OutcomeSourceId);
            WriteNullableString(writer, "outcomeDatasetId", specification.OutcomeDatasetId);
            writer.WriteString("outcomeDatasetVersion", specification.OutcomeDatasetVersion);
            WriteNullableString(writer, "outcomeAdjustmentMetadata", specification.OutcomeAdjustmentMetadata);
            WriteConfiguration(writer, "algorithmIdentities", specification.AlgorithmIdentities);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteWalkForward(Utf8JsonWriter writer, WalkForwardSpecification value)
    {
        writer.WriteStartObject("walkForward");
        writer.WriteNumber("schemaVersion", value.SchemaVersion);
        writer.WriteString("originStartSession", FormatDate(value.OriginStartSession));
        writer.WriteString("originEndSession", FormatDate(value.OriginEndSession));
        writer.WriteNumber("originStrideTradingSessions", value.OriginStrideTradingSessions);
        writer.WriteStartArray("forecastHorizons");
        foreach (var horizon in value.ForecastHorizons)
        {
            writer.WriteNumberValue(horizon.TradingDays);
        }

        writer.WriteEndArray();
        writer.WriteString("cutoffPolicy", value.CutoffPolicy.ToString());
        writer.WriteStartObject("trainingWindow");
        writer.WriteNumber("schemaVersion", value.TrainingWindow.SchemaVersion);
        writer.WriteString("mode", value.TrainingWindow.Mode.ToString());
        writer.WriteNumber("minimumObservationCount", value.TrainingWindow.MinimumObservationCount);
        if (value.TrainingWindow.MaximumLookbackTradingSessions.HasValue)
        {
            writer.WriteNumber("maximumLookbackTradingSessions", value.TrainingWindow.MaximumLookbackTradingSessions.Value);
        }
        else
        {
            writer.WriteNull("maximumLookbackTradingSessions");
        }

        writer.WriteString("missingSessionBehavior", value.TrainingWindow.MissingSessionBehavior.ToString());
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteEvaluation(Utf8JsonWriter writer, ForecastEvaluationSpecification value)
    {
        writer.WriteStartObject("evaluationPolicy");
        writer.WriteString("targetWindowStartSession", FormatDate(value.TargetWindowStartSession));
        writer.WriteString("targetWindowEndSession", FormatDate(value.TargetWindowEndSession));
        writer.WriteStartArray("metrics");
        foreach (ForecastMetric metric in value.Metrics)
        {
            writer.WriteStringValue(metric.ToString());
        }

        writer.WriteEndArray();
        writer.WriteString("missingOutcomePolicy", value.MissingOutcomePolicy.ToString());
        writer.WriteString("directionalAccuracyTiePolicy", value.DirectionalAccuracyTiePolicy.ToString());
        writer.WriteString("relativeMetricDenominatorPolicy", value.RelativeMetricDenominatorPolicy.ToString());
        writer.WriteEndObject();
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static void WriteConfiguration(Utf8JsonWriter writer, string name, CanonicalJsonConfiguration configuration)
    {
        writer.WritePropertyName(name);
        using JsonDocument document = JsonDocument.Parse(configuration.CanonicalJson);
        document.RootElement.WriteTo(writer);
    }

    private static void WriteNullableConfiguration(Utf8JsonWriter writer, string name, CanonicalJsonConfiguration? configuration)
    {
        if (configuration is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            WriteConfiguration(writer, name, configuration);
        }
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Normalize(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 512 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must contain at most 512 non-control characters.", parameterName);
        }

        return normalized;
    }

    private static string? NormalizeOptional(string? value, string parameterName) =>
        value is null ? null : Normalize(value, parameterName);
}
