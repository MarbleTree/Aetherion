using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Calendars;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

internal static class A1ResearchArtifactConsistencyValidator
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private static readonly string[] SpecificationProperties = [
        "fingerprintSchema", "specificationSchemaVersion", "instrumentId", "marketDataFingerprint", "adjustmentPolicy",
        "sourceId", "datasetId", "datasetVersion", "providerAdjustmentDescription", "calendarIdentifier",
        "calendarVersion", "calendarConfiguration", "sessionPolicyVersion", "walkForward", "models",
        "evaluationSchemaVersion", "evaluationAsOfUtc", "evaluationPolicy", "outcomeSnapshotFingerprint",
        "outcomeSourceId", "outcomeDatasetId", "outcomeDatasetVersion", "outcomeAdjustmentMetadata", "algorithmIdentities"];
    private static readonly string[] WalkForwardProperties = [
        "schemaVersion", "originStartSession", "originEndSession", "originStrideTradingSessions", "forecastHorizons",
        "cutoffPolicy", "trainingWindow"];
    private static readonly string[] TrainingWindowProperties = [
        "schemaVersion", "mode", "minimumObservationCount", "maximumLookbackTradingSessions", "missingSessionBehavior"];
    private static readonly string[] EvaluationPolicyProperties = [
        "targetWindowStartSession", "targetWindowEndSession", "metrics", "missingOutcomePolicy",
        "directionalAccuracyTiePolicy", "relativeMetricDenominatorPolicy"];
    private static readonly string[] ModelProperties = [
        "modelIdentifier", "modelVersion", "implementationMetadata", "configuration", "seed"];
    private static readonly string[] ForecastProperties = [
        "modelIdentity", "modelConfiguration", "instrumentId", "originSession", "originCutoffUtc", "originAdjustedClose",
        "horizonTradingSessions", "targetSession", "originStatus", "modelExecutionStatus", "forecastStatus",
        "predictedAdjustedClose", "diagnostics"];
    private static readonly string[] ModelIdentityProperties = ["modelIdentifier", "modelVersion", "implementationMetadata"];
    private static readonly string[] EvaluationProperties = [
        "instrumentId", "modelIdentity", "modelConfiguration", "originSession", "originCutoffUtc", "targetSession",
        "horizonTradingSessions", "forecastStatus", "predictedAdjustedClose", "originAdjustedClose", "outcomeStatus",
        "actualAdjustedClose", "outcomeAvailableAtUtc", "evaluationDisposition", "absoluteError", "squaredError",
        "predictedDirection", "actualDirection", "directionallyCorrect", "diagnostics"];
    private static readonly string[] MetricGroupProperties = [
        "instrumentId", "modelIdentity", "modelConfiguration", "horizonTradingSessions", "metrics", "coverage", "matchedNaiveComparison"];
    private static readonly string[] MetricProperties = ["metric", "status", "value", "exactPriceValue", "numerator", "denominator"];
    private static readonly string[] CoverageProperties = [
        "totalPlannedForecastRows", "successfulForecastRows", "failedForecastRows", "outcomesAvailable", "outcomesMissing",
        "outcomesNotYetAvailable", "outcomesAvailabilityUnknown", "outcomesInvalid", "scoreableRows",
        "rowsExcludedFromEvaluationWindow", "directionallyScoreableRows", "matchedNaiveComparisonRows"];
    private static readonly string[] MatchedProperties = [
        "modelScoreableRows", "naiveScoreableRows", "matchedRows", "modelForecastFailuresExcluded",
        "naiveForecastFailuresExcluded", "modelOtherUnmatchedRows", "naiveOtherUnmatchedRows", "modelMatchedMae", "naiveMatchedMae"];
    private static readonly string[] ManifestProperties = [
        "artifactSchema", "schemaVersion", "executionId", "experimentFingerprint", "executionStatus", "createdAtUtc",
        "startedAtUtc", "completedAtUtc", "marketDataFingerprint", "outcomeSnapshotFingerprint", "instrumentId",
        "adjustmentPolicy", "sourceId", "datasetId",
        "datasetVersion", "outcomeSourceId", "outcomeDatasetId", "outcomeDatasetVersion", "outcomeAdjustmentMetadata",
        "calendarIdentifier", "calendarVersion", "calendarConfiguration", "sessionPolicyVersion", "walkForward",
        "evaluationPolicy", "evaluationAsOfUtc", "runtime", "models", "artifactInventory", "knownLimitations"];
    private static readonly string[] OptionalManifestProperties = [
        "providerAdjustmentDescription", "algorithmIdentities", "forecastSnapshotRetrievedAtUtc", "outcomeSnapshotRetrievedAtUtc"];

    public static void Validate(
        A1ResearchExecutionRecord execution,
        byte[] manifestBytes,
        IReadOnlyDictionary<string, byte[]> artifacts)
    {
        try
        {
            using JsonDocument specificationArtifact = JsonDocument.Parse(artifacts["specification.json"]);
            using JsonDocument forecastArtifact = JsonDocument.Parse(artifacts["forecasts.json"]);
            using JsonDocument evaluationArtifact = JsonDocument.Parse(artifacts["evaluation.json"]);
            using JsonDocument metricArtifact = JsonDocument.Parse(artifacts["metrics.json"]);
            using JsonDocument manifestDocument = JsonDocument.Parse(manifestBytes);

            JsonElement specificationRoot = specificationArtifact.RootElement;
            JsonElement specification = Property(specificationRoot, "specification");
            ValidateSpecificationEnvelope(execution, specificationRoot, specification);
            SpecificationView spec = ReadSpecification(specification);
            ValidateManifest(execution, manifestDocument.RootElement, specification, spec);
            List<ForecastView> forecasts = ValidateForecasts(execution, forecastArtifact.RootElement, spec);
            List<EvaluationView> evaluations = ValidateEvaluations(
                execution,
                evaluationArtifact.RootElement,
                spec,
                forecasts);
            ValidateMetrics(
                metricArtifact.RootElement,
                spec,
                evaluations,
                String(evaluationArtifact.RootElement, "evaluationStatus"));
        }
        catch (A1ResearchStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException
            or InvalidOperationException or OverflowException or NotSupportedException)
        {
            throw new CorruptA1ResearchArtifactException("A1 artifacts are semantically inconsistent with their canonical research specification.", exception);
        }
    }

    private static void ValidateSpecificationEnvelope(
        A1ResearchExecutionRecord execution,
        JsonElement root,
        JsonElement specification)
    {
        RequireProperties(specification, SpecificationProperties, "canonical specification");
        if (String(root, "experimentFingerprint") != execution.ExperimentFingerprint.Value
            || Integer(specification, "specificationSchemaVersion") != 1
            || String(specification, "fingerprintSchema") != A1ResearchExperimentFingerprint.SchemaIdentifier)
        {
            throw Invalid("Canonical specification schema or fingerprint does not match the execution record.");
        }

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            specification.WriteTo(writer);
        }

        string actual = $"{A1ResearchExperimentFingerprint.SchemaIdentifier}:{Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant()}";
        if (!string.Equals(actual, execution.ExperimentFingerprint.Value, StringComparison.Ordinal))
        {
            throw Invalid("Canonical specification content does not recompute to the stored experiment fingerprint.");
        }
    }

    private static SpecificationView ReadSpecification(JsonElement specification)
    {
        string instrumentId = String(specification, "instrumentId");
        _ = new Aetherion.Domain.Entities.Instrument(instrumentId, "A", "A", "A");
        string marketFingerprint = SnapshotFingerprint(String(specification, "marketDataFingerprint"));
        string outcomeFingerprint = SnapshotFingerprint(String(specification, "outcomeSnapshotFingerprint"));
        string adjustmentPolicy = EnumName<Aetherion.Domain.MarketData.PriceAdjustmentPolicy>(specification, "adjustmentPolicy");
        if (adjustmentPolicy == nameof(Aetherion.Domain.MarketData.PriceAdjustmentPolicy.Unknown))
        {
            throw Invalid("Canonical specification cannot use an unknown adjustment policy.");
        }
        JsonElement walkForward = Property(specification, "walkForward");
        RequireProperties(walkForward, WalkForwardProperties, "walk-forward specification");
        if (Integer(walkForward, "schemaVersion") != 1)
        {
            throw Invalid("Unsupported walk-forward specification schema.");
        }

        DateOnly originStart = Date(walkForward, "originStartSession");
        DateOnly originEnd = Date(walkForward, "originEndSession");
        int stride = Integer(walkForward, "originStrideTradingSessions");
        if (stride <= 0 || originStart > originEnd)
        {
            throw Invalid("Walk-forward origin range or stride is invalid.");
        }

        JsonElement horizonArray = Property(walkForward, "forecastHorizons");
        if (horizonArray.ValueKind != JsonValueKind.Array || horizonArray.GetArrayLength() == 0)
        {
            throw Invalid("Walk-forward horizons must be a non-empty array.");
        }

        int[] horizons = horizonArray.EnumerateArray().Select(ReadInteger).ToArray();
        if (horizons.Any(horizon => horizon <= 0)
            || horizons.Distinct().Count() != horizons.Length
            || !horizons.SequenceEqual(horizons.Order()))
        {
            throw Invalid("Walk-forward horizons must be unique positive values in canonical order.");
        }

        string cutoffPolicy = EnumName<ForecastOriginCutoffPolicy>(walkForward, "cutoffPolicy");
        JsonElement trainingWindow = Property(walkForward, "trainingWindow");
        RequireProperties(trainingWindow, TrainingWindowProperties, "training-window specification");
        if (Integer(trainingWindow, "schemaVersion") != 1)
        {
            throw Invalid("Unsupported training-window schema.");
        }

        string trainingMode = EnumName<TrainingWindowMode>(trainingWindow, "mode");
        int minimumObservations = Integer(trainingWindow, "minimumObservationCount");
        int? maximumLookback = NullableInteger(trainingWindow, "maximumLookbackTradingSessions");
        string missingSessionBehavior = EnumName<MissingSessionBehavior>(trainingWindow, "missingSessionBehavior");

        JsonElement evaluationPolicy = Property(specification, "evaluationPolicy");
        RequireProperties(evaluationPolicy, EvaluationPolicyProperties, "evaluation policy");
        if (Integer(specification, "evaluationSchemaVersion") != 1)
        {
            throw Invalid("Unsupported evaluation specification schema.");
        }

        DateOnly targetStart = Date(evaluationPolicy, "targetWindowStartSession");
        DateOnly targetEnd = Date(evaluationPolicy, "targetWindowEndSession");
        if (targetStart > targetEnd)
        {
            throw Invalid("Evaluation target-session range is invalid.");
        }

        JsonElement metricArray = Property(evaluationPolicy, "metrics");
        if (metricArray.ValueKind != JsonValueKind.Array || metricArray.GetArrayLength() == 0)
        {
            throw Invalid("Evaluation metrics must be a non-empty array.");
        }

        string[] metrics = metricArray.EnumerateArray().Select(item => ReadEnumName<ForecastMetric>(item)).ToArray();
        if (metrics.Distinct(StringComparer.Ordinal).Count() != metrics.Length
            || !metrics.SequenceEqual(metrics.OrderBy(value => Enum.Parse<ForecastMetric>(value, false))))
        {
            throw Invalid("Evaluation metrics must be unique and in canonical order.");
        }

        string missingOutcomePolicy = EnumName<MissingOutcomePolicy>(evaluationPolicy, "missingOutcomePolicy");
        string tiePolicy = EnumName<DirectionalAccuracyTiePolicy>(evaluationPolicy, "directionalAccuracyTiePolicy");
        string denominatorPolicy = EnumName<RelativeMetricDenominatorPolicy>(evaluationPolicy, "relativeMetricDenominatorPolicy");
        DateTimeOffset evaluationAsOf = Timestamp(specification, "evaluationAsOfUtc");
        TrainingWindowSpecification typedTrainingWindow = new(
            Enum.Parse<TrainingWindowMode>(trainingMode, false),
            minimumObservations,
            maximumLookback,
            Enum.Parse<MissingSessionBehavior>(missingSessionBehavior, false));
        ForecastEvaluationSpecification typedEvaluation = new(
            targetStart,
            targetEnd,
            metrics.Select(metric => Enum.Parse<ForecastMetric>(metric, false)),
            Enum.Parse<MissingOutcomePolicy>(missingOutcomePolicy, false),
            Enum.Parse<DirectionalAccuracyTiePolicy>(tiePolicy, false),
            Enum.Parse<RelativeMetricDenominatorPolicy>(denominatorPolicy, false));
        _ = new WalkForwardSpecification(
            originStart,
            originEnd,
            stride,
            horizons.Select(horizon => new ForecastHorizon(horizon)),
            Enum.Parse<ForecastOriginCutoffPolicy>(cutoffPolicy, false),
            typedTrainingWindow,
            typedEvaluation);

        JsonElement modelArray = Property(specification, "models");
        if (modelArray.ValueKind != JsonValueKind.Array || modelArray.GetArrayLength() == 0)
        {
            throw Invalid("Specification models must be a non-empty array.");
        }

        List<ModelView> models = [];
        foreach (JsonElement model in modelArray.EnumerateArray())
        {
            RequireProperties(model, ModelProperties, "model specification");
            string modelId = String(model, "modelIdentifier");
            string modelVersion = String(model, "modelVersion");
            string? implementation = NullableConfiguration(model, "implementationMetadata");
            string configuration = Configuration(model, "configuration");
            long? seed = NullableInt64(model, "seed");
            _ = new ForecastModelIdentity(
                modelId,
                modelVersion,
                implementation is null ? null : new CanonicalJsonConfiguration(implementation));
            string identity = ModelIdentityKey(modelId, modelVersion, implementation);
            models.Add(new ModelView(modelId, modelVersion, implementation, configuration, seed, identity));
        }

        var sortedModels = models.OrderBy(model => model.ModelId, StringComparer.Ordinal)
            .ThenBy(model => model.ModelVersion, StringComparer.Ordinal)
            .ThenBy(model => model.ImplementationMetadata ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(model => model.Configuration, StringComparer.Ordinal)
            .ThenBy(model => model.Seed)
            .ToArray();
        if (!models.SequenceEqual(sortedModels)
            || models.Select(model => (model.Identity, model.Configuration, model.Seed)).Distinct().Count() != models.Count)
        {
            throw Invalid("Specification model identities/configurations are duplicated or not in canonical order.");
        }

        JsonElement calendarConfiguration = Property(specification, "calendarConfiguration");
        string canonicalCalendarConfiguration = ConfigurationValue(calendarConfiguration);
        JsonElement algorithmIdentities = Property(specification, "algorithmIdentities");
        string canonicalAlgorithmIdentities = ConfigurationValue(algorithmIdentities);

        return new SpecificationView(
            instrumentId,
            marketFingerprint,
            outcomeFingerprint,
            adjustmentPolicy,
            String(specification, "sourceId"),
            NullableString(specification, "datasetId"),
            String(specification, "datasetVersion"),
            NullableString(specification, "providerAdjustmentDescription"),
            String(specification, "calendarIdentifier"),
            String(specification, "calendarVersion"),
            canonicalCalendarConfiguration,
            canonicalAlgorithmIdentities,
            String(specification, "sessionPolicyVersion"),
            originStart,
            originEnd,
            stride,
            horizons,
            cutoffPolicy,
            trainingMode,
            minimumObservations,
            maximumLookback,
            missingSessionBehavior,
            targetStart,
            targetEnd,
            metrics,
            missingOutcomePolicy,
            tiePolicy,
            denominatorPolicy,
            evaluationAsOf,
            String(specification, "outcomeSourceId"),
            NullableString(specification, "outcomeDatasetId"),
            String(specification, "outcomeDatasetVersion"),
            NullableString(specification, "outcomeAdjustmentMetadata"),
            models);
    }

    private static void ValidateManifest(
        A1ResearchExecutionRecord execution,
        JsonElement manifest,
        JsonElement specification,
        SpecificationView spec)
    {
        RequireProperties(manifest, ManifestProperties, "artifact manifest", OptionalManifestProperties);
        if (String(manifest, "artifactSchema") != "aetherion.a1.execution-manifest"
            || Integer(manifest, "schemaVersion") != 1
            || String(manifest, "executionId") != execution.ExecutionId
            || String(manifest, "experimentFingerprint") != execution.ExperimentFingerprint.Value
            || String(manifest, "executionStatus") != A1ResearchExecutionStatus.Completed.ToString())
        {
            throw Invalid("Manifest execution identity, status, or schema is inconsistent.");
        }

        if (Timestamp(manifest, "createdAtUtc") != execution.CreatedAtUtc
            || NullableTimestamp(manifest, "startedAtUtc") != execution.StartedAtUtc
            || NullableTimestamp(manifest, "completedAtUtc") != execution.CompletedAtUtc
            || execution.Status != A1ResearchExecutionStatus.Completed
            || !execution.StartedAtUtc.HasValue
            || !execution.CompletedAtUtc.HasValue)
        {
            throw Invalid("Manifest lifecycle timestamps do not match the completed execution record.");
        }

        DateTimeOffset? forecastRetrievedAt = OptionalTimestamp(manifest, "forecastSnapshotRetrievedAtUtc");
        DateTimeOffset? outcomeRetrievedAt = OptionalTimestamp(manifest, "outcomeSnapshotRetrievedAtUtc");
        if ((forecastRetrievedAt.HasValue && forecastRetrievedAt.Value > execution.CompletedAtUtc!.Value)
            || (outcomeRetrievedAt.HasValue && outcomeRetrievedAt.Value > execution.CompletedAtUtc!.Value))
        {
            throw Invalid("Snapshot retrieval time cannot be later than experiment completion time.");
        }

        RequireEqual(manifest, "marketDataFingerprint", spec.MarketFingerprint);
        RequireEqual(manifest, "outcomeSnapshotFingerprint", spec.OutcomeFingerprint);
        RequireEqual(manifest, "instrumentId", spec.InstrumentId);
        RequireEqual(manifest, "adjustmentPolicy", spec.AdjustmentPolicy);
        if (manifest.TryGetProperty("providerAdjustmentDescription", out _))
        {
            RequireEqualNullable(manifest, "providerAdjustmentDescription", spec.ProviderAdjustmentDescription);
        }

        if (manifest.TryGetProperty("algorithmIdentities", out JsonElement algorithms)
            && ConfigurationValue(algorithms) != spec.AlgorithmIdentities)
        {
            throw Invalid("Manifest algorithm identities differ from the canonical specification.");
        }

        RequireEqual(manifest, "sourceId", spec.SourceId);
        RequireEqualNullable(manifest, "datasetId", spec.DatasetId);
        RequireEqual(manifest, "datasetVersion", spec.DatasetVersion);
        RequireEqual(manifest, "outcomeSourceId", spec.OutcomeSourceId);
        RequireEqualNullable(manifest, "outcomeDatasetId", spec.OutcomeDatasetId);
        RequireEqual(manifest, "outcomeDatasetVersion", spec.OutcomeDatasetVersion);
        RequireEqualNullable(manifest, "outcomeAdjustmentMetadata", spec.OutcomeAdjustmentMetadata);
        RequireEqual(manifest, "calendarIdentifier", spec.CalendarIdentifier);
        RequireEqual(manifest, "calendarVersion", spec.CalendarVersion);
        RequireEqual(manifest, "sessionPolicyVersion", spec.SessionPolicyVersion);
        if (ConfigurationValue(Property(manifest, "calendarConfiguration")) != spec.CalendarConfiguration
            || CompactJson(Property(manifest, "walkForward")) != CompactJson(Property(specification, "walkForward"))
            || CompactJson(Property(manifest, "evaluationPolicy")) != CompactJson(Property(specification, "evaluationPolicy"))
            || Timestamp(manifest, "evaluationAsOfUtc") != spec.EvaluationAsOf
            || CompactJson(Property(manifest, "models")) != CompactJson(Property(specification, "models")))
        {
            throw Invalid("Manifest research metadata differs from the canonical specification.");
        }

        if (String(manifest, "instrumentId") != execution.InstrumentId
            || Date(manifest.GetProperty("walkForward"), "originStartSession") != execution.OriginStartSession
            || Date(manifest.GetProperty("walkForward"), "originEndSession") != execution.OriginEndSession
            || Timestamp(manifest, "evaluationAsOfUtc") != execution.EvaluationAsOfUtc)
        {
            throw Invalid("Manifest research identity differs from the execution record.");
        }

        string[] expectedModelIdentities = spec.Models.Select(model =>
            $"{model.ModelId}/{model.ModelVersion}|{model.ImplementationMetadata ?? "null"}|{model.Configuration}|{model.Seed?.ToString(CultureInfo.InvariantCulture) ?? "null"}").ToArray();
        if (!execution.ModelIdentities.SequenceEqual(expectedModelIdentities, StringComparer.Ordinal))
        {
            throw Invalid("Execution model identities differ from the canonical specification.");
        }

        JsonElement runtime = Property(manifest, "runtime");
        RequireProperties(runtime, ["aetherionVersion", "framework", "os", "architecture"], "runtime metadata");
        _ = String(runtime, "aetherionVersion");
        _ = String(runtime, "framework");
        _ = String(runtime, "os");
        _ = String(runtime, "architecture");
    }

    private static List<ForecastView> ValidateForecasts(
        A1ResearchExecutionRecord execution,
        JsonElement root,
        SpecificationView spec)
    {
        if (String(root, "executionId") != execution.ExecutionId
            || String(root, "experimentFingerprint") != execution.ExperimentFingerprint.Value
            || String(root, "snapshotContentFingerprint") != spec.MarketFingerprint
            || String(root, "instrumentId") != spec.InstrumentId)
        {
            throw Invalid("Forecast ledger identity differs from the canonical specification.");
        }

        JsonElement rows = Array(root, "rows");
        if (rows.GetArrayLength() == 0)
        {
            throw Invalid("Forecast ledger is empty.");
        }

        UsEquityTradingCalendar calendar = ReadCalendar(spec);
        List<DateOnly> expectedOrigins = [];
        DateOnly origin = spec.OriginStart;
        while (origin <= spec.OriginEnd)
        {
            if (!calendar.IsTradingSession(origin))
            {
                throw Invalid("Walk-forward origin is not a trading session under the declared calendar.");
            }

            expectedOrigins.Add(origin);
            for (int step = 0; step < spec.OriginStride; step++)
            {
                origin = calendar.NextTradingSession(origin);
            }
        }

        HashSet<string> declaredModels = spec.Models.Select(model => ModelConfigurationKey(model.Identity, model.Configuration))
            .ToHashSet(StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        Dictionary<DateOnly, (string Status, DateTimeOffset? Cutoff, decimal? Price)> origins = [];
        List<ForecastView> result = [];
        foreach (JsonElement row in rows.EnumerateArray())
        {
            RequireProperties(row, ForecastProperties, "forecast row");
            string instrumentId = String(row, "instrumentId");
            string modelIdentity = ReadModelIdentity(Property(row, "modelIdentity"));
            string configuration = Configuration(row, "modelConfiguration");
            string modelKey = ModelConfigurationKey(modelIdentity, configuration);
            DateOnly originSession = Date(row, "originSession");
            DateTimeOffset? cutoff = NullableTimestamp(row, "originCutoffUtc");
            decimal? originPrice = NullableDecimal(row, "originAdjustedClose");
            int horizon = Integer(row, "horizonTradingSessions");
            DateOnly target = Date(row, "targetSession");
            string originStatus = EnumName<WalkForwardOriginStatus>(row, "originStatus");
            string modelExecutionStatus = EnumName<WalkForwardModelExecutionStatus>(row, "modelExecutionStatus");
            string forecastStatus = EnumName<ForecastStatus>(row, "forecastStatus");
            decimal? prediction = NullableDecimal(row, "predictedAdjustedClose");
            ValidateDiagnostics(Property(row, "diagnostics"));

            if (instrumentId != spec.InstrumentId
                || !declaredModels.Contains(modelKey)
                || !expectedOrigins.Contains(originSession)
                || !spec.Horizons.Contains(horizon)
                || target != calendar.AddTradingSessions(originSession, horizon)
                || (originStatus == nameof(WalkForwardOriginStatus.OriginUnavailable)
                    ? cutoff.HasValue || originPrice.HasValue
                    : !cutoff.HasValue || !originPrice.HasValue || originPrice <= 0)
                || (forecastStatus == nameof(ForecastStatus.Success)
                    ? !prediction.HasValue || prediction <= 0
                    : prediction.HasValue)
                || (originStatus != nameof(WalkForwardOriginStatus.Completed)
                    && forecastStatus == nameof(ForecastStatus.Success))
                || (modelExecutionStatus == nameof(WalkForwardModelExecutionStatus.ModelFailure)
                    && forecastStatus != nameof(ForecastStatus.ModelFailure)))
            {
                throw Invalid("Forecast row violates the declared instrument, model, schedule, or nullable-value invariants.");
            }

            string rowKey = ForecastKey(instrumentId, modelIdentity, configuration, originSession, cutoff, target, horizon);
            if (!seen.Add(rowKey))
            {
                throw Invalid("Forecast ledger contains a duplicate forecast identity.");
            }

            if (origins.TryGetValue(originSession, out var previous))
            {
                if (previous.Status != originStatus || previous.Cutoff != cutoff || previous.Price != originPrice)
                {
                    throw Invalid("Forecast rows disagree on the retained origin cutoff or adjusted close.");
                }
            }
            else
            {
                origins.Add(originSession, (originStatus, cutoff, originPrice));
            }

            result.Add(new ForecastView(
                rowKey,
                instrumentId,
                modelIdentity,
                configuration,
                originSession,
                cutoff,
                originPrice,
                horizon,
                target,
                forecastStatus,
                prediction));
        }

        int expectedCount = checked(expectedOrigins.Count * spec.Models.Count * spec.Horizons.Length);
        if (rows.GetArrayLength() != expectedCount || origins.Count != expectedOrigins.Count)
        {
            throw Invalid("Forecast ledger does not cover every declared origin, model, and horizon exactly once.");
        }

        return result;
    }

    private static List<EvaluationView> ValidateEvaluations(
        A1ResearchExecutionRecord execution,
        JsonElement root,
        SpecificationView spec,
        List<ForecastView> forecasts)
    {
        if (String(root, "executionId") != execution.ExecutionId
            || String(root, "experimentFingerprint") != execution.ExperimentFingerprint.Value
            || Timestamp(root, "evaluationAsOfUtc") != spec.EvaluationAsOf
            || String(root, "outcomeSnapshotContentFingerprint") != spec.OutcomeFingerprint
            || Boolean(root, "outcomeSnapshotContentIdenticalToForecastSnapshot") != (spec.MarketFingerprint == spec.OutcomeFingerprint))
        {
            throw Invalid("Evaluation ledger identity, as-of, or outcome fingerprint differs from the specification.");
        }

        ForecastEvaluationSpecification evaluationSpecification = new(
            spec.TargetStart,
            spec.TargetEnd,
            spec.Metrics.Select(metric => Enum.Parse<ForecastMetric>(metric, false)),
            Enum.Parse<MissingOutcomePolicy>(spec.MissingOutcomePolicy, false),
            Enum.Parse<DirectionalAccuracyTiePolicy>(spec.TiePolicy, false),
            Enum.Parse<RelativeMetricDenominatorPolicy>(spec.DenominatorPolicy, false));
        string expectedPolicy = new ForecastEvaluationWindowIdentity(evaluationSpecification).CanonicalConfiguration.CanonicalJson;
        if (Configuration(root, "evaluationPolicy") != expectedPolicy)
        {
            throw Invalid("Evaluation policy differs from the canonical specification.");
        }

        _ = EnumName<ForecastEvaluationStatus>(root, "evaluationStatus");
        JsonElement rows = Array(root, "rows");
        if (rows.GetArrayLength() != forecasts.Count)
        {
            throw Invalid("Evaluation ledger does not contain one row for every forecast identity.");
        }

        Dictionary<string, ForecastView> forecastByKey = forecasts.ToDictionary(forecast => forecast.Key, StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<EvaluationView> result = [];
        foreach (JsonElement row in rows.EnumerateArray())
        {
            RequireProperties(row, EvaluationProperties, "evaluation row");
            string instrumentId = String(row, "instrumentId");
            string identity = ReadModelIdentity(Property(row, "modelIdentity"));
            string configuration = Configuration(row, "modelConfiguration");
            DateOnly originSession = Date(row, "originSession");
            DateTimeOffset? cutoff = NullableTimestamp(row, "originCutoffUtc");
            DateOnly target = Date(row, "targetSession");
            int horizon = Integer(row, "horizonTradingSessions");
            string key = ForecastKey(instrumentId, identity, configuration, originSession, cutoff, target, horizon);
            if (!seen.Add(key) || !forecastByKey.TryGetValue(key, out ForecastView? forecast))
            {
                throw Invalid("Evaluation row is duplicated or references an unknown forecast identity.");
            }

            string forecastStatus = EnumName<ForecastStatus>(row, "forecastStatus");
            decimal? prediction = NullableDecimal(row, "predictedAdjustedClose");
            decimal? originPrice = NullableDecimal(row, "originAdjustedClose");
            string outcomeStatus = EnumName<ForecastOutcomeStatus>(row, "outcomeStatus");
            decimal? actual = NullableDecimal(row, "actualAdjustedClose");
            DateTimeOffset? availableAt = NullableTimestamp(row, "outcomeAvailableAtUtc");
            string disposition = EnumName<ForecastEvaluationDisposition>(row, "evaluationDisposition");
            decimal? absoluteError = NullableDecimal(row, "absoluteError");
            double? squaredError = NullableDouble(row, "squaredError");
            string? predictedDirection = NullableEnumName<ForecastPriceDirection>(row, "predictedDirection");
            string? actualDirection = NullableEnumName<ForecastPriceDirection>(row, "actualDirection");
            bool? directionallyCorrect = NullableBoolean(row, "directionallyCorrect");
            ValidateDiagnostics(Property(row, "diagnostics"));

            bool shouldInclude = target >= spec.TargetStart && target <= spec.TargetEnd;
            bool scoreable = forecastStatus == nameof(ForecastStatus.Success)
                && outcomeStatus == nameof(ForecastOutcomeStatus.Available)
                && shouldInclude;
            if (forecastStatus != forecast.ForecastStatus
                || prediction != forecast.Prediction
                || originPrice != forecast.OriginPrice
                || disposition != (shouldInclude
                    ? nameof(ForecastEvaluationDisposition.IncludedInEvaluationWindow)
                    : nameof(ForecastEvaluationDisposition.ExcludedFromEvaluationWindow))
                || (outcomeStatus == nameof(ForecastOutcomeStatus.Available)
                    ? !actual.HasValue || actual <= 0 || !availableAt.HasValue || availableAt > spec.EvaluationAsOf
                    : actual.HasValue)
                || (outcomeStatus is nameof(ForecastOutcomeStatus.Missing) or nameof(ForecastOutcomeStatus.AvailabilityUnknown)
                    && availableAt.HasValue)
                || (outcomeStatus == nameof(ForecastOutcomeStatus.NotYetAvailable)
                    && (!availableAt.HasValue || availableAt <= spec.EvaluationAsOf))
                || (outcomeStatus == nameof(ForecastOutcomeStatus.InvalidAdjustedClose)
                    && (!availableAt.HasValue || availableAt > spec.EvaluationAsOf))
                || (outcomeStatus == nameof(ForecastOutcomeStatus.IncompatibleAdjustmentPolicy)
                    && availableAt.HasValue)
                || (scoreable
                    ? !absoluteError.HasValue || absoluteError < 0 || !squaredError.HasValue || squaredError < 0
                        || predictedDirection is null || actualDirection is null
                    : absoluteError.HasValue || squaredError.HasValue || predictedDirection is not null
                        || actualDirection is not null || directionallyCorrect.HasValue))
            {
                throw Invalid("Evaluation record violates the evaluation contract or differs from its forecast row.");
            }

            result.Add(new EvaluationView(
                key,
                instrumentId,
                identity,
                configuration,
                originSession,
                cutoff,
                target,
                horizon,
                forecastStatus,
                outcomeStatus,
                actual,
                availableAt,
                absoluteError.HasValue,
                directionallyCorrect.HasValue,
                disposition == nameof(ForecastEvaluationDisposition.ExcludedFromEvaluationWindow)));
        }

        if (seen.Count != forecastByKey.Count)
        {
            throw Invalid("One or more forecast identities are missing from the evaluation ledger.");
        }

        foreach (IGrouping<(string InstrumentId, DateOnly TargetSession), EvaluationView> outcomes in result
            .GroupBy(row => (row.InstrumentId, row.TargetSession)))
        {
            EvaluationView first = outcomes.First();
            if (outcomes.Any(row => row.OutcomeStatus != first.OutcomeStatus
                || row.ActualAdjustedClose != first.ActualAdjustedClose
                || row.OutcomeAvailableAtUtc != first.OutcomeAvailableAtUtc))
            {
                throw Invalid("Evaluation rows disagree on the outcome for one instrument and target session.");
            }
        }

        return result;
    }

    private static void ValidateMetrics(
        JsonElement root,
        SpecificationView spec,
        List<EvaluationView> evaluations,
        string expectedEvaluationStatus)
    {
        if (EnumName<ForecastEvaluationStatus>(root, "evaluationStatus") != expectedEvaluationStatus)
        {
            throw Invalid("Metrics and evaluation ledgers have different evaluation statuses.");
        }
        JsonElement groups = Array(root, "groups");
        Dictionary<string, List<EvaluationView>> expectedGroups = evaluations
            .GroupBy(row => MetricGroupKey(row.InstrumentId, row.ModelIdentity, row.Configuration, row.Horizon), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        HashSet<string> seenGroups = new(StringComparer.Ordinal);
        HashSet<string> declaredModelKeys = spec.Models.Select(model => ModelConfigurationKey(model.Identity, model.Configuration))
            .ToHashSet(StringComparer.Ordinal);

        foreach (JsonElement group in groups.EnumerateArray())
        {
            RequireProperties(group, MetricGroupProperties, "metric group");
            string instrument = String(group, "instrumentId");
            string identity = ReadModelIdentity(Property(group, "modelIdentity"));
            string configuration = Configuration(group, "modelConfiguration");
            int horizon = Integer(group, "horizonTradingSessions");
            string key = MetricGroupKey(instrument, identity, configuration, horizon);
            if (instrument != spec.InstrumentId
                || !spec.Horizons.Contains(horizon)
                || !declaredModelKeys.Contains(ModelConfigurationKey(identity, configuration))
                || !seenGroups.Add(key)
                || !expectedGroups.TryGetValue(key, out List<EvaluationView>? cohort))
            {
                throw Invalid("Metric group uses an undeclared instrument, model, configuration, horizon, or duplicate identity.");
            }

            ValidateMetricRows(Property(group, "metrics"), spec);
            ValidateCoverage(Property(group, "coverage"), cohort, evaluations);
            ValidateMatched(Property(group, "matchedNaiveComparison"), cohort, evaluations);
        }

        if (seenGroups.Count != expectedGroups.Count)
        {
            throw Invalid("Metric groups do not cover every evaluation cohort.");
        }
    }

    private static void ValidateMetricRows(JsonElement metrics, SpecificationView spec)
    {
        if (metrics.ValueKind != JsonValueKind.Array)
        {
            throw Invalid("Metric results must be an array.");
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonElement metric in metrics.EnumerateArray())
        {
            RequireProperties(metric, MetricProperties, "metric result");
            string metricName = EnumName<ForecastMetric>(metric, "metric");
            string status = EnumName<ForecastMetricCalculationStatus>(metric, "status");
            double? value = NullableDouble(metric, "value");
            decimal? exactPriceValue = NullableDecimal(metric, "exactPriceValue");
            int? numerator = NullableInteger(metric, "numerator");
            int denominator = Integer(metric, "denominator");
            bool selected = spec.Metrics.Contains(metricName, StringComparer.Ordinal);
            if (!seen.Add(metricName)
                || denominator < 0
                || (numerator.HasValue && (numerator < 0 || numerator > denominator))
                || (status == nameof(ForecastMetricCalculationStatus.Calculated) ? !value.HasValue : value.HasValue || exactPriceValue.HasValue)
                || (exactPriceValue.HasValue && (metricName != nameof(ForecastMetric.MeanAbsoluteError) || exactPriceValue < 0))
                || (selected == (status == nameof(ForecastMetricCalculationStatus.NotSelected)))
                || (metricName == nameof(ForecastMetric.DirectionalAccuracy) && value.HasValue && (value < 0 || value > 1)))
            {
                throw Invalid("Metric result violates selected-metric, finite-value, or count invariants.");
            }
        }

        if (!seen.SetEquals(Enum.GetNames<ForecastMetric>()))
        {
            throw Invalid("Metric group must retain one result for every supported metric.");
        }
    }

    private static void ValidateCoverage(JsonElement coverage, List<EvaluationView> cohort, List<EvaluationView> allRows)
    {
        RequireProperties(coverage, CoverageProperties, "metric coverage");
        int total = cohort.Count;
        int successful = cohort.Count(row => row.ForecastStatus == nameof(ForecastStatus.Success));
        int available = cohort.Count(row => row.OutcomeStatus == nameof(ForecastOutcomeStatus.Available));
        int missing = cohort.Count(row => row.OutcomeStatus == nameof(ForecastOutcomeStatus.Missing));
        int notYet = cohort.Count(row => row.OutcomeStatus == nameof(ForecastOutcomeStatus.NotYetAvailable));
        int unknown = cohort.Count(row => row.OutcomeStatus == nameof(ForecastOutcomeStatus.AvailabilityUnknown));
        int invalid = cohort.Count(row => row.OutcomeStatus is nameof(ForecastOutcomeStatus.InvalidAdjustedClose)
            or nameof(ForecastOutcomeStatus.IncompatibleAdjustmentPolicy));
        int scoreable = cohort.Count(row => row.Scoreable);
        int excluded = cohort.Count(row => row.Excluded);
        int directional = cohort.Count(row => row.DirectionallyCorrect);
        int horizon = cohort[0].Horizon;
        List<EvaluationView> naive = allRows.Where(row => row.Horizon == horizon
            && row.ModelIdentity.StartsWith("baseline.naive/", StringComparison.Ordinal)).ToList();
        HashSet<string> naiveCohorts = naive.Where(row => row.Scoreable).Select(CohortKey).ToHashSet(StringComparer.Ordinal);
        int matched = cohort.Count(row => row.Scoreable && naiveCohorts.Contains(CohortKey(row)));
        foreach ((string property, int expected) in new (string, int)[]
        {
            ("totalPlannedForecastRows", total), ("successfulForecastRows", successful),
            ("failedForecastRows", total - successful), ("outcomesAvailable", available),
            ("outcomesMissing", missing), ("outcomesNotYetAvailable", notYet),
            ("outcomesAvailabilityUnknown", unknown), ("outcomesInvalid", invalid), ("scoreableRows", scoreable),
            ("rowsExcludedFromEvaluationWindow", excluded), ("directionallyScoreableRows", directional),
            ("matchedNaiveComparisonRows", matched)
        })
        {
            if (Integer(coverage, property) != expected)
            {
                throw Invalid($"Metric coverage '{property}' differs from its evaluation ledger cohort.");
            }
        }

        int[] counts = CoverageProperties
            .Select(property => Integer(coverage, property)).ToArray();
        if (counts.Any(count => count < 0)
            || Integer(coverage, "successfulForecastRows") + Integer(coverage, "failedForecastRows") != Integer(coverage, "totalPlannedForecastRows")
            || Integer(coverage, "scoreableRows") > Integer(coverage, "successfulForecastRows")
            || Integer(coverage, "scoreableRows") > Integer(coverage, "outcomesAvailable")
            || Integer(coverage, "directionallyScoreableRows") > Integer(coverage, "scoreableRows")
            || Integer(coverage, "matchedNaiveComparisonRows") > Integer(coverage, "scoreableRows")
            || Integer(coverage, "rowsExcludedFromEvaluationWindow") > Integer(coverage, "totalPlannedForecastRows"))
        {
            throw Invalid("Metric coverage counts violate aggregate invariants.");
        }
    }

    private static void ValidateMatched(JsonElement matched, List<EvaluationView> cohort, List<EvaluationView> allRows)
    {
        RequireProperties(matched, MatchedProperties, "matched-naive comparison");
        int modelScoreable = cohort.Count(row => row.Scoreable);
        int horizon = cohort[0].Horizon;
        List<EvaluationView> naive = allRows.Where(row => row.Horizon == horizon
            && row.ModelIdentity.StartsWith("baseline.naive/", StringComparison.Ordinal)).ToList();
        int naiveScoreable = naive.Count(row => row.Scoreable);
        HashSet<string> naiveCohorts = naive.Where(row => row.Scoreable).Select(CohortKey).ToHashSet(StringComparer.Ordinal);
        int intersection = cohort.Count(row => row.Scoreable && naiveCohorts.Contains(CohortKey(row)));
        HashSet<string> naiveScoreableCohorts = naive.Where(row => row.Scoreable).Select(CohortKey).ToHashSet(StringComparer.Ordinal);
        HashSet<string> modelScoreableCohorts = cohort.Where(row => row.Scoreable).Select(CohortKey).ToHashSet(StringComparer.Ordinal);
        int modelFailures = cohort.Count(row => row.ForecastStatus != nameof(ForecastStatus.Success)
            && naiveScoreableCohorts.Contains(CohortKey(row)));
        int naiveFailures = naive.Count(row => row.ForecastStatus != nameof(ForecastStatus.Success)
            && modelScoreableCohorts.Contains(CohortKey(row)));
        int[] values = MatchedProperties.Take(7).Select(property => Integer(matched, property)).ToArray();
        if (values[0] != modelScoreable
            || values[1] != naiveScoreable
            || values[2] != intersection
            || values[3] < 0 || values[3] > cohort.Count
            || values[4] < 0 || values[4] > naive.Count
            || values[5] != values[0] - values[2]
            || values[6] != values[1] - values[2]
            || NullableDecimal(matched, "modelMatchedMae") is < 0
            || NullableDecimal(matched, "naiveMatchedMae") is < 0
            || values[3] != modelFailures
            || values[4] != naiveFailures)
        {
            throw Invalid($"Matched-naive coverage violates its evaluation cohort invariants: actual=[{string.Join(",", values)}], expected=[{modelScoreable},{naiveScoreable},{intersection},{modelFailures},{naiveFailures},{modelScoreable - intersection},{naiveScoreable - intersection}].");
        }
    }

    private static UsEquityTradingCalendar ReadCalendar(SpecificationView spec)
    {
        using JsonDocument document = JsonDocument.Parse(spec.CalendarConfiguration);
        JsonElement calendar = document.RootElement;
        if (String(calendar, "implementationIdentifier") != "aetherion.marketdata.us-equity-calendar"
            || String(calendar, "implementationVersion") != "1.0"
            || String(calendar, "calendarIdentifier") != spec.CalendarIdentifier
            || String(calendar, "calendarVersion") != spec.CalendarVersion
            || String(calendar, "sessionPolicyVersion") != spec.SessionPolicyVersion)
        {
            throw Invalid("The declared calendar implementation or metadata is unsupported or inconsistent.");
        }

        JsonElement closures = Array(calendar, "exceptionalClosures");
        DateOnly[] dates = closures.EnumerateArray().Select(item => ParseDate(ReadString(item))).ToArray();
        if (!dates.SequenceEqual(dates.Order()))
        {
            throw Invalid("Calendar exceptional closures are not in canonical order.");
        }

        return new UsEquityTradingCalendar(spec.CalendarIdentifier, dates);
    }

    private static string CohortKey(EvaluationView row) =>
        $"{row.InstrumentId}\u001f{row.OriginSession:yyyy-MM-dd}\u001f{row.Cutoff?.ToString(TimestampFormat, CultureInfo.InvariantCulture) ?? "null"}\u001f{row.TargetSession:yyyy-MM-dd}\u001f{row.Horizon.ToString(CultureInfo.InvariantCulture)}";

    private static string ForecastKey(
        string instrument,
        string modelIdentity,
        string configuration,
        DateOnly origin,
        DateTimeOffset? cutoff,
        DateOnly target,
        int horizon) =>
        $"{instrument}\u001f{modelIdentity}\u001f{configuration}\u001f{origin:yyyy-MM-dd}\u001f{cutoff?.ToString(TimestampFormat, CultureInfo.InvariantCulture) ?? "null"}\u001f{target:yyyy-MM-dd}\u001f{horizon.ToString(CultureInfo.InvariantCulture)}";

    private static string ModelIdentityKey(string id, string version, string? metadata) =>
        $"{id}/{version}|{metadata ?? "null"}";

    private static string ModelConfigurationKey(string identity, string configuration) => $"{identity}\u001f{configuration}";

    private static string MetricGroupKey(string instrument, string identity, string configuration, int horizon) =>
        $"{instrument}\u001f{identity}\u001f{configuration}\u001f{horizon.ToString(CultureInfo.InvariantCulture)}";

    private static string ReadModelIdentity(JsonElement element)
    {
        RequireProperties(element, ModelIdentityProperties, "model identity");
        string id = String(element, "modelIdentifier");
        string version = String(element, "modelVersion");
        string? implementation = NullableConfiguration(element, "implementationMetadata");
        return ModelIdentityKey(id, version, implementation);
    }

    private static string Configuration(JsonElement parent, string name) => ConfigurationValue(Property(parent, name));

    private static string? NullableConfiguration(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : ConfigurationValue(value);
    }

    private static string ConfigurationValue(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("Canonical configuration must be a JSON object.");
        }

        CanonicalJsonConfiguration configuration = new(value.GetRawText());
        if (configuration.CanonicalJson != CompactJson(value))
        {
            throw Invalid("Configuration JSON is not in canonical property and numeric order.");
        }

        return configuration.CanonicalJson;
    }

    private static string CompactJson(JsonElement element)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            element.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void ValidateDiagnostics(JsonElement diagnostics)
    {
        if (diagnostics.ValueKind != JsonValueKind.Array)
        {
            throw Invalid("Diagnostics must be an array.");
        }

        foreach (JsonElement diagnostic in diagnostics.EnumerateArray())
        {
            RequireProperties(diagnostic, ["code", "message"], "diagnostic");
            _ = String(diagnostic, "code");
            _ = String(diagnostic, "message");
        }
    }

    private static void RequireEqual(JsonElement parent, string property, string expected)
    {
        if (String(parent, property) != expected)
        {
            throw Invalid($"Manifest field '{property}' differs from the canonical specification.");
        }
    }

    private static void RequireEqualNullable(JsonElement parent, string property, string? expected)
    {
        if (NullableString(parent, property) != expected)
        {
            throw Invalid($"Manifest field '{property}' differs from the canonical specification.");
        }
    }

    private static void RequireProperties(JsonElement element, string[] expected, string description, string[]? optional = null)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Invalid($"{description} must be a JSON object.");
        }

        HashSet<string> expectedSet = new(expected, StringComparer.Ordinal);
        HashSet<string> allowedSet = new(expected, StringComparer.Ordinal);
        if (optional is not null)
        {
            allowedSet.UnionWith(optional);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name) || !allowedSet.Contains(property.Name))
            {
                throw Invalid($"{description} contains duplicate or unknown property '{property.Name}'.");
            }
        }

        if (!expectedSet.IsSubsetOf(seen))
        {
            throw Invalid($"{description} is missing required properties.");
        }
    }

    private static DateTimeOffset? OptionalTimestamp(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement value)
            ? value.ValueKind == JsonValueKind.Null
                ? null
                : ParseOptionalTimestamp(ReadString(value), name)
            : null;

    private static DateTimeOffset ParseOptionalTimestamp(string text, string name) =>
        DateTimeOffset.TryParseExact(text, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset result)
        && result != default && result.Offset == TimeSpan.Zero
            ? result
            : throw Invalid($"'{name}' is not a canonical UTC timestamp.");

    private static JsonElement Property(JsonElement parent, string name) => parent.ValueKind == JsonValueKind.Object
        && parent.TryGetProperty(name, out JsonElement value)
            ? value
            : throw Invalid($"Required property '{name}' is missing.");

    private static JsonElement Array(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Array ? value : throw Invalid($"'{name}' must be an array.");
    }

    private static string String(JsonElement parent, string name) => ReadString(Property(parent, name));

    private static string ReadString(JsonElement value) => value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw Invalid("A required string field is empty or has the wrong type.");

    private static string? NullableString(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : ReadString(value);
    }

    private static int Integer(JsonElement parent, string name) => ReadInteger(Property(parent, name));

    private static int ReadInteger(JsonElement value) => value.TryGetInt32(out int result)
        ? result
        : throw Invalid("An integer field has the wrong type or is out of range.");

    private static int? NullableInteger(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : ReadInteger(value);
    }

    private static long? NullableInt64(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null
            ? null
            : value.TryGetInt64(out long result) ? result : throw Invalid($"'{name}' must be a nullable 64-bit integer.");
    }

    private static decimal? NullableDecimal(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null
            ? null
            : value.TryGetDecimal(out decimal result) ? result : throw Invalid($"'{name}' must be a finite decimal or null.");
    }

    private static double? NullableDouble(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (!value.TryGetDouble(out double result) || !double.IsFinite(result))
        {
            throw Invalid($"'{name}' must be a finite number or null.");
        }

        return result;
    }

    private static bool Boolean(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Invalid($"'{name}' must be a boolean.")
        };
    }

    private static bool? NullableBoolean(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Invalid($"'{name}' must be a nullable boolean.")
        };
    }

    private static DateOnly Date(JsonElement parent, string name) => ParseDate(String(parent, name));

    private static DateOnly ParseDate(string value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
        && date != default ? date : throw Invalid("A date is not in canonical yyyy-MM-dd format.");

    private static DateTimeOffset Timestamp(JsonElement parent, string name)
    {
        string value = String(parent, name);
        return DateTimeOffset.TryParseExact(value, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset result)
            && result != default && result.Offset == TimeSpan.Zero
                ? result
                : throw Invalid($"'{name}' is not a canonical UTC timestamp.");
    }

    private static DateTimeOffset? NullableTimestamp(JsonElement parent, string name)
    {
        JsonElement value = Property(parent, name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string text = ReadString(value);
        return DateTimeOffset.TryParseExact(text, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset result)
            && result != default && result.Offset == TimeSpan.Zero
                ? result
                : throw Invalid($"'{name}' is not a canonical nullable UTC timestamp.");
    }

    private static string EnumName<TEnum>(JsonElement parent, string name)
        where TEnum : struct, Enum => ReadEnumName<TEnum>(Property(parent, name));

    private static string ReadEnumName<TEnum>(JsonElement value)
        where TEnum : struct, Enum
    {
        string text = ReadString(value);
        return Enum.TryParse(text, false, out TEnum parsed)
            && Enum.IsDefined(parsed)
            && string.Equals(Enum.GetName(parsed), text, StringComparison.Ordinal)
                ? text
                : throw Invalid($"'{text}' is not a supported {typeof(TEnum).Name} name.");
    }

    private static string? NullableEnumName<TEnum>(JsonElement parent, string name)
        where TEnum : struct, Enum
    {
        JsonElement value = Property(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : ReadEnumName<TEnum>(value);
    }

    private static string SnapshotFingerprint(string value)
    {
        _ = new SnapshotContentFingerprint(value);
        return value;
    }

    private static CorruptA1ResearchArtifactException Invalid(string message) => new(message);

    private sealed record ModelView(
        string ModelId,
        string ModelVersion,
        string? ImplementationMetadata,
        string Configuration,
        long? Seed,
        string Identity);

    private sealed record SpecificationView(
        string InstrumentId,
        string MarketFingerprint,
        string OutcomeFingerprint,
        string AdjustmentPolicy,
        string SourceId,
        string? DatasetId,
        string DatasetVersion,
        string? ProviderAdjustmentDescription,
        string CalendarIdentifier,
        string CalendarVersion,
        string CalendarConfiguration,
        string AlgorithmIdentities,
        string SessionPolicyVersion,
        DateOnly OriginStart,
        DateOnly OriginEnd,
        int OriginStride,
        int[] Horizons,
        string CutoffPolicy,
        string TrainingMode,
        int MinimumObservations,
        int? MaximumLookback,
        string MissingSessionBehavior,
        DateOnly TargetStart,
        DateOnly TargetEnd,
        string[] Metrics,
        string MissingOutcomePolicy,
        string TiePolicy,
        string DenominatorPolicy,
        DateTimeOffset EvaluationAsOf,
        string OutcomeSourceId,
        string? OutcomeDatasetId,
        string OutcomeDatasetVersion,
        string? OutcomeAdjustmentMetadata,
        List<ModelView> Models);

    private sealed record ForecastView(
        string Key,
        string InstrumentId,
        string ModelIdentity,
        string Configuration,
        DateOnly OriginSession,
        DateTimeOffset? Cutoff,
        decimal? OriginPrice,
        int Horizon,
        DateOnly TargetSession,
        string ForecastStatus,
        decimal? Prediction);

    private sealed record EvaluationView(
        string Key,
        string InstrumentId,
        string ModelIdentity,
        string Configuration,
        DateOnly OriginSession,
        DateTimeOffset? Cutoff,
        DateOnly TargetSession,
        int Horizon,
        string ForecastStatus,
        string OutcomeStatus,
        decimal? ActualAdjustedClose,
        DateTimeOffset? OutcomeAvailableAtUtc,
        bool Scoreable,
        bool DirectionallyCorrect,
        bool Excluded);
}