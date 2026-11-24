using System.Globalization;
using System.Text.Json;

namespace Aetherion.Application.Research;

public static class ValidationReportSerializer
{
    public static byte[] Serialize(ValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return SerializeCore(report, includeOperationalIdentity: true);
    }

    public static byte[] SerializeCanonicalResearchContent(ValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return SerializeCore(report, includeOperationalIdentity: false);
    }

    public static JsonDocument Parse(ReadOnlyMemory<byte> json)
    {
        JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schemaId", out JsonElement schemaId)
            || schemaId.ValueKind != JsonValueKind.String
            || !string.Equals(schemaId.GetString(), ValidationReport.CurrentSchemaId, StringComparison.Ordinal))
        {
            document.Dispose();
            throw new InvalidDataException("The document is not a supported Aetherion controlled-validation report.");
        }

        if (!root.TryGetProperty("schemaVersion", out JsonElement version)
            || !version.TryGetInt32(out int parsedVersion)
            || parsedVersion != ValidationReport.CurrentSchemaVersion)
        {
            document.Dispose();
            throw new NotSupportedException("The controlled-validation report schema version is not supported.");
        }

        return document;
    }

    private static byte[] SerializeCore(ValidationReport report, bool includeOperationalIdentity)
    {
        ValidateReport(report);
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("schemaId", ValidationReport.CurrentSchemaId);
            writer.WriteNumber("schemaVersion", ValidationReport.CurrentSchemaVersion);
            writer.WriteString("validationSpecificationVersion", report.ValidationSpecificationVersion);
            if (includeOperationalIdentity)
            {
                writer.WriteString("generatedAtUtc", Timestamp(report.GeneratedAtUtc));
            }

            writer.WriteBoolean("succeeded", report.Succeeded);
            writer.WriteStartArray("scenarios");
            foreach (ValidationScenarioResult scenario in report.Scenarios.OrderBy(item => item.ScenarioIdentifier, StringComparer.Ordinal))
            {
                WriteScenario(writer, scenario, includeOperationalIdentity);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteScenario(Utf8JsonWriter writer, ValidationScenarioResult scenario, bool includeOperationalIdentity)
    {
        writer.WriteStartObject();
        writer.WriteString("scenarioIdentifier", scenario.ScenarioIdentifier);
        writer.WriteString("scenarioVersion", scenario.ScenarioVersion);
        writer.WriteString("purpose", scenario.Purpose);
        writer.WriteStartObject("parameters");
        foreach (KeyValuePair<string, string> parameter in scenario.Parameters)
        {
            writer.WriteString(parameter.Key, parameter.Value);
        }

        writer.WriteEndObject();
        if (scenario.GeneratorSeed.HasValue) writer.WriteNumber("generatorSeed", scenario.GeneratorSeed.Value); else writer.WriteNull("generatorSeed");
        writer.WriteString("experimentFingerprint", scenario.ExperimentFingerprint);
        if (includeOperationalIdentity) writer.WriteString("executionId", scenario.ExecutionId);
        writer.WriteStartArray("modelConfigurations");
        foreach (string modelConfiguration in scenario.ModelConfigurations.Order(StringComparer.Ordinal)) writer.WriteStringValue(modelConfiguration);
        writer.WriteEndArray();
        writer.WriteString("calendarIdentifier", scenario.CalendarIdentifier);
        writer.WriteString("calendarVersion", scenario.CalendarVersion);
        writer.WriteString("forecastSnapshotFingerprint", scenario.ForecastSnapshotFingerprint);
        writer.WriteString("evaluationSnapshotFingerprint", scenario.EvaluationSnapshotFingerprint);
        writer.WriteString("originStartSession", Date(scenario.OriginStartSession));
        writer.WriteString("originEndSession", Date(scenario.OriginEndSession));
        writer.WriteString("targetStartSession", Date(scenario.TargetStartSession));
        writer.WriteString("targetEndSession", Date(scenario.TargetEndSession));
        writer.WriteStartArray("forecastHorizons");
        foreach (int horizon in scenario.ForecastHorizons.Order()) writer.WriteNumberValue(horizon);
        writer.WriteEndArray();
        writer.WriteString("evaluationAsOfUtc", Timestamp(scenario.EvaluationAsOfUtc));
        writer.WriteString("forecastOriginCutoffPolicy", scenario.ForecastOriginCutoffPolicy);
        writer.WriteString("trainingWindowMode", scenario.TrainingWindowMode);
        writer.WriteNumber("minimumTrainingObservations", scenario.MinimumTrainingObservations);
        if (scenario.MaximumLookbackTradingSessions.HasValue) writer.WriteNumber("maximumLookbackTradingSessions", scenario.MaximumLookbackTradingSessions.Value); else writer.WriteNull("maximumLookbackTradingSessions");
        writer.WriteString("missingSessionBehavior", scenario.MissingSessionBehavior);
        writer.WriteString("missingOutcomePolicy", scenario.MissingOutcomePolicy);
        writer.WriteString("directionalAccuracyTiePolicy", scenario.DirectionalAccuracyTiePolicy);
        writer.WriteString("relativeMetricDenominatorPolicy", scenario.RelativeMetricDenominatorPolicy);
        writer.WriteString("outcomeAvailabilityPolicy", scenario.OutcomeAvailabilityPolicy);
        if (scenario.RegimeChangeSession.HasValue) writer.WriteString("regimeChangeSession", Date(scenario.RegimeChangeSession.Value)); else writer.WriteNull("regimeChangeSession");
        if (includeOperationalIdentity)
        {
            writer.WriteStartArray("artifactChecksums");
            foreach (ValidationArtifactChecksum checksum in scenario.ArtifactChecksums.OrderBy(item => item.Name, StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("name", checksum.Name);
                writer.WriteString("sha256", checksum.Sha256);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }
        writer.WriteStartArray("modelResults");
        foreach (ValidationModelHorizonResult result in scenario.ModelResults
            .OrderBy(item => item.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(item => item.ModelVersion, StringComparer.Ordinal)
            .ThenBy(item => item.HorizonTradingSessions))
        {
            WriteModelResult(writer, result);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("validationChecks");
        foreach (ValidationCheckResult check in scenario.Checks.OrderBy(item => item.CheckId, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("checkId", check.CheckId);
            writer.WriteString("status", check.Status.ToString());
            writer.WriteString("detail", check.Detail);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteStringArray(writer, "mathematicalCorrectness", scenario.MathematicalCorrectness);
        WriteStringArray(writer, "methodologicalCorrectness", scenario.MethodologicalCorrectness);
        WriteStringArray(writer, "observedPerformance", scenario.ObservedPerformance);
        writer.WriteEndObject();
    }

    private static void WriteModelResult(Utf8JsonWriter writer, ValidationModelHorizonResult result)
    {
        writer.WriteStartObject();
        writer.WriteString("modelIdentifier", result.ModelIdentifier);
        writer.WriteString("modelVersion", result.ModelVersion);
        writer.WriteNumber("horizonTradingSessions", result.HorizonTradingSessions);
        writer.WriteNumber("forecastRowCount", result.ForecastRowCount);
        writer.WriteNumber("successfulForecasts", result.SuccessfulForecasts);
        writer.WriteNumber("failedForecasts", result.FailedForecasts);
        writer.WriteNumber("availableOutcomes", result.AvailableOutcomes);
        writer.WriteNumber("missingOutcomes", result.MissingOutcomes);
        writer.WriteNumber("notYetAvailableOutcomes", result.NotYetAvailableOutcomes);
        writer.WriteNumber("availabilityUnknownOutcomes", result.AvailabilityUnknownOutcomes);
        writer.WriteNumber("invalidOutcomes", result.InvalidOutcomes);
        writer.WriteNumber("scoreableForecasts", result.ScoreableForecasts);
        writer.WriteNumber("commonCohortCount", result.CommonCohortCount);
        if (result.CommonCohortUnavailableReason is null) writer.WriteNull("commonCohortUnavailableReason"); else writer.WriteString("commonCohortUnavailableReason", result.CommonCohortUnavailableReason);
        WriteMetric(writer, "commonCohortMae", result.CommonCohortMae);
        WriteMetric(writer, "commonCohortRmse", result.CommonCohortRmse);
        WriteMetric(writer, "commonCohortDirectionalAccuracy", result.CommonCohortDirectionalAccuracy);
        writer.WriteStartObject("relativeMaeMatchedNaiveCohort");
        writer.WriteString("status", result.RelativeMaeStatus);
        WriteFiniteOrNull(writer, "value", result.RelativeMaeValue);
        writer.WriteNumber("matchedRows", result.RelativeMaeMatchedRows);
        writer.WriteString("semantics", "Original A1.4 model-versus-naive matched scoreable cohort; not the three-model common cohort.");
        writer.WriteEndObject();
        WriteStringArray(writer, "diagnostics", result.Diagnostics);
        writer.WriteEndObject();
    }

    private static void WriteMetric(Utf8JsonWriter writer, string propertyName, ValidationMetricResult metric)
    {
        writer.WriteStartObject(propertyName);
        writer.WriteString("status", metric.Status);
        WriteFiniteOrNull(writer, "value", metric.Value);
        if (metric.ExactPriceValue.HasValue) writer.WriteNumber("exactPriceValue", metric.ExactPriceValue.Value); else writer.WriteNull("exactPriceValue");
        writer.WriteNumber("denominator", metric.Denominator);
        writer.WriteEndObject();
    }

    private static void WriteStringArray(Utf8JsonWriter writer, string propertyName, IEnumerable<string> values)
    {
        writer.WriteStartArray(propertyName);
        foreach (string value in values.Order(StringComparer.Ordinal)) writer.WriteStringValue(value);
        writer.WriteEndArray();
    }

    private static void WriteFiniteOrNull(Utf8JsonWriter writer, string propertyName, double? value)
    {
        if (value.HasValue && double.IsFinite(value.Value)) writer.WriteNumber(propertyName, value.Value); else writer.WriteNull(propertyName);
    }

    private static void ValidateReport(ValidationReport report)
    {
        if (!string.Equals(report.ValidationSpecificationVersion, ControlledValidationSpecification.CurrentVersion, StringComparison.Ordinal))
        {
            throw new NotSupportedException("The controlled-validation specification version is not supported.");
        }

        if (report.GeneratedAtUtc == default || report.GeneratedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Report generation timestamp must be non-default UTC.", nameof(report));
        }

        if (report.Scenarios.IsDefaultOrEmpty || report.Scenarios.Any(scenario => scenario is null))
        {
            throw new ArgumentException("A validation report must contain at least one scenario.", nameof(report));
        }

        if (report.Scenarios.Select(scenario => scenario.ScenarioIdentifier).Distinct(StringComparer.Ordinal).Count() != report.Scenarios.Length)
        {
            throw new ArgumentException("Scenario identifiers must be unique within a report.", nameof(report));
        }

        foreach (ValidationScenarioResult scenario in report.Scenarios)
        {
            foreach (ValidationModelHorizonResult model in scenario.ModelResults)
            {
                if (model.ForecastRowCount < 0 || model.SuccessfulForecasts < 0 || model.FailedForecasts < 0
                    || model.ScoreableForecasts < 0 || model.CommonCohortCount < 0
                    || model.SuccessfulForecasts + model.FailedForecasts != model.ForecastRowCount
                    || model.ScoreableForecasts > model.SuccessfulForecasts
                    || model.CommonCohortCount > model.ScoreableForecasts)
                {
                    throw new ArgumentException("Validation report forecast counts are inconsistent.", nameof(report));
                }

                if (new[] { model.CommonCohortMae, model.CommonCohortRmse, model.CommonCohortDirectionalAccuracy }
                    .Any(metric => metric.Value.HasValue && !double.IsFinite(metric.Value.Value)))
                {
                    throw new ArgumentException("Validation report metrics must be finite or unavailable.", nameof(report));
                }
            }
        }
    }

    private static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Timestamp(DateTimeOffset value) => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
}