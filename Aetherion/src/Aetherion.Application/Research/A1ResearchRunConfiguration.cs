using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public sealed class A1ResearchRunConfiguration
{
    private const int MaximumConfigurationBytes = 1_048_576;
    private static readonly string[] TimestampFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    private A1ResearchRunConfiguration(
        string csvPath,
        string? outcomeCsvPath,
        string snapshotId,
        Instrument instrument,
        string sourceId,
        string datasetId,
        string datasetVersion,
        PriceAdjustmentPolicy adjustmentPolicy,
        string? providerAdjustmentDescription,
        string calendarIdentifier,
        string calendarVersion,
        string sessionPolicyVersion,
        ImmutableArray<DateOnly> exceptionalClosures,
        WalkForwardSpecification walkForward,
        ImmutableArray<A1ResearchModelSpecification> models,
        DateTimeOffset evaluationAsOfUtc,
        string storageDirectory)
    {
        CsvPath = csvPath;
        OutcomeCsvPath = outcomeCsvPath;
        SnapshotId = snapshotId;
        Instrument = instrument;
        SourceId = sourceId;
        DatasetId = datasetId;
        DatasetVersion = datasetVersion;
        AdjustmentPolicy = adjustmentPolicy;
        ProviderAdjustmentDescription = providerAdjustmentDescription;
        CalendarIdentifier = calendarIdentifier;
        CalendarVersion = calendarVersion;
        SessionPolicyVersion = sessionPolicyVersion;
        ExceptionalClosures = exceptionalClosures;
        WalkForward = walkForward;
        Models = models;
        EvaluationAsOfUtc = evaluationAsOfUtc;
        StorageDirectory = storageDirectory;
        long?[] seeds = models.Select(model => model.Seed).Distinct().ToArray();
        if (seeds.Length > 1)
        {
            throw new ResearchConfigurationException("All configured model seeds must match because the current walk-forward contract applies one shared seed.");
        }

        RandomSeed = seeds.SingleOrDefault();
    }

    public string CsvPath { get; }
    public string? OutcomeCsvPath { get; }
    public string SnapshotId { get; }
    public Instrument Instrument { get; }
    public string SourceId { get; }
    public string DatasetId { get; }
    public string DatasetVersion { get; }
    public PriceAdjustmentPolicy AdjustmentPolicy { get; }
    public string? ProviderAdjustmentDescription { get; }
    public string CalendarIdentifier { get; }
    public string CalendarVersion { get; }
    public string SessionPolicyVersion { get; }
    public ImmutableArray<DateOnly> ExceptionalClosures { get; }
    public WalkForwardSpecification WalkForward { get; }
    public ImmutableArray<A1ResearchModelSpecification> Models { get; }
    public DateTimeOffset EvaluationAsOfUtc { get; }
    public string StorageDirectory { get; }
    public long? RandomSeed { get; }

    public static async Task<A1ResearchRunConfiguration> LoadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        try
        {
            await using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumConfigurationBytes)
            {
                throw new ResearchConfigurationException("A1 configuration exceeds the 1 MiB size limit.");
            }

            using JsonDocument document = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 32 }, cancellationToken).ConfigureAwait(false);
            return Parse(document.RootElement, Path.GetDirectoryName(fullPath)!);
        }
        catch (ResearchConfigurationException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            throw new ResearchConfigurationException("A1 configuration could not be read as strict UTF-8 JSON.", exception);
        }
    }

    private static A1ResearchRunConfiguration Parse(JsonElement root, string baseDirectory)
    {
        ValidateObject(root, "configuration", ["schemaVersion", "marketData", "calendar", "walkForward", "models", "storageDirectory"]);
        if (GetInt(root, "schemaVersion") != 1)
        {
            throw new ResearchConfigurationException("A1 configuration schemaVersion must be 1.");
        }

        JsonElement market = GetObject(root, "marketData");
        ValidateObject(market, "marketData", ["csvPath", "snapshotId", "instrument", "sourceId", "datasetId", "datasetVersion", "adjustmentPolicy"], "outcomeCsvPath", "providerAdjustmentDescription");
        string csvPath = ResolvePath(baseDirectory, GetString(market, "csvPath"));
        string? outcomePath = GetOptionalString(market, "outcomeCsvPath") is { } outcome ? ResolvePath(baseDirectory, outcome) : null;
        string snapshotId = GetString(market, "snapshotId");
        JsonElement instrumentJson = GetObject(market, "instrument");
        ValidateObject(instrumentJson, "marketData.instrument", ["instrumentId", "symbol", "exchange", "currency", "assetType"]);
        Instrument instrument;
        try
        {
            instrument = new Instrument(
                GetString(instrumentJson, "instrumentId"),
                GetString(instrumentJson, "symbol"),
                GetString(instrumentJson, "exchange"),
                GetString(instrumentJson, "currency"),
                ParseEnum<AssetType>(GetString(instrumentJson, "assetType"), "marketData.instrument.assetType"));
        }
        catch (ArgumentException exception)
        {
            throw new ResearchConfigurationException("A1 instrument configuration is invalid.", exception);
        }

        string sourceId = GetString(market, "sourceId");
        string datasetId = GetString(market, "datasetId");
        string datasetVersion = GetString(market, "datasetVersion");
        PriceAdjustmentPolicy adjustment = ParseEnum<PriceAdjustmentPolicy>(GetString(market, "adjustmentPolicy"), "marketData.adjustmentPolicy");
        string? adjustmentDescription = GetOptionalString(market, "providerAdjustmentDescription");
        if ((adjustment == PriceAdjustmentPolicy.ProviderDefined) != (adjustmentDescription is not null))
        {
            throw new ResearchConfigurationException("providerAdjustmentDescription must be supplied exactly when adjustmentPolicy is ProviderDefined.");
        }

        JsonElement calendar = GetObject(root, "calendar");
        ValidateObject(calendar, "calendar", ["identifier", "version", "sessionPolicyVersion", "exceptionalClosures"]);
        ImmutableArray<DateOnly> closures = GetArray(calendar, "exceptionalClosures").EnumerateArray()
            .Select((item, index) => ParseDate(item, $"calendar.exceptionalClosures[{index}]"))
            .Order()
            .ToImmutableArray();
        if (closures.Distinct().Count() != closures.Length)
        {
            throw new ResearchConfigurationException("calendar.exceptionalClosures must be unique.");
        }

        JsonElement walk = GetObject(root, "walkForward");
        ValidateObject(walk, "walkForward", ["originStartSession", "originEndSession", "originStrideTradingSessions", "horizons", "trainingWindow", "evaluation"]);
        ImmutableArray<ForecastHorizon> horizons = GetArray(walk, "horizons").EnumerateArray()
            .Select((item, index) => new ForecastHorizon(GetArrayInt(item, $"walkForward.horizons[{index}]")))
            .ToImmutableArray();
        JsonElement trainingJson = GetObject(walk, "trainingWindow");
        ValidateObject(trainingJson, "walkForward.trainingWindow", ["mode", "minimumObservationCount", "missingSessionBehavior"], "maximumLookbackTradingSessions");
        TrainingWindowMode mode = ParseEnum<TrainingWindowMode>(GetString(trainingJson, "mode"), "walkForward.trainingWindow.mode");
        int? lookback = GetOptionalInt(trainingJson, "maximumLookbackTradingSessions");
        TrainingWindowSpecification training;
        try
        {
            training = new TrainingWindowSpecification(
                mode,
                GetInt(trainingJson, "minimumObservationCount"),
                lookback,
                ParseEnum<MissingSessionBehavior>(GetString(trainingJson, "missingSessionBehavior"), "walkForward.trainingWindow.missingSessionBehavior"));
        }
        catch (ArgumentException exception)
        {
            throw new ResearchConfigurationException("walkForward.trainingWindow is invalid.", exception);
        }

        JsonElement evaluationJson = GetObject(walk, "evaluation");
        ValidateObject(evaluationJson, "walkForward.evaluation", ["targetWindowStartSession", "targetWindowEndSession", "metrics", "missingOutcomePolicy", "directionalAccuracyTiePolicy", "relativeMetricDenominatorPolicy", "evaluationAsOfUtc"]);
        ImmutableArray<ForecastMetric> metrics = GetArray(evaluationJson, "metrics").EnumerateArray()
            .Select((item, index) => ParseEnum<ForecastMetric>(GetJsonString(item, $"walkForward.evaluation.metrics[{index}]"), "walkForward.evaluation.metrics"))
            .ToImmutableArray();
        DateTimeOffset asOf = ParseUtc(GetString(evaluationJson, "evaluationAsOfUtc"), "walkForward.evaluation.evaluationAsOfUtc");
        ForecastEvaluationSpecification evaluation;
        WalkForwardSpecification walkForward;
        try
        {
            evaluation = new ForecastEvaluationSpecification(
                ParseDate(GetProperty(evaluationJson, "targetWindowStartSession"), "walkForward.evaluation.targetWindowStartSession"),
                ParseDate(GetProperty(evaluationJson, "targetWindowEndSession"), "walkForward.evaluation.targetWindowEndSession"),
                metrics,
                ParseEnum<MissingOutcomePolicy>(GetString(evaluationJson, "missingOutcomePolicy"), "walkForward.evaluation.missingOutcomePolicy"),
                ParseEnum<DirectionalAccuracyTiePolicy>(GetString(evaluationJson, "directionalAccuracyTiePolicy"), "walkForward.evaluation.directionalAccuracyTiePolicy"),
                ParseEnum<RelativeMetricDenominatorPolicy>(GetString(evaluationJson, "relativeMetricDenominatorPolicy"), "walkForward.evaluation.relativeMetricDenominatorPolicy"));
            walkForward = new WalkForwardSpecification(
                ParseDate(GetProperty(walk, "originStartSession"), "walkForward.originStartSession"),
                ParseDate(GetProperty(walk, "originEndSession"), "walkForward.originEndSession"),
                GetInt(walk, "originStrideTradingSessions"),
                horizons,
                ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
                training,
                evaluation);
        }
        catch (ArgumentException exception)
        {
            throw new ResearchConfigurationException("walkForward or evaluation configuration is invalid.", exception);
        }

        JsonElement modelsJson = GetArray(root, "models");
        ImmutableArray<A1ResearchModelSpecification>.Builder models = ImmutableArray.CreateBuilder<A1ResearchModelSpecification>();
        foreach (JsonElement modelJson in modelsJson.EnumerateArray())
        {
            ValidateObject(modelJson, "models[]", ["identifier", "version", "configuration"], "seed");
            string identifier = GetString(modelJson, "identifier");
            string version = GetString(modelJson, "version");
            CanonicalJsonConfiguration configuration = ParseConfiguration(GetObject(modelJson, "configuration"), "models[].configuration");
            long? seed = GetOptionalLong(modelJson, "seed");
            IForecastModel model = CreateModel(identifier, version);
            if (model.Identity.ImplementationMetadata is null
                && !string.Equals(model.Identity.ModelVersion, version, StringComparison.Ordinal))
            {
                throw new ResearchConfigurationException($"Configured model version '{identifier}/{version}' does not match the implementation version '{model.Identity.ModelVersion}'.");
            }

            models.Add(new A1ResearchModelSpecification(model.Identity, configuration, seed));
        }

        if (models.Count == 0)
        {
            throw new ResearchConfigurationException("At least one model is required.");
        }

        string storageDirectory = ResolvePath(baseDirectory, GetString(root, "storageDirectory"));
        return new A1ResearchRunConfiguration(
            csvPath,
            outcomePath,
            snapshotId,
            instrument,
            sourceId,
            datasetId,
            datasetVersion,
            adjustment,
            adjustmentDescription,
            GetString(calendar, "identifier"),
            GetString(calendar, "version"),
            GetString(calendar, "sessionPolicyVersion"),
            closures,
            walkForward,
            models.ToImmutable(),
            asOf,
            storageDirectory);
    }

    internal static IForecastModel CreateModel(string identifier, string version)
    {
        IForecastModel model = identifier switch
        {
            "baseline.naive" => new NaiveForecastModel(),
            "baseline.drift" => new HistoricalDriftForecastModel(),
            TensorSpaceHarmonicForecastModel.ModelIdentifier => new TensorSpaceHarmonicForecastModel(),
            _ => throw new ResearchConfigurationException($"Unsupported A1 model identifier '{identifier}'.")
        };
        if (!string.Equals(model.Identity.ModelVersion, version, StringComparison.Ordinal))
        {
            throw new ResearchConfigurationException($"Model '{identifier}' version '{version}' is not supported; installed implementation is '{model.Identity.ModelVersion}'.");
        }

        return model;
    }

    private static CanonicalJsonConfiguration ParseConfiguration(JsonElement value, string path)
    {
        try
        {
            return new CanonicalJsonConfiguration(value.GetRawText());
        }
        catch (ArgumentException exception)
        {
            throw new ResearchConfigurationException($"{path} must be a canonicalizable JSON object.", exception);
        }
    }

    private static string ResolvePath(string baseDirectory, string value) => Path.GetFullPath(value, baseDirectory);

    private static void ValidateObject(JsonElement value, string path, string[] required, params string[] optional)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ResearchConfigurationException($"{path} must be an object.");
        }

        HashSet<string> allowed = new(required, StringComparer.Ordinal);
        allowed.UnionWith(optional);
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                throw new ResearchConfigurationException($"{path} contains duplicate property '{property.Name}'.");
            }

            if (!allowed.Contains(property.Name))
            {
                throw new ResearchConfigurationException($"{path} contains unknown property '{property.Name}'.");
            }
        }

        foreach (string name in required)
        {
            if (!seen.Contains(name))
            {
                throw new ResearchConfigurationException($"{path}.{name} is required.");
            }
        }
    }

    private static JsonElement GetProperty(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value) ? value : throw new ResearchConfigurationException($"Required property '{name}' is missing.");

    private static JsonElement GetObject(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ResearchConfigurationException($"{name} must be an object.");
        }

        return value;
    }

    private static JsonElement GetArray(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new ResearchConfigurationException($"{name} must be an array.");
        }

        return value;
    }

    private static string GetString(JsonElement parent, string name) => GetJsonString(GetProperty(parent, name), name);

    private static string GetJsonString(JsonElement element, string name)
    {
        string? value = element.ValueKind == JsonValueKind.String ? element.GetString()?.Trim() : null;
        return !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl)
            ? value
            : throw new ResearchConfigurationException($"{name} must be a nonempty string without control characters.");
    }

    private static string? GetOptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return GetJsonString(value, name);
    }

    private static int GetInt(JsonElement parent, string name) => GetArrayInt(GetProperty(parent, name), name);

    private static int GetArrayInt(JsonElement value, string name) => value.TryGetInt32(out int parsed)
        ? parsed
        : throw new ResearchConfigurationException($"{name} must be an integer.");

    private static int? GetOptionalInt(JsonElement parent, string name) => !parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null
        ? null
        : GetArrayInt(value, name);

    private static long? GetOptionalLong(JsonElement parent, string name) => !parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null
        ? null
        : value.TryGetInt64(out long parsed) ? parsed : throw new ResearchConfigurationException($"{name} must be an integer or null.");

    private static DateOnly ParseDate(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.String
        && DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed)
        && parsed != default
            ? parsed
            : throw new ResearchConfigurationException($"{name} must be a valid yyyy-MM-dd date.");

    private static DateTimeOffset ParseUtc(string value, string name) =>
        DateTimeOffset.TryParseExact(value, TimestampFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset parsed)
        && parsed != default
            ? parsed
            : throw new ResearchConfigurationException($"{name} must be a non-default UTC timestamp ending in Z.");

    private static TEnum ParseEnum<TEnum>(string value, string name)
        where TEnum : struct, Enum => Enum.TryParse(value, true, out TEnum parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new ResearchConfigurationException($"{name} has an unsupported value.");
}
