using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Evaluation;

namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchDiagnostic(string Code, string Message);

public sealed record HistoricalResearchForecastLedgerRow(
    DateOnly OriginSession,
    string OriginStatus,
    bool OriginEligible,
    bool ForecastAttempted,
    DateTimeOffset? OriginInformationCutoffUtc,
    decimal? OriginAdjustedClose,
    DateOnly? TrainingWindowStartSession,
    DateOnly? TrainingWindowEndSession,
    int? TrainingObservationCount,
    string ModelIdentifier,
    string ModelVersion,
    string? ModelImplementationMetadata,
    string ModelConfiguration,
    int HorizonTradingSessions,
    DateOnly TargetSession,
    ForecastStatus ForecastStatus,
    decimal? PredictedAdjustedClose,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics);

public sealed record HistoricalResearchEvaluationLedgerRow(
    string InstrumentIdentifier,
    string ModelIdentifier,
    string ModelVersion,
    string? ModelImplementationMetadata,
    string ModelConfiguration,
    DateOnly OriginSession,
    DateTimeOffset? OriginInformationCutoffUtc,
    DateOnly TargetSession,
    int HorizonTradingSessions,
    ForecastStatus ForecastStatus,
    decimal? PredictedAdjustedClose,
    decimal? OriginAdjustedClose,
    ForecastOutcomeStatus OutcomeStatus,
    decimal? ObservedAdjustedClose,
    DateTimeOffset? OutcomeAvailableAtUtc,
    ForecastEvaluationDisposition Disposition,
    ImmutableArray<HistoricalResearchDiagnostic> Diagnostics)
{
    public ForecastEvaluationInput ToInput(HistoricalResearchMode mode)
    {
        ForecastModelIdentity modelIdentity = new(
            ModelIdentifier,
            ModelVersion,
            ModelImplementationMetadata is null ? null : new CanonicalJsonConfiguration(ModelImplementationMetadata));
        ForecastEvaluationIdentity identity = new(
            InstrumentIdentifier,
            modelIdentity,
            new CanonicalJsonConfiguration(ModelConfiguration),
            OriginSession,
            OriginInformationCutoffUtc,
            TargetSession,
            HorizonTradingSessions);
        ForecastEvaluationDiagnostic[] diagnostics = Diagnostics
            .Select(item => new ForecastEvaluationDiagnostic(item.Code, item.Message))
            .ToArray();
        return mode == HistoricalResearchMode.Retrospective
            ? ForecastEvaluationInput.CreateRetrospective(
                identity,
                ForecastStatus,
                PredictedAdjustedClose,
                OriginAdjustedClose,
                OutcomeStatus,
                ObservedAdjustedClose,
                Disposition,
                diagnostics)
            : new ForecastEvaluationInput(
                identity,
                ForecastStatus,
                PredictedAdjustedClose,
                OriginAdjustedClose,
                OutcomeStatus,
                ObservedAdjustedClose,
                OutcomeAvailableAtUtc,
                Disposition,
                diagnostics);
    }

    public static HistoricalResearchEvaluationLedgerRow FromRecord(ForecastEvaluationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        ForecastEvaluationInput input = record.Input;
        return new HistoricalResearchEvaluationLedgerRow(
            input.Identity.InstrumentId,
            input.Identity.ModelIdentity.ModelIdentifier,
            input.Identity.ModelIdentity.ModelVersion,
            input.Identity.ModelIdentity.ImplementationMetadata?.CanonicalJson,
            input.Identity.ModelConfiguration.CanonicalJson,
            input.Identity.OriginSession,
            input.Identity.OriginInformationCutoffUtc,
            input.Identity.TargetSession,
            input.Identity.HorizonTradingDays,
            input.ForecastStatus,
            input.PredictedAdjustedClose,
            input.OriginAdjustedClose,
            input.OutcomeStatus,
            input.ObservedAdjustedClose,
            input.OutcomeAvailableAtUtc,
            input.Disposition,
            input.Diagnostics.Select(item => new HistoricalResearchDiagnostic(item.Code, item.Message)).ToImmutableArray());
    }
}

public sealed record HistoricalResearchMetric(
    ForecastMetric Metric,
    ForecastMetricCalculationStatus Status,
    double? Value,
    decimal? ExactPriceValue,
    int? Numerator,
    int Denominator);

