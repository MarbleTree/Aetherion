using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Models;

namespace Aetherion.Application.Research.Historical;

public enum HistoricalResearchMode
{
    StrictPointInTime = 0,
    Retrospective = 1,
}

public sealed record HistoricalResearchModelConfiguration(
    ForecastModelIdentity Identity,
    CanonicalJsonConfiguration Configuration);

public sealed class HistoricalResearchRunConfiguration
{
    private const int MaximumConfigurationBytes = 1_048_576;
    private static readonly string[] TimestampFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];
    private static readonly string[] RequiredModelIdentifiers = ["baseline.naive", "baseline.drift", TensorSpaceHarmonicForecastModel.ModelIdentifier];

    private HistoricalResearchRunConfiguration(
        string historicalDataStore,
        string historicalImportId,
        string researchStore,
        string expectedInstrumentId,
        string calendarIdentifier,
        string calendarVersion,
        HistoricalResearchMode mode,
        DateOnly originStartSession,
        DateOnly originEndSession,
        int originStrideTradingSessions,
        DateOnly evaluationStartSession,
        DateOnly evaluationEndSession,
        ImmutableArray<ForecastHorizon> horizons,
        TrainingWindowSpecification trainingWindow,
        ForecastEvaluationSpecification evaluation,
        DateTimeOffset? evaluationAsOfUtc,
        string evaluationAsOfPolicy,
        bool acceptQualityWarnings,
        ImmutableArray<HistoricalResearchModelConfiguration> models)
    {
        HistoricalDataStore = historicalDataStore;
        HistoricalImportId = historicalImportId;
        ResearchStore = researchStore;
        ExpectedInstrumentId = expectedInstrumentId;
        CalendarIdentifier = calendarIdentifier;
        CalendarVersion = calendarVersion;
        Mode = mode;
        OriginStartSession = originStartSession;
        OriginEndSession = originEndSession;
        OriginStrideTradingSessions = originStrideTradingSessions;
        EvaluationStartSession = evaluationStartSession;
        EvaluationEndSession = evaluationEndSession;
        Horizons = horizons;
        TrainingWindow = trainingWindow;
        Evaluation = evaluation;
        EvaluationAsOfUtc = evaluationAsOfUtc;
        EvaluationAsOfPolicy = evaluationAsOfPolicy;
        AcceptQualityWarnings = acceptQualityWarnings;
        Models = models;

        TensorSpaceHarmonicForecastConfiguration harmonic = TensorSpaceHarmonicForecastConfiguration.Parse(
            models.Single(model => model.Identity.ModelIdentifier == TensorSpaceHarmonicForecastModel.ModelIdentifier).Configuration);
        if (trainingWindow.MinimumObservationCount < harmonic.MinimumObservations)
        {
            throw new HistoricalResearchConfigurationException(
                "trainingWindow.minimumObservationCount must meet the configured harmonic model minimumObservations.");
        }
    }

    public string HistoricalDataStore { get; }
    public string HistoricalImportId { get; }
    public string ResearchStore { get; }
    public string ExpectedInstrumentId { get; }
    public string CalendarIdentifier { get; }
    public string CalendarVersion { get; }
    public HistoricalResearchMode Mode { get; }
    public DateOnly OriginStartSession { get; }
    public DateOnly OriginEndSession { get; }
    public int OriginStrideTradingSessions { get; }
    public DateOnly EvaluationStartSession { get; }
    public DateOnly EvaluationEndSession { get; }
    public ImmutableArray<ForecastHorizon> Horizons { get; }
    public TrainingWindowSpecification TrainingWindow { get; }
    public ForecastEvaluationSpecification Evaluation { get; }
    public DateTimeOffset? EvaluationAsOfUtc { get; }
    public string EvaluationAsOfPolicy { get; }
    public bool AcceptQualityWarnings { get; }
    public ImmutableArray<HistoricalResearchModelConfiguration> Models { get; }

    internal static HistoricalResearchRunConfiguration CreateForReplay(
        HistoricalForecastReplayRequest request,
        DateOnly originSession,
        ImmutableArray<DateOnly> targetSessions)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (targetSessions.Length != 5 || targetSessions.IsDefaultOrEmpty)
        {
            throw new ArgumentException("A replay configuration requires exactly five scheduled target sessions.", nameof(targetSessions));
        }

        ImmutableArray<HistoricalResearchModelConfiguration>.Builder models = ImmutableArray.CreateBuilder<HistoricalResearchModelConfiguration>(request.ModelIdentities.Length);
        foreach (ForecastModelIdentity identity in request.ModelIdentities)
        {
            IForecastModel model = A1ResearchRunConfiguration.CreateModel(identity.ModelIdentifier, identity.ModelVersion);
            CanonicalJsonConfiguration modelConfiguration = identity.ModelIdentifier == TensorSpaceHarmonicForecastModel.ModelIdentifier
                ? TensorSpaceHarmonicForecastConfiguration.Default.ToCanonicalConfiguration()
                : CanonicalJsonConfiguration.Empty;
            models.Add(new HistoricalResearchModelConfiguration(model.Identity, modelConfiguration));
        }

        ForecastEvaluationSpecification evaluation = new(
            targetSessions[0],
            targetSessions[^1],
            Enum.GetValues<ForecastMetric>(),
            MissingOutcomePolicy.RetainAsUnscored,
            request.DirectionalAccuracyTiePolicy,
            RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero);
        return new HistoricalResearchRunConfiguration(
            request.HistoricalDataStoreDirectory,
            request.HistoricalImportId,
            request.ResearchStoreDirectory,
            request.ExpectedInstrumentId,
            request.CalendarIdentifier,
            request.CalendarVersion,
            request.ResearchMode,
            originSession,
            originSession,
            1,
            targetSessions[0],
            targetSessions[^1],
            request.Horizons,
            request.TrainingWindow,
            evaluation,
            request.EvaluationAsOfUtc,
            request.ResearchMode == HistoricalResearchMode.StrictPointInTime
                ? "ExplicitUtcTimestamp"
                : "RetrospectiveImportedSnapshot",
            request.AcceptQualityWarnings,
            models.ToImmutable());
    }

    public static async Task<HistoricalResearchRunConfiguration> LoadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        try
        {
            await using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaximumConfigurationBytes)
            {
                throw new HistoricalResearchConfigurationException("Historical research configuration exceeds the 1 MiB size limit.");
            }

            using JsonDocument document = await JsonDocument.ParseAsync(
                stream,
                new JsonDocumentOptions { MaxDepth = 32 },
                cancellationToken).ConfigureAwait(false);
            ValidateNoDuplicateProperties(document.RootElement);
            return Parse(document.RootElement, Path.GetDirectoryName(fullPath)!);
        }
        catch (HistoricalResearchConfigurationException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            throw new HistoricalResearchConfigurationException("Historical research configuration could not be read as strict UTF-8 JSON.", exception);
        }
    }

    private static HistoricalResearchRunConfiguration Parse(JsonElement root, string baseDirectory)
    {
        ValidateObject(root, "configuration", [
            "schemaVersion", "historicalDataStore", "historicalImportId", "researchStore", "expectedInstrumentId",
            "calendar", "researchMode", "originStartSession", "originEndSession", "originStrideTradingSessions",
            "evaluationStartSession", "evaluationEndSession", "horizons", "trainingWindow", "evaluation",
            "evaluationAsOfPolicy", "acceptQualityWarnings", "models"], "evaluationAsOfUtc");
        if (GetInt(root, "schemaVersion") != 1)
        {
            throw new HistoricalResearchConfigurationException("Historical research configuration schemaVersion must be 1.");
        }

        string historicalDataStore = ResolvePath(baseDirectory, GetString(root, "historicalDataStore"));
        string historicalImportId = GetString(root, "historicalImportId");
        string researchStore = ResolvePath(baseDirectory, GetString(root, "researchStore"));
        string expectedInstrumentId = GetString(root, "expectedInstrumentId");

        JsonElement calendarJson = GetObject(root, "calendar");
        ValidateObject(calendarJson, "calendar", ["identifier", "version"]);
        string calendarIdentifier = GetString(calendarJson, "identifier");
        string calendarVersion = GetString(calendarJson, "version");
        HistoricalResearchMode mode = ParseEnum<HistoricalResearchMode>(GetString(root, "researchMode"), "researchMode");

        DateOnly originStart = GetDate(root, "originStartSession");
        DateOnly originEnd = GetDate(root, "originEndSession");
        int originStride = GetInt(root, "originStrideTradingSessions");
        DateOnly evaluationStart = GetDate(root, "evaluationStartSession");
        DateOnly evaluationEnd = GetDate(root, "evaluationEndSession");
        if (originStart > originEnd || originStride <= 0 || evaluationStart > evaluationEnd)
        {
            throw new HistoricalResearchConfigurationException("Origin and evaluation ranges must be ordered and origin stride must be positive.");
        }

        ImmutableArray<int> horizonValues = GetArray(root, "horizons").EnumerateArray()
            .Select((item, index) => GetArrayInt(item, $"horizons[{index}]"))
            .ToImmutableArray();
        if (!horizonValues.SequenceEqual([1, 2, 3, 4, 5]))
        {
            throw new HistoricalResearchConfigurationException("horizons must be exactly [1, 2, 3, 4, 5] trading sessions.");
        }

        JsonElement trainingJson = GetObject(root, "trainingWindow");
        ValidateObject(trainingJson, "trainingWindow", ["mode", "minimumObservationCount", "missingSessionBehavior"], "maximumLookbackTradingSessions");
        TrainingWindowSpecification trainingWindow;
        try
        {
            trainingWindow = new TrainingWindowSpecification(
                ParseEnum<TrainingWindowMode>(GetString(trainingJson, "mode"), "trainingWindow.mode"),
                GetInt(trainingJson, "minimumObservationCount"),
                GetOptionalInt(trainingJson, "maximumLookbackTradingSessions"),
                ParseEnum<MissingSessionBehavior>(GetString(trainingJson, "missingSessionBehavior"), "trainingWindow.missingSessionBehavior"));
        }
        catch (ArgumentException exception)
        {
            throw new HistoricalResearchConfigurationException("trainingWindow is invalid.", exception);
        }

        JsonElement evaluationJson = GetObject(root, "evaluation");
        ValidateObject(evaluationJson, "evaluation", ["metrics", "missingOutcomePolicy", "directionalAccuracyTiePolicy", "relativeMetricDenominatorPolicy"]);
        ImmutableArray<ForecastMetric> metrics = GetArray(evaluationJson, "metrics").EnumerateArray()
            .Select((item, index) => ParseEnum<ForecastMetric>(GetJsonString(item, $"evaluation.metrics[{index}]"), "evaluation.metrics"))
            .ToImmutableArray();
        if (!metrics.Order().SequenceEqual(Enum.GetValues<ForecastMetric>().Order()))
        {
            throw new HistoricalResearchConfigurationException("evaluation.metrics must include MAE, RMSE, directional accuracy, and relative MAE versus naive.");
        }

        ForecastEvaluationSpecification evaluation = new(
            evaluationStart,
            evaluationEnd,
            metrics,
            ParseEnum<MissingOutcomePolicy>(GetString(evaluationJson, "missingOutcomePolicy"), "evaluation.missingOutcomePolicy"),
            ParseEnum<DirectionalAccuracyTiePolicy>(GetString(evaluationJson, "directionalAccuracyTiePolicy"), "evaluation.directionalAccuracyTiePolicy"),
            ParseEnum<RelativeMetricDenominatorPolicy>(GetString(evaluationJson, "relativeMetricDenominatorPolicy"), "evaluation.relativeMetricDenominatorPolicy"));
        if (evaluation.MissingOutcomePolicy != MissingOutcomePolicy.RetainAsUnscored
            || evaluation.RelativeMetricDenominatorPolicy != RelativeMetricDenominatorPolicy.MarkUndefinedWhenNaiveMaeIsZero)
        {
            throw new HistoricalResearchConfigurationException(
                "Historical research requires RetainAsUnscored and MarkUndefinedWhenNaiveMaeIsZero evaluation policies.");
        }

        string evaluationAsOfPolicy = GetString(root, "evaluationAsOfPolicy");
        DateTimeOffset? evaluationAsOfUtc = GetOptionalUtc(root, "evaluationAsOfUtc");
        if (mode == HistoricalResearchMode.StrictPointInTime
            && (evaluationAsOfPolicy != "ExplicitUtcTimestamp" || !evaluationAsOfUtc.HasValue))
        {
            throw new HistoricalResearchConfigurationException("StrictPointInTime requires evaluationAsOfPolicy=ExplicitUtcTimestamp and evaluationAsOfUtc.");
        }

        if (mode == HistoricalResearchMode.Retrospective
            && (evaluationAsOfPolicy != "RetrospectiveImportedSnapshot" || evaluationAsOfUtc.HasValue))
        {
            throw new HistoricalResearchConfigurationException(
                "Retrospective mode requires evaluationAsOfPolicy=RetrospectiveImportedSnapshot and no evaluationAsOfUtc.");
        }

        bool acceptQualityWarnings = GetBoolean(root, "acceptQualityWarnings");
        ImmutableArray<HistoricalResearchModelConfiguration> models = ParseModels(GetArray(root, "models"));
        return new HistoricalResearchRunConfiguration(
            historicalDataStore,
            historicalImportId,
            researchStore,
            expectedInstrumentId,
            calendarIdentifier,
            calendarVersion,
            mode,
            originStart,
            originEnd,
            originStride,
            evaluationStart,
            evaluationEnd,
            horizonValues.Select(value => new ForecastHorizon(value)).ToImmutableArray(),
            trainingWindow,
            evaluation,
            evaluationAsOfUtc,
            evaluationAsOfPolicy,
            acceptQualityWarnings,
            models);
    }

    private static ImmutableArray<HistoricalResearchModelConfiguration> ParseModels(JsonElement array)
    {
        ImmutableArray<HistoricalResearchModelConfiguration>.Builder models = ImmutableArray.CreateBuilder<HistoricalResearchModelConfiguration>();
        foreach (JsonElement item in array.EnumerateArray())
        {
            ValidateObject(item, "models[]", ["identifier", "version", "configuration"]);
            string identifier = GetString(item, "identifier");
            string version = GetString(item, "version");
            CanonicalJsonConfiguration configuration;
            try
            {
                configuration = new CanonicalJsonConfiguration(GetObject(item, "configuration").GetRawText());
            }
            catch (ArgumentException exception)
            {
                throw new HistoricalResearchConfigurationException($"Model '{identifier}' configuration is invalid.", exception);
            }

            IForecastModel model = A1ResearchRunConfiguration.CreateModel(identifier, version);
            _ = new WalkForwardModelDefinition(model, configuration);
            models.Add(new HistoricalResearchModelConfiguration(model.Identity, configuration));
        }

        if (models.Count != RequiredModelIdentifiers.Length
            || !models.Select(model => model.Identity.ModelIdentifier).Order(StringComparer.Ordinal)
                .SequenceEqual(RequiredModelIdentifiers.Order(StringComparer.Ordinal), StringComparer.Ordinal))
        {
            throw new HistoricalResearchConfigurationException("models must specify baseline.naive, baseline.drift, and tensorspace.harmonic exactly once.");
        }

        return models.OrderBy(model => model.Identity.ModelIdentifier, StringComparer.Ordinal).ToImmutableArray();
    }

    private static void ValidateNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> properties = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!properties.Add(property.Name))
                {
                    throw new HistoricalResearchConfigurationException($"Configuration contains duplicate property '{property.Name}'.");
                }

                ValidateNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                ValidateNoDuplicateProperties(item);
            }
        }
    }

    private static void ValidateObject(JsonElement value, string path, string[] required, params string[] optional)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new HistoricalResearchConfigurationException($"{path} must be an object.");
        }

        HashSet<string> allowed = new(required, StringComparer.Ordinal);
        allowed.UnionWith(optional);
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
            {
                throw new HistoricalResearchConfigurationException($"{path} contains unsupported property '{property.Name}'.");
            }

            seen.Add(property.Name);
        }

        foreach (string name in required)
        {
            if (!seen.Contains(name))
            {
                throw new HistoricalResearchConfigurationException($"{path}.{name} is required.");
            }
        }
    }

    private static JsonElement GetProperty(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value)
            ? value
            : throw new HistoricalResearchConfigurationException($"Required property '{name}' is missing.");

    private static JsonElement GetObject(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new HistoricalResearchConfigurationException($"{name} must be an object.");
        }

        return value;
    }

    private static JsonElement GetArray(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new HistoricalResearchConfigurationException($"{name} must be an array.");
        }

        return value;
    }

    private static string GetString(JsonElement parent, string name) => GetJsonString(GetProperty(parent, name), name);

    private static string GetJsonString(JsonElement value, string path) =>
        value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
        && !value.GetString()!.Any(char.IsControl)
            ? value.GetString()!.Trim()
            : throw new HistoricalResearchConfigurationException($"{path} must be a nonempty string without control characters.");

    private static int GetInt(JsonElement parent, string name) => GetArrayInt(GetProperty(parent, name), name);

    private static int GetArrayInt(JsonElement value, string path) => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int parsed)
        ? parsed
        : throw new HistoricalResearchConfigurationException($"{path} must be an integer.");

    private static int? GetOptionalInt(JsonElement parent, string name) =>
        !parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null
            ? null
            : GetArrayInt(value, name);

    private static DateOnly GetDate(JsonElement parent, string name) => ParseDate(GetProperty(parent, name), name);

    private static DateOnly ParseDate(JsonElement value, string path) =>
        value.ValueKind == JsonValueKind.String
        && DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed)
        && parsed != default
            ? parsed
            : throw new HistoricalResearchConfigurationException($"{path} must be a valid yyyy-MM-dd date.");

    private static DateTimeOffset? GetOptionalUtc(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string timestamp = GetJsonString(value, name);
        return DateTimeOffset.TryParseExact(
            timestamp,
            TimestampFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset parsed)
            && parsed != default
                ? parsed
                : throw new HistoricalResearchConfigurationException($"{name} must be a non-default UTC timestamp ending in Z.");
    }

    private static bool GetBoolean(JsonElement parent, string name) => GetProperty(parent, name).ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new HistoricalResearchConfigurationException($"{name} must be a JSON boolean.")
    };

    private static TEnum ParseEnum<TEnum>(string value, string path)
        where TEnum : struct, Enum => Enum.TryParse(value, ignoreCase: true, out TEnum parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new HistoricalResearchConfigurationException($"{path} has an unsupported value.");

    private static string ResolvePath(string baseDirectory, string value) => Path.GetFullPath(value, baseDirectory);
}

public sealed class HistoricalResearchConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
