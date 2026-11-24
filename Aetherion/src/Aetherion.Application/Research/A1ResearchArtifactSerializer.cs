using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Research.Contracts;
using Aetherion.Research.Configuration;
using Aetherion.Research.Specifications;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

internal static class A1ResearchArtifactSerializer
{
    public static byte[] Specification(A1ResearchExperimentSpecification specification) => Write(writer =>
    {
        Header(writer, "aetherion.a1.specification", specification.SchemaVersion);
        writer.WriteString("experimentFingerprint", specification.Fingerprint.Value);
        writer.WritePropertyName("specification");
        using JsonDocument document = JsonDocument.Parse(specification.CanonicalJson);
        document.RootElement.WriteTo(writer);
        writer.WriteEndObject();
    });

    public static byte[] Forecasts(
        string executionId,
        A1ResearchExperimentFingerprint fingerprint,
        WalkForwardResult result) => Write(writer =>
    {
        Header(writer, "aetherion.a1.forecasts", 1);
        writer.WriteString("executionId", executionId);
        writer.WriteString("experimentFingerprint", fingerprint.Value);
        writer.WriteString("snapshotContentFingerprint", result.SnapshotContentFingerprint.Value);
        writer.WriteString("instrumentId", result.Instrument.InstrumentId);
        writer.WriteStartArray("rows");
        foreach (WalkForwardOriginResult origin in result.Origins)
        {
            foreach (WalkForwardModelResult model in origin.ModelResults)
            {
                CanonicalJsonConfiguration configuration = result.ModelConfigurations.Single(item => item.ModelIdentity.Equals(model.ModelIdentity)).Configuration;
                foreach (ForecastHorizonResult forecast in model.Forecasts)
                {
                    writer.WriteStartObject();
                    WriteModelIdentity(writer, model.ModelIdentity);
                    WriteConfiguration(writer, "modelConfiguration", configuration);
                    writer.WriteString("instrumentId", result.Instrument.InstrumentId);
                    writer.WriteString("originSession", Date(origin.OriginSession));
                    WriteTimestamp(writer, "originCutoffUtc", origin.InformationCutoffUtc);
                    WriteDecimal(writer, "originAdjustedClose", origin.OriginAdjustedClose);
                    writer.WriteNumber("horizonTradingSessions", forecast.Horizon.TradingDays);
                    writer.WriteString("targetSession", Date(forecast.TargetSession));
                    writer.WriteString("originStatus", origin.Status.ToString());
                    writer.WriteString("modelExecutionStatus", model.ExecutionStatus.ToString());
                    writer.WriteString("forecastStatus", forecast.Status.ToString());
                    WriteDecimal(writer, "predictedAdjustedClose", forecast.PredictedAdjustedClose);
                    WriteDiagnostics(writer, "diagnostics", origin.Diagnostics.Concat(model.Diagnostics).Concat(forecast.Diagnostics));
                    writer.WriteEndObject();
                }
            }
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    });

    public static byte[] Evaluation(
        string executionId,
        A1ResearchExperimentFingerprint fingerprint,
        ForecastEvaluationResult result) => Write(writer =>
    {
        Header(writer, "aetherion.a1.evaluation", 1);
        writer.WriteString("executionId", executionId);
        writer.WriteString("experimentFingerprint", fingerprint.Value);
        writer.WriteString("evaluationAsOfUtc", Timestamp(result.EvaluationAsOfUtc));
        writer.WriteString("outcomeSnapshotContentFingerprint", result.SnapshotContentFingerprint.Value);
        writer.WriteBoolean("outcomeSnapshotContentIdenticalToForecastSnapshot", result.IsOutcomeSnapshotContentIdentical);
        writer.WriteString("evaluationStatus", result.Status.ToString());
        writer.WritePropertyName("evaluationPolicy");
        using (JsonDocument policy = JsonDocument.Parse(new ForecastEvaluationWindowIdentity(result.EvaluationSpecification).CanonicalConfiguration.CanonicalJson))
        {
            policy.RootElement.WriteTo(writer);
        }

        writer.WriteStartArray("rows");
        foreach (ForecastEvaluationRecord record in result.Records)
        {
            writer.WriteStartObject();
            writer.WriteString("instrumentId", record.Identity.InstrumentId);
            WriteModelIdentity(writer, record.Identity.ModelIdentity);
            WriteConfiguration(writer, "modelConfiguration", record.Identity.ModelConfiguration);
            writer.WriteString("originSession", Date(record.Identity.OriginSession));
            WriteTimestamp(writer, "originCutoffUtc", record.Identity.OriginInformationCutoffUtc);
            writer.WriteString("targetSession", Date(record.Identity.TargetSession));
            writer.WriteNumber("horizonTradingSessions", record.Identity.HorizonTradingDays);
            writer.WriteString("forecastStatus", record.ForecastStatus.ToString());
            WriteDecimal(writer, "predictedAdjustedClose", record.PredictedAdjustedClose);
            WriteDecimal(writer, "originAdjustedClose", record.OriginAdjustedClose);
            writer.WriteString("outcomeStatus", record.OutcomeStatus.ToString());
            WriteDecimal(writer, "actualAdjustedClose", record.ObservedAdjustedClose);
            WriteTimestamp(writer, "outcomeAvailableAtUtc", record.OutcomeAvailableAtUtc);
            writer.WriteString("evaluationDisposition", record.Disposition.ToString());
            WriteDecimal(writer, "absoluteError", record.AbsoluteError);
            WriteDouble(writer, "squaredError", record.SquaredError);
            WriteNullableString(writer, "predictedDirection", record.PredictedDirection?.ToString());
            WriteNullableString(writer, "actualDirection", record.ObservedDirection?.ToString());
            WriteNullableBoolean(writer, "directionallyCorrect", record.DirectionallyCorrect);
            WriteDiagnostics(writer, "diagnostics", record.Diagnostics);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteDiagnostics(writer, "diagnostics", result.Diagnostics);
        writer.WriteEndObject();
    });

    public static byte[] Metrics(
        string executionId,
        A1ResearchExperimentFingerprint fingerprint,
        ForecastEvaluationResult result) => Write(writer =>
    {
        Header(writer, "aetherion.a1.metrics", 1);
        writer.WriteString("executionId", executionId);
        writer.WriteString("experimentFingerprint", fingerprint.Value);
        writer.WriteString("evaluationStatus", result.Status.ToString());
        writer.WriteStartArray("groups");
        foreach (ForecastEvaluationAggregate aggregate in result.Aggregates)
        {
            writer.WriteStartObject();
            writer.WriteString("instrumentId", aggregate.InstrumentId);
            WriteModelIdentity(writer, aggregate.ModelIdentity);
            WriteConfiguration(writer, "modelConfiguration", aggregate.ModelConfiguration);
            writer.WriteNumber("horizonTradingSessions", aggregate.HorizonTradingDays);
            writer.WriteStartArray("metrics");
            foreach (ForecastMetricResult metric in aggregate.Metrics)
            {
                WriteMetric(writer, metric);
            }

            writer.WriteEndArray();
            writer.WriteStartObject("coverage");
            writer.WriteNumber("totalPlannedForecastRows", aggregate.TotalPlannedForecastRows);
            writer.WriteNumber("successfulForecastRows", aggregate.SuccessfulForecastRows);
            writer.WriteNumber("failedForecastRows", aggregate.FailedForecastRows);
            writer.WriteNumber("outcomesAvailable", aggregate.OutcomesAvailable);
            writer.WriteNumber("outcomesMissing", aggregate.OutcomesMissing);
            writer.WriteNumber("outcomesNotYetAvailable", aggregate.OutcomesNotYetAvailable);
            writer.WriteNumber("outcomesAvailabilityUnknown", aggregate.OutcomesAvailabilityUnknown);
            writer.WriteNumber("outcomesInvalid", aggregate.OutcomesInvalid);
            writer.WriteNumber("scoreableRows", aggregate.ScoreableRows);
            writer.WriteNumber("rowsExcludedFromEvaluationWindow", aggregate.RowsExcludedFromEvaluationWindow);
            writer.WriteNumber("directionallyScoreableRows", aggregate.DirectionallyScoreableRows);
            writer.WriteNumber("matchedNaiveComparisonRows", aggregate.MatchedNaiveComparisonRows);
            writer.WriteEndObject();
            writer.WriteStartObject("matchedNaiveComparison");
            writer.WriteNumber("modelScoreableRows", aggregate.BaselineComparison.ModelScoreableRows);
            writer.WriteNumber("naiveScoreableRows", aggregate.BaselineComparison.NaiveScoreableRows);
            writer.WriteNumber("matchedRows", aggregate.BaselineComparison.MatchedRows);
            writer.WriteNumber("modelForecastFailuresExcluded", aggregate.BaselineComparison.ModelForecastFailuresExcluded);
            writer.WriteNumber("naiveForecastFailuresExcluded", aggregate.BaselineComparison.NaiveForecastFailuresExcluded);
            writer.WriteNumber("modelOtherUnmatchedRows", aggregate.BaselineComparison.ModelOtherUnmatchedRows);
            writer.WriteNumber("naiveOtherUnmatchedRows", aggregate.BaselineComparison.NaiveOtherUnmatchedRows);
            WriteDecimal(writer, "modelMatchedMae", aggregate.BaselineComparison.ModelMatchedMae);
            WriteDecimal(writer, "naiveMatchedMae", aggregate.BaselineComparison.NaiveMatchedMae);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteDiagnostics(writer, "diagnostics", result.Diagnostics);
        writer.WriteEndObject();
    });

    private static void WriteMetric(Utf8JsonWriter writer, ForecastMetricResult metric)
    {
        writer.WriteStartObject();
        writer.WriteString("metric", metric.Metric.ToString());
        writer.WriteString("status", metric.Status.ToString());
        WriteDouble(writer, "value", metric.Value);
        WriteDecimal(writer, "exactPriceValue", metric.ExactPriceValue);
        if (metric.Numerator.HasValue)
        {
            writer.WriteNumber("numerator", metric.Numerator.Value);
        }
        else
        {
            writer.WriteNull("numerator");
        }

        writer.WriteNumber("denominator", metric.Denominator);
        writer.WriteEndObject();
    }

    internal static void Header(Utf8JsonWriter writer, string schemaId, int version)
    {
        writer.WriteStartObject();
        writer.WriteString("artifactSchema", schemaId);
        writer.WriteNumber("schemaVersion", version);
    }

    internal static byte[] Write(Action<Utf8JsonWriter> write)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    internal static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static string Timestamp(DateTimeOffset value) => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    internal static void WriteModelIdentity(Utf8JsonWriter writer, ForecastModelIdentity identity)
    {
        writer.WriteStartObject("modelIdentity");
        writer.WriteString("modelIdentifier", identity.ModelIdentifier);
        writer.WriteString("modelVersion", identity.ModelVersion);
        if (identity.ImplementationMetadata is null)
        {
            writer.WriteNull("implementationMetadata");
        }
        else
        {
            WriteConfiguration(writer, "implementationMetadata", identity.ImplementationMetadata);
        }

        writer.WriteEndObject();
    }

    internal static void WriteConfiguration(Utf8JsonWriter writer, string name, CanonicalJsonConfiguration configuration)
    {
        writer.WritePropertyName(name);
        using JsonDocument document = JsonDocument.Parse(configuration.CanonicalJson);
        document.RootElement.WriteTo(writer);
    }

    internal static void WriteDiagnostics(Utf8JsonWriter writer, string name, IEnumerable<ForecastDiagnostic> diagnostics)
    {
        writer.WriteStartArray(name);
        foreach (ForecastDiagnostic diagnostic in diagnostics)
        {
            writer.WriteStartObject();
            writer.WriteString("code", diagnostic.Code);
            writer.WriteString("message", diagnostic.Message);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    internal static void WriteDiagnostics(Utf8JsonWriter writer, string name, IEnumerable<ForecastEvaluationDiagnostic> diagnostics)
    {
        writer.WriteStartArray(name);
        foreach (ForecastEvaluationDiagnostic diagnostic in diagnostics)
        {
            writer.WriteStartObject();
            writer.WriteString("code", diagnostic.Code);
            writer.WriteString("message", diagnostic.Message);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    internal static void WriteDecimal(Utf8JsonWriter writer, string name, decimal? value)
    {
        writer.WritePropertyName(name);
        if (value.HasValue)
        {
            writer.WriteRawValue(ResearchCanonicalFormat.FormatDecimal(value.Value));
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    private static void WriteDouble(Utf8JsonWriter writer, string name, double? value)
    {
        if (value.HasValue)
        {
            if (!double.IsFinite(value.Value))
            {
                throw new InvalidOperationException("A1 metric values must be finite JSON numbers.");
            }

            writer.WriteNumber(name, value.Value);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null) writer.WriteNull(name); else writer.WriteString(name, value);
    }

    private static void WriteNullableBoolean(Utf8JsonWriter writer, string name, bool? value)
    {
        if (value.HasValue) writer.WriteBoolean(name, value.Value); else writer.WriteNull(name);
    }

    private static void WriteTimestamp(Utf8JsonWriter writer, string name, DateTimeOffset? value)
    {
        if (value.HasValue) writer.WriteString(name, Timestamp(value.Value)); else writer.WriteNull(name);
    }
}