public sealed record HistoricalResearchModelHorizonResult(
    string ModelIdentifier,
    string ModelVersion,
    string ModelConfiguration,
    int HorizonTradingSessions,
    int EligibleOriginCount,
    int ForecastAttemptCount,
    int SuccessfulForecastCount,
    int ScoreableForecastCount,
    int MissingOutcomeCount,
    int ModelFailureCount,
    int OtherForecastFailureCount,
    ImmutableArray<HistoricalResearchMetric> Metrics,
    ImmutableArray<string> UndefinedReasons);

public sealed record HistoricalResearchMatchedModelResult(
    string ModelIdentifier,
    string ModelVersion,
    int ScoreableForecastCount,
    HistoricalResearchMetric MeanAbsoluteError,
    HistoricalResearchMetric RootMeanSquaredError,
    HistoricalResearchMetric DirectionalAccuracy,
    HistoricalResearchMetric RelativeMaeVsNaive);

public sealed record HistoricalResearchMatchedCohortResult(
    int HorizonTradingSessions,
    int CommonScoreableOriginTargetCount,
    ImmutableArray<HistoricalResearchMatchedModelResult> Models,
    string? ComparisonStatus);

public sealed record HistoricalResearchDatasetSummary(
    string HistoricalImportId,
    string HistoricalImportFingerprint,
    string SourceSha256,
    string NormalizationAlgorithmIdentifier,
    string InstrumentIdentifier,
    string Symbol,
    string Exchange,
    string Currency,
    string SourceIdentifier,
    DateTimeOffset SourceRetrievedAtUtc,
    string CalendarIdentifier,
    string CalendarVersion,
    DateOnly FirstSession,
    DateOnly LastSession,
    int ObservationCount,
    string PriceAdjustmentPolicy,
    string? ProviderAdjustmentMethodology,
    string AvailabilityPolicy,
    bool AvailabilityMetadataComplete,
    bool HistoricalEvidenceIndependentlyVerified,
    string ReadinessStatus,
    int QualityWarningCount,
    int QualityErrorCount,
    int MissingTradingSessionCount,
    int RejectedRowCount,
    ImmutableArray<MarketDataDiagnostic> QualityFindings);

public sealed record HistoricalResearchExperimentSummary(
    HistoricalResearchMode ResearchMode,
    bool CutoffEnforcementPerformed,
    bool AvailabilityMetadataSupplied,
    bool IndependentHistoricalEvidenceVerified,
    string CalendarIdentifier,
    string CalendarVersion,
    DateOnly OriginStartSession,
    DateOnly OriginEndSession,
    DateOnly EvaluationStartSession,
    DateOnly EvaluationEndSession,
    ImmutableArray<int> Horizons,
    DateTimeOffset? EvaluationAsOfUtc,
    string EvaluationAsOfPolicy,
    string OriginCutoffPolicy,
    string TrainingWindowMode,
    int MinimumObservationCount,
    int? MaximumLookbackTradingSessions,
    string MissingSessionBehavior,
    ImmutableArray<HistoricalResearchModelSpecification> Models,
    string ComparisonCohortPolicy);

public sealed record HistoricalResearchReport(
    string SchemaId,
    int SchemaVersion,
    string ResearchFingerprint,
    HistoricalResearchDatasetSummary Dataset,
    HistoricalResearchExperimentSummary Experiment,
    ImmutableArray<HistoricalResearchModelHorizonResult> ModelResults,
    ImmutableArray<HistoricalResearchMatchedCohortResult> MatchedCohorts,
    ImmutableArray<string> MethodologicalLimitations,
    ImmutableArray<string> InterpretationGuidance);

internal static class HistoricalResearchReportBuilder
{
    public static HistoricalResearchReport Build(
        HistoricalResearchExperimentSpecification specification,
        HistoricalResearchDataset dataset,
        ImmutableArray<HistoricalResearchForecastLedgerRow> forecastRows,
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluationRows,
        ForecastEvaluationCalculationResult calculation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(calculation);
        cancellationToken.ThrowIfCancellationRequested();

        ImmutableArray<HistoricalResearchModelHorizonResult> modelResults = BuildModelResults(
            forecastRows,
            calculation,
            cancellationToken);
        ImmutableArray<HistoricalResearchMatchedCohortResult> matchedCohorts = BuildMatchedCohorts(
            specification,
            evaluationRows,
            cancellationToken);
        HistoricalDatasetImportResult imported = dataset.Imported.Result;
        HistoricalDatasetImportSpecification source = imported.Specification;
        HistoricalDataQualityReport quality = imported.QualityReport;
        HistoricalResearchReadinessAssessment readiness = imported.ReadinessAssessment;
        HistoricalResearchDatasetSummary datasetSummary = new(
            dataset.Imported.ImportId,
            imported.ResearchFingerprint.Value,
            imported.SourceSha256,
            dataset.Imported.NormalizationAlgorithmId,
            source.Instrument.InstrumentId,
            source.Instrument.Symbol,
            source.Instrument.Exchange,
            source.Instrument.Currency,
            source.SourceIdentifier!,
            source.SourceRetrievedAtUtc!.Value,
            source.CalendarIdentifier,
            source.CalendarVersion,
            imported.Observations[0].SessionDate,
            imported.Observations[^1].SessionDate,
            imported.Observations.Length,
            source.PriceAdjustmentPolicy.ToString(),
            source.ProviderAdjustmentMethodology,
            source.AvailabilityPolicy.ToString(),
            readiness.AvailabilityMetadataComplete,
            readiness.HistoricalEvidenceIndependentlyVerified,
            readiness.Status.ToString(),
            quality.WarningCount,
            quality.ErrorCount,
            quality.MissingTradingSessions,
            quality.RejectedRows,
            quality.Diagnostics);
        HistoricalResearchExperimentSpecificationData data = specification.Data;
        HistoricalResearchExperimentSummary experimentSummary = new(
            data.ResearchMode,
            data.ResearchMode == HistoricalResearchMode.StrictPointInTime,
            data.AvailabilityMetadataComplete,
            data.HistoricalEvidenceIndependentlyVerified,
            data.CalendarIdentifier,
            data.CalendarVersion,
            data.OriginStartSession,
            data.OriginEndSession,
            data.EvaluationStartSession,
            data.EvaluationEndSession,
            data.Horizons,
            data.EvaluationAsOfUtc,
            data.EvaluationAsOfPolicy,
            data.OriginCutoffPolicy,
            data.TrainingWindowMode,
            data.MinimumObservationCount,
            data.MaximumLookbackTradingSessions,
            data.MissingSessionBehavior,
            data.Models,
            data.ComparisonCohortPolicy);
        return new HistoricalResearchReport(
            HistoricalResearchExperimentSpecification.SchemaIdentifier + "-report",
            1,
            specification.ResearchFingerprint,
            datasetSummary,
            experimentSummary,
            modelResults,
            matchedCohorts,
            BuildLimitations(data, quality),
            [
                "A common-cohort comparison is only a same-origin, same-target accuracy comparison; it is not a trading strategy or profitability estimate.",
                "No model is presumed superior. Interpret accuracy together with failure and scoreable-coverage counts.",
                "Undefined metrics are retained as undefined; they are not replaced with zero."
            ]);
    }

    public static void ValidateStoredConsistency(
        HistoricalResearchReport report,
        HistoricalResearchExperimentSpecification specification,
        ImmutableArray<HistoricalResearchForecastLedgerRow> forecastRows,
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluationRows,
        ForecastEvaluationCalculationResult calculation,
        CancellationToken cancellationToken)
    {
        if (report.Dataset is null
            || report.Experiment is null
            || !string.Equals(report.ResearchFingerprint, specification.ResearchFingerprint, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.HistoricalImportId, specification.Data.HistoricalImportId, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.HistoricalImportFingerprint, specification.Data.HistoricalImportFingerprint, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.SourceSha256, specification.Data.SourceSha256, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.NormalizationAlgorithmIdentifier, specification.Data.NormalizationAlgorithmIdentifier, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.InstrumentIdentifier, specification.Data.InstrumentIdentifier, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.Symbol, specification.Data.Symbol, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.Exchange, specification.Data.Exchange, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.Currency, specification.Data.Currency, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.SourceIdentifier, specification.Data.SourceIdentifier, StringComparison.Ordinal)
            || report.Dataset.SourceRetrievedAtUtc != specification.Data.SourceRetrievedAtUtc
            || !string.Equals(report.Dataset.PriceAdjustmentPolicy, specification.Data.PriceAdjustmentPolicy, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.ProviderAdjustmentMethodology, specification.Data.ProviderAdjustmentMethodology, StringComparison.Ordinal)
            || !string.Equals(report.Dataset.AvailabilityPolicy, specification.Data.AvailabilityPolicy, StringComparison.Ordinal)
            || report.Dataset.AvailabilityMetadataComplete != specification.Data.AvailabilityMetadataComplete
            || report.Dataset.HistoricalEvidenceIndependentlyVerified != specification.Data.HistoricalEvidenceIndependentlyVerified
            || !string.Equals(report.Dataset.ReadinessStatus, specification.Data.ReadinessStatus, StringComparison.Ordinal)
            || report.Experiment.ResearchMode != specification.Data.ResearchMode
            || report.Experiment.CutoffEnforcementPerformed != (specification.Data.ResearchMode == HistoricalResearchMode.StrictPointInTime)
            || report.Experiment.AvailabilityMetadataSupplied != specification.Data.AvailabilityMetadataComplete
            || report.Experiment.IndependentHistoricalEvidenceVerified != specification.Data.HistoricalEvidenceIndependentlyVerified
            || !string.Equals(report.Experiment.CalendarIdentifier, specification.Data.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(report.Experiment.CalendarVersion, specification.Data.CalendarVersion, StringComparison.Ordinal)
            || report.Experiment.OriginStartSession != specification.Data.OriginStartSession
            || report.Experiment.OriginEndSession != specification.Data.OriginEndSession
            || report.Experiment.EvaluationStartSession != specification.Data.EvaluationStartSession
            || report.Experiment.EvaluationEndSession != specification.Data.EvaluationEndSession
            || !report.Experiment.Horizons.SequenceEqual(specification.Data.Horizons)
            || report.Experiment.EvaluationAsOfUtc != specification.Data.EvaluationAsOfUtc
            || !string.Equals(report.Experiment.EvaluationAsOfPolicy, specification.Data.EvaluationAsOfPolicy, StringComparison.Ordinal)
            || !string.Equals(report.Experiment.OriginCutoffPolicy, specification.Data.OriginCutoffPolicy, StringComparison.Ordinal)
            || !string.Equals(report.Experiment.TrainingWindowMode, specification.Data.TrainingWindowMode, StringComparison.Ordinal)
            || report.Experiment.MinimumObservationCount != specification.Data.MinimumObservationCount
            || report.Experiment.MaximumLookbackTradingSessions != specification.Data.MaximumLookbackTradingSessions
            || !string.Equals(report.Experiment.MissingSessionBehavior, specification.Data.MissingSessionBehavior, StringComparison.Ordinal)
            || !string.Equals(report.Experiment.ComparisonCohortPolicy, specification.Data.ComparisonCohortPolicy, StringComparison.Ordinal)
            || report.Experiment.Models.Length != specification.Data.Models.Length
            || report.Experiment.Models.Where((model, index) => model != specification.Data.Models[index]).Any()
            || report.Dataset.ObservationCount <= 0
            || report.Dataset.FirstSession == default
            || report.Dataset.LastSession < report.Dataset.FirstSession
            || report.Dataset.QualityWarningCount < 0
            || report.Dataset.QualityErrorCount < 0
            || report.Dataset.MissingTradingSessionCount < 0
            || report.Dataset.RejectedRowCount < 0)
        {
            throw new CorruptHistoricalResearchArtifactException("Stored report dataset or experiment identity does not match the stored specification.");
        }

        ImmutableArray<HistoricalResearchModelHorizonResult> expectedModelResults = BuildModelResults(forecastRows, calculation, cancellationToken);
        ImmutableArray<HistoricalResearchMatchedCohortResult> expectedMatched = BuildMatchedCohorts(specification, evaluationRows, cancellationToken);
        JsonSerializerOptions options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        if (!JsonSerializer.SerializeToUtf8Bytes(expectedModelResults, options).AsSpan()
                .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(report.ModelResults, options))
            || !JsonSerializer.SerializeToUtf8Bytes(expectedMatched, options).AsSpan()
                .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(report.MatchedCohorts, options)))
        {
            throw new CorruptHistoricalResearchArtifactException("Stored report model results or matched cohorts do not match the stored ledgers.");
        }

        Dictionary<(string Model, DateOnly Origin, int Horizon), HistoricalResearchForecastLedgerRow> forecasts = forecastRows
            .ToDictionary(row => (row.ModelIdentifier, row.OriginSession, row.HorizonTradingSessions));
        if (forecasts.Count != evaluationRows.Length)
        {
            throw new CorruptHistoricalResearchArtifactException("Stored forecast and evaluation ledgers do not have a one-to-one row relationship.");
        }

        foreach (HistoricalResearchEvaluationLedgerRow evaluation in evaluationRows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!forecasts.TryGetValue((evaluation.ModelIdentifier, evaluation.OriginSession, evaluation.HorizonTradingSessions), out HistoricalResearchForecastLedgerRow? forecast)
                || forecast.TargetSession != evaluation.TargetSession
                || forecast.ForecastStatus != evaluation.ForecastStatus
                || forecast.PredictedAdjustedClose != evaluation.PredictedAdjustedClose
                || forecast.OriginAdjustedClose != evaluation.OriginAdjustedClose)
            {
                throw new CorruptHistoricalResearchArtifactException("Stored evaluation row is inconsistent with its forecast ledger row.");
            }
        }
    }

    private static ImmutableArray<HistoricalResearchModelHorizonResult> BuildModelResults(
        ImmutableArray<HistoricalResearchForecastLedgerRow> forecastRows,
        ForecastEvaluationCalculationResult calculation,
        CancellationToken cancellationToken)
    {
        ImmutableArray<HistoricalResearchModelHorizonResult>.Builder modelResults = ImmutableArray.CreateBuilder<HistoricalResearchModelHorizonResult>();
        foreach (ForecastEvaluationAggregate aggregate in calculation.Aggregates
            .OrderBy(item => item.ModelIdentity.ModelIdentifier, StringComparer.Ordinal)
            .ThenBy(item => item.HorizonTradingDays))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ImmutableArray<HistoricalResearchForecastLedgerRow> forecastGroup = forecastRows
                .Where(row => row.ModelIdentifier == aggregate.ModelIdentity.ModelIdentifier
                    && row.HorizonTradingSessions == aggregate.HorizonTradingDays)
                .ToImmutableArray();
            ImmutableArray<ForecastEvaluationRecord> evaluationGroup = calculation.Records
                .Where(record => record.Identity.ModelIdentity.ModelIdentifier == aggregate.ModelIdentity.ModelIdentifier
                    && record.Identity.HorizonTradingDays == aggregate.HorizonTradingDays)
                .ToImmutableArray();
            ImmutableArray<HistoricalResearchMetric> metrics = aggregate.Metrics.Select(ToMetric).ToImmutableArray();
            ImmutableArray<string>.Builder undefinedReasons = ImmutableArray.CreateBuilder<string>();
            foreach (HistoricalResearchMetric metric in metrics.Where(item => item.Status != ForecastMetricCalculationStatus.Calculated))
            {
                undefinedReasons.Add($"{metric.Metric}: {DescribeMetricStatus(metric.Status)}");
            }

            modelResults.Add(new HistoricalResearchModelHorizonResult(
                aggregate.ModelIdentity.ModelIdentifier,
                aggregate.ModelIdentity.ModelVersion,
                aggregate.ModelConfiguration.CanonicalJson,
                aggregate.HorizonTradingDays,
                forecastGroup.Count(row => row.OriginEligible),
                forecastGroup.Count(row => row.ForecastAttempted),
                forecastGroup.Count(row => row.ForecastStatus == ForecastStatus.Success),
                evaluationGroup.Count(record => record.IsScoreable),
                evaluationGroup.Count(record => record.OutcomeStatus is ForecastOutcomeStatus.Missing or ForecastOutcomeStatus.AvailabilityUnknown or ForecastOutcomeStatus.NotYetAvailable),
                forecastGroup.Count(row => row.ForecastStatus == ForecastStatus.ModelFailure),
                forecastGroup.Count(row => row.ForecastAttempted && row.ForecastStatus is not ForecastStatus.Success and not ForecastStatus.ModelFailure),
                metrics,
                undefinedReasons.ToImmutable()));
        }

        return modelResults.ToImmutable();
    }

    public static ForecastEvaluationCalculationResult CalculateEvaluation(
        HistoricalResearchExperimentSpecification specification,
        IEnumerable<HistoricalResearchEvaluationLedgerRow> rows,
        CancellationToken cancellationToken)
    {
        ForecastEvaluationInput[] inputs = rows.Select(row => row.ToInput(specification.Data.ResearchMode)).ToArray();
        ForecastEvaluationCalculator calculator = new();
        return specification.Data.ResearchMode == HistoricalResearchMode.StrictPointInTime
            ? calculator.Calculate(
                CreateEvaluationSpecification(specification.Data),
                inputs,
                specification.Data.EvaluationAsOfUtc!.Value,
                cancellationToken)
            : calculator.CalculateRetrospective(
                CreateEvaluationSpecification(specification.Data),
                inputs,
                cancellationToken);
    }

    public static ForecastEvaluationSpecification CreateEvaluationSpecification(HistoricalResearchExperimentSpecificationData data) => new(
        data.EvaluationStartSession,
        data.EvaluationEndSession,
        data.Metrics.Select(metric => Enum.Parse<ForecastMetric>(metric, ignoreCase: false)),
        Enum.Parse<MissingOutcomePolicy>(data.MissingOutcomePolicy, ignoreCase: false),
        Enum.Parse<DirectionalAccuracyTiePolicy>(data.DirectionalAccuracyTiePolicy, ignoreCase: false),
        Enum.Parse<RelativeMetricDenominatorPolicy>(data.RelativeMetricDenominatorPolicy, ignoreCase: false));

    private static ImmutableArray<HistoricalResearchMatchedCohortResult> BuildMatchedCohorts(
        HistoricalResearchExperimentSpecification specification,
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluationRows,
        CancellationToken cancellationToken)
    {
        ImmutableArray<HistoricalResearchMatchedCohortResult>.Builder results = ImmutableArray.CreateBuilder<HistoricalResearchMatchedCohortResult>();
        ForecastEvaluationSpecification evaluation = CreateEvaluationSpecification(specification.Data);
        foreach (int horizon in specification.Data.Horizons)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalResearchEvaluationLedgerRow[] horizonRows = evaluationRows
                .Where(row => row.HorizonTradingSessions == horizon)
                .ToArray();
            HashSet<(DateOnly Origin, DateOnly Target)>[] scoreableByModel = horizonRows
                .GroupBy(row => row.ModelIdentifier, StringComparer.Ordinal)
                .Select(group => group
                    .Where(IsScoreable)
                    .Select(row => (row.OriginSession, row.TargetSession))
                    .ToHashSet())
                .ToArray();
            HashSet<(DateOnly Origin, DateOnly Target)> common = scoreableByModel.Length == 3
                ? scoreableByModel[0].Intersect(scoreableByModel[1]).Intersect(scoreableByModel[2]).ToHashSet()
                : [];
            HistoricalResearchEvaluationLedgerRow[] commonRows = horizonRows
                .Where(row => common.Contains((row.OriginSession, row.TargetSession)))
                .ToArray();
            ForecastEvaluationCalculationResult matchedCalculation = CalculateSubset(
                specification,
                evaluation,
                commonRows,
                cancellationToken);
            ImmutableArray<HistoricalResearchMatchedModelResult>.Builder modelResults = ImmutableArray.CreateBuilder<HistoricalResearchMatchedModelResult>();
            foreach (ForecastEvaluationAggregate aggregate in matchedCalculation.Aggregates
                .OrderBy(item => item.ModelIdentity.ModelIdentifier, StringComparer.Ordinal))
            {
                modelResults.Add(new HistoricalResearchMatchedModelResult(
                    aggregate.ModelIdentity.ModelIdentifier,
                    aggregate.ModelIdentity.ModelVersion,
                    aggregate.ScoreableRows,
                    FindMetric(aggregate, ForecastMetric.MeanAbsoluteError),
                    FindMetric(aggregate, ForecastMetric.RootMeanSquaredError),
                    FindMetric(aggregate, ForecastMetric.DirectionalAccuracy),
                    FindMetric(aggregate, ForecastMetric.RelativeMaeVsNaive)));
            }

            results.Add(new HistoricalResearchMatchedCohortResult(
                horizon,
                common.Count,
                modelResults.ToImmutable(),
                common.Count == 0 ? "No common scoreable observations; no model ranking or relative comparison is available." : null));
        }

        return results.ToImmutable();
    }

    private static ForecastEvaluationCalculationResult CalculateSubset(
        HistoricalResearchExperimentSpecification specification,
        ForecastEvaluationSpecification evaluation,
        IEnumerable<HistoricalResearchEvaluationLedgerRow> rows,
        CancellationToken cancellationToken)
    {
        ForecastEvaluationInput[] inputs = rows.Select(row => row.ToInput(specification.Data.ResearchMode)).ToArray();
        ForecastEvaluationCalculator calculator = new();
        return specification.Data.ResearchMode == HistoricalResearchMode.StrictPointInTime
            ? calculator.Calculate(evaluation, inputs, specification.Data.EvaluationAsOfUtc!.Value, cancellationToken)
            : calculator.CalculateRetrospective(evaluation, inputs, cancellationToken);
    }

    private static bool IsScoreable(HistoricalResearchEvaluationLedgerRow row) =>
        row.ForecastStatus == ForecastStatus.Success
        && row.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow
        && (row.OutcomeStatus == ForecastOutcomeStatus.Available && row.OutcomeAvailableAtUtc.HasValue
            || row.OutcomeStatus == ForecastOutcomeStatus.RetrospectiveValue && row.ObservedAdjustedClose.HasValue);

    private static HistoricalResearchMetric FindMetric(ForecastEvaluationAggregate aggregate, ForecastMetric metric) =>
        ToMetric(aggregate.Metrics.Single(item => item.Metric == metric));

    private static HistoricalResearchMetric ToMetric(ForecastMetricResult metric) => new(
        metric.Metric,
        metric.Status,
        metric.Value,
        metric.ExactPriceValue,
        metric.Numerator,
        metric.Denominator);

    private static string DescribeMetricStatus(ForecastMetricCalculationStatus status) => status switch
    {
        ForecastMetricCalculationStatus.UndefinedEmptyCohort => "no scoreable cohort",
        ForecastMetricCalculationStatus.UndefinedZeroNaiveMae => "naive baseline MAE is zero",
        ForecastMetricCalculationStatus.UnavailableNaiveBaseline => "naive baseline is unavailable",
        ForecastMetricCalculationStatus.NotSelected => "metric was not selected",
        ForecastMetricCalculationStatus.NotCalculatedPolicyRejected => "evaluation policy withheld the metric",
        ForecastMetricCalculationStatus.NumericalFailure => "metric could not be calculated within numeric limits",
        _ => status.ToString()
    };

    private static ImmutableArray<string> BuildLimitations(HistoricalResearchExperimentSpecificationData data, HistoricalDataQualityReport quality)
    {
        ImmutableArray<string>.Builder limitations = ImmutableArray.CreateBuilder<string>();
        limitations.Add(data.ResearchMode == HistoricalResearchMode.Retrospective
            ? "Retrospective analysis uses observations by session date only; it does not establish a historically executable information set."
            : "Strict cutoff enforcement uses declared per-observation availability timestamps; those CSV claims are not independently authenticated.");
        limitations.Add("Historical adjusted prices may incorporate corporate actions or revisions that occurred after the observation session.");
        limitations.Add("Independent provider publication-time, historical revision, and adjustment-vintage verification is not established by the offline CSV importer.");
        limitations.Add("Survivorship and security-selection bias are not controlled by this single imported dataset.");
        limitations.Add("The imported exchange calendar is bounded and may not reconstruct every historical exceptional closure or market event.");
        limitations.Add($"Data-source limitations inherit the imported source '{data.SourceIdentifier}' and its declared methodology; no external provider is independently audited.");
        limitations.Add($"The evaluated sample contains {quality.AcceptedRows.ToString(System.Globalization.CultureInfo.InvariantCulture)} imported rows; coverage and statistical power may be limited.");
        limitations.Add("Transaction costs, slippage, liquidity constraints, and execution feasibility are not modeled.");
        limitations.Add("No trading strategy or portfolio is evaluated.");
        limitations.Add("Forecast accuracy does not demonstrate investment profitability or constitute investment advice.");
        if (quality.WarningCount > 0 || quality.MissingTradingSessions > 0)
        {
            limitations.Add("The run explicitly accepted one or more imported data-quality warnings or missing trading sessions; see the dataset quality findings.");
        }

        return limitations.ToImmutable();
    }
}
