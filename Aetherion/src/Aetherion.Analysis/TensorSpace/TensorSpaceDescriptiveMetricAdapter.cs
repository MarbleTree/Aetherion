using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;
using TensorSpace.SignalProcessing.Analysis;
using TensorSpace.SignalProcessing.Analysis.Differential;
using TensorSpace.SignalProcessing.Analysis.Residual;
using TensorSpace.SignalProcessing.Analysis.Statistics;

namespace Aetherion.Analysis.TensorSpace;

public static class TensorSpaceDescriptiveMetricAdapter
{
    private const int MaximumObservationCount = ObservationDomainResourcePolicy.MaximumPreparedObservationCount;
    private const string InsufficientSamples = "aetherion.descriptive.insufficient_samples";

    private const string ObservationCountMetric = "aetherion.descriptive.signal.observation-count.v1";
    private const string MinimumMetric = "aetherion.descriptive.signal.minimum.v1";
    private const string MaximumMetric = "aetherion.descriptive.signal.maximum.v1";
    private const string MeanMetric = "aetherion.descriptive.signal.mean.v1";
    private const string PopulationStandardDeviationMetric = "aetherion.descriptive.signal.standard-deviation.population.v1";
    private const string NetChangeMetric = "aetherion.descriptive.signal.net-change.v1";
    private const string FirstDifferenceMetric = "aetherion.descriptive.signal.first-difference.v1";
    private const string SecondDifferenceMetric = "aetherion.descriptive.signal.second-difference.v1";
    private const string MeanAbsoluteFirstDifferenceMetric = "aetherion.descriptive.signal.mean-absolute-first-difference.v1";
    private const string MeanAbsoluteSecondDifferenceMetric = "aetherion.descriptive.signal.mean-absolute-second-difference.v1";
    private const string RmsFirstDifferenceMetric = "aetherion.descriptive.signal.rms-first-difference.v1";
    private const string RmsSecondDifferenceMetric = "aetherion.descriptive.signal.rms-second-difference.v1";
    private const string ResidualMeanMetric = "aetherion.descriptive.residual.mean.v1";
    private const string ResidualMeanAbsoluteMetric = "aetherion.descriptive.residual.mean-absolute.v1";
    private const string ResidualRmsMetric = "aetherion.descriptive.residual.rms.v1";
    private const string ResidualMaximumAbsoluteMetric = "aetherion.descriptive.residual.maximum-absolute.v1";

    internal delegate void DescriptiveMetricCheckpoint(string checkpoint, CancellationToken token);

    private static readonly AlgorithmDescriptor AbsoluteProjectionDescriptor = new(
        "aetherion.analysis.descriptive.absolute-value-projection",
        new Version(1, 0, 0),
        AlgorithmCapability.Transform,
        "Bounded pointwise absolute value over finite binary64 observations",
        optionsSchemaVersion: "1.0",
        outputSchemaVersion: "1.0");

    public static DescriptiveMetricOperationResult AnalyzeSignal(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        AnalyzeSignalCore(transformation, numericContext, cancellationToken, null);

    internal static DescriptiveMetricOperationResult AnalyzeSignalForTesting(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint checkpoint) =>
        AnalyzeSignalCore(transformation, numericContext, cancellationToken, checkpoint);

    private static DescriptiveMetricOperationResult AnalyzeSignalCore(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        ArgumentNullException.ThrowIfNull(numericContext);
        using CancellationTokenSource? linked = CreateLinkedCancellationSource(cancellationToken, numericContext.CancellationToken);
        CancellationToken effectiveToken = GetEffectiveToken(cancellationToken, numericContext.CancellationToken, linked);
        CheckCancellation(effectiveToken, "before-validation", checkpoint);
        ArgumentNullException.ThrowIfNull(transformation);
        EffectiveDescriptiveNumericContext effectiveSettings = EffectiveDescriptiveNumericContext.From(numericContext);
        CheckCancellation(effectiveToken, "before-resource-validation", checkpoint);
        if (!TryValidateResourceLimit(transformation, out string? resourceError))
        {
            return Failure(transformation, effectiveSettings, "aetherion.descriptive.resource_limit", resourceError!, metrics: FailedSignalMetrics(transformation, []));
        }

        CheckCancellation(effectiveToken, "before-identity-validation", checkpoint);
        string? identityError = ValidateTransformation(transformation, effectiveToken, checkpoint);
        if (identityError is not null)
        {
            return Failure(transformation, effectiveSettings, "aetherion.descriptive.effective_identity_mismatch", identityError, metrics: FailedSignalMetrics(transformation, []));
        }

        CheckCancellation(effectiveToken, "before-signal-analysis", checkpoint);
        TransformedObservationSeries signal = transformation.TransformedSignal;
        ImmutableArray<ObservationCoordinateMapping> support = signal.SourceMappings;
        DescriptiveStatisticSelection selection = DescriptiveStatisticSelection.Minimum
            | DescriptiveStatisticSelection.Maximum
            | DescriptiveStatisticSelection.Mean
            | DescriptiveStatisticSelection.PopulationStandardDeviation;
        if (signal.Count >= 2)
        {
            selection |= DescriptiveStatisticSelection.NetChange;
        }

        NumericResult<DescriptiveStatisticsResult> calculation;
        try
        {
            calculation = new DescriptiveStatisticsAnalyzer().Analyze(
                CreateSampledSeries(signal.Values, signal.NumericalUnit, numericContext, effectiveToken, checkpoint),
                new DescriptiveStatisticsOptions(selection),
                CreateEffectiveContext(numericContext, effectiveToken));
        }
        catch (ArithmeticException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_arithmetic_failure",
                exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_operation_failure",
                exception.Message);
        }
        CheckCancellation(effectiveToken, "after-signal-statistics", checkpoint);

        DescriptiveNumericalDiagnostic diagnostic = StatisticsDiagnostic(calculation, selection);
        if (!calculation.IsSuccess)
        {
            return Failure(
                transformation,
                effectiveSettings,
                calculation.ErrorCode,
                calculation.ErrorMessage,
                [diagnostic],
                [
                    FailedMetric(ObservationCountMetric, "observation", signal, [], [diagnostic], signal.Count, null, support),
                    FailedMetric(MinimumMetric, signal.NumericalUnit, signal, [], [diagnostic], signal.Count, null, support),
                    FailedMetric(MaximumMetric, signal.NumericalUnit, signal, [], [diagnostic], signal.Count, null, support),
                    FailedMetric(MeanMetric, signal.NumericalUnit, signal, [], [diagnostic], signal.Count, signal.Count, support),
                    FailedMetric(PopulationStandardDeviationMetric, signal.NumericalUnit, signal, [], [diagnostic], signal.Count, signal.Count, support),
                    signal.Count >= 2
                        ? FailedMetric(NetChangeMetric, signal.NumericalUnit, signal, [], [diagnostic], signal.Count, null, support)
                        : UndefinedMetric(NetChangeMetric, 0, null, signal.NumericalUnit, signal, [], InsufficientSamples, signal.Count, support),
                ]);
        }

        DescriptiveStatisticsResult stats = calculation.Value;
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = [diagnostic];
        ImmutableArray<DescriptiveMetricValue>.Builder metrics = ImmutableArray.CreateBuilder<DescriptiveMetricValue>(6);
        metrics.Add(AvailableMetric(ObservationCountMetric, signal.Count, signal.Count, null, "observation", signal, support, diagnostics));
        metrics.Add(MapMetric(MinimumMetric, stats.Minimum, signal.Count, null, signal.NumericalUnit, signal, support, diagnostics));
        metrics.Add(MapMetric(MaximumMetric, stats.Maximum, signal.Count, null, signal.NumericalUnit, signal, support, diagnostics));
        metrics.Add(MapMetric(MeanMetric, stats.Mean, signal.Count, signal.Count, signal.NumericalUnit, signal, support, diagnostics));
        metrics.Add(MapMetric(
            PopulationStandardDeviationMetric,
            stats.PopulationStandardDeviation,
            signal.Count,
            signal.Count,
            signal.NumericalUnit,
            signal,
            support,
            diagnostics));
        metrics.Add(signal.Count >= 2
            ? MapMetric(NetChangeMetric, stats.NetChange, signal.Count, null, signal.NumericalUnit, signal, support, diagnostics)
            : UndefinedMetric(NetChangeMetric, 0, null, signal.NumericalUnit, signal, [], InsufficientSamples, signal.Count, support));

        CheckCancellation(effectiveToken, "before-signal-result-publication", checkpoint);
        return Success(transformation, effectiveSettings, metrics.ToImmutable(), null, diagnostics);
    }

    public static DescriptiveMetricOperationResult AnalyzeFirstDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        AnalyzeDifferences(transformation, numericContext, order: 1, cancellationToken, null);

    internal static DescriptiveMetricOperationResult AnalyzeFirstDifferencesForTesting(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint checkpoint,
        Func<SampledSeries, NumericContext, NumericResult<DescriptiveStatisticsResult>>? rmsStatisticsOverride = null) =>
        AnalyzeDifferences(transformation, numericContext, order: 1, cancellationToken, checkpoint, rmsStatisticsOverride);

    public static DescriptiveMetricOperationResult AnalyzeSecondDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        AnalyzeDifferences(transformation, numericContext, order: 2, cancellationToken, null);

    internal static DescriptiveMetricOperationResult AnalyzeSecondDifferencesForTesting(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint checkpoint) =>
        AnalyzeDifferences(transformation, numericContext, order: 2, cancellationToken, checkpoint);

    public static DescriptiveMetricOperationResult AnalyzeResiduals(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        AnalyzeResidualsCore(transformation, numericContext, cancellationToken, null);

    public static DescriptiveScalarStatisticsResult AnalyzeScalarPopulation(
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        AnalyzeScalarPopulationCore(values, numericalUnit, numericContext, cancellationToken, null);

    public static DescriptiveScalarRmsResult AnalyzeRmsPopulation(
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(numericContext);
        if (values.Count <= 0 || values.Count > MaximumObservationCount)
        {
            throw new ArgumentOutOfRangeException(nameof(values), $"Numerical input count must be between 1 and {MaximumObservationCount}.");
        }

        using CancellationTokenSource? linked = CreateLinkedCancellationSource(cancellationToken, numericContext.CancellationToken);
        CancellationToken effectiveToken = GetEffectiveToken(cancellationToken, numericContext.CancellationToken, linked);
        EffectiveDescriptiveNumericContext effectiveSettings = EffectiveDescriptiveNumericContext.From(numericContext);
        CheckCancellation(effectiveToken, "before-rms-population-statistics", null);
        DescriptiveStatisticSelection selection = DescriptiveStatisticSelection.RootMeanSquare;
        NumericResult<DescriptiveStatisticsResult> calculation;
        try
        {
            calculation = new DescriptiveStatisticsAnalyzer().Analyze(
                CreateSampledSeries(values, numericalUnit, numericContext, effectiveToken, null),
                new DescriptiveStatisticsOptions(selection),
                CreateEffectiveContext(numericContext, effectiveToken));
        }
        catch (ArithmeticException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_arithmetic_failure",
                exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_operation_failure",
                exception.Message);
        }

        CheckCancellation(effectiveToken, "after-rms-population-statistics", null);
        double? rms = null;
        if (calculation.IsSuccess && calculation.Value.RootMeanSquare.TryGetValue(out double value))
        {
            rms = value;
        }
        else if (calculation.IsSuccess)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_rms_unavailable",
                "TensorSpace did not return the requested root-mean-square statistic.");
        }

        DescriptiveNumericalDiagnostic diagnostic = StatisticsDiagnostic(calculation, selection);
        return new DescriptiveScalarRmsResult(
            calculation.IsSuccess,
            values.Count,
            numericalUnit,
            calculation.IsSuccess ? rms : null,
            effectiveSettings,
            [diagnostic],
            calculation.IsSuccess ? null : calculation.ErrorCode ?? "aetherion.descriptive.statistics_failed",
            calculation.IsSuccess ? null : calculation.ErrorMessage);
    }

    internal static DescriptiveScalarStatisticsResult AnalyzeScalarPopulationForTesting(
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint checkpoint) =>
        AnalyzeScalarPopulationCore(values, numericalUnit, numericContext, cancellationToken, checkpoint);

    private static DescriptiveScalarStatisticsResult AnalyzeScalarPopulationCore(
        IReadOnlyList<double> values,
        string numericalUnit,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentNullException.ThrowIfNull(numericContext);
        if (values.Count <= 0 || values.Count > MaximumObservationCount)
        {
            throw new ArgumentOutOfRangeException(nameof(values), $"Numerical input count must be between 1 and {MaximumObservationCount}.");
        }

        using CancellationTokenSource? linked = CreateLinkedCancellationSource(cancellationToken, numericContext.CancellationToken);
        CancellationToken effectiveToken = GetEffectiveToken(cancellationToken, numericContext.CancellationToken, linked);
        EffectiveDescriptiveNumericContext effectiveSettings = EffectiveDescriptiveNumericContext.From(numericContext);
        CheckCancellation(effectiveToken, "before-scalar-population-statistics", checkpoint);
        NumericResult<DescriptiveStatisticsResult> calculation;
        DescriptiveStatisticSelection selection = DescriptiveStatisticSelection.Minimum
            | DescriptiveStatisticSelection.Maximum
            | DescriptiveStatisticSelection.Mean;
        try
        {
            calculation = new DescriptiveStatisticsAnalyzer().Analyze(
                CreateSampledSeries(values, numericalUnit, numericContext, effectiveToken, checkpoint),
                new DescriptiveStatisticsOptions(selection),
                CreateEffectiveContext(numericContext, effectiveToken));
        }
        catch (ArithmeticException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_arithmetic_failure",
                exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.statistics_operation_failure",
                exception.Message);
        }

        CheckCancellation(effectiveToken, "after-scalar-population-statistics", checkpoint);
        double? mean = null;
        double? minimum = null;
        double? maximum = null;
        if (calculation.IsSuccess)
        {
            if (calculation.Value.Mean.TryGetValue(out double meanValue)
                && calculation.Value.Minimum.TryGetValue(out double minimumValue)
                && calculation.Value.Maximum.TryGetValue(out double maximumValue))
            {
                mean = meanValue;
                minimum = minimumValue;
                maximum = maximumValue;
            }
            else
            {
                calculation = NumericResult<DescriptiveStatisticsResult>.Failure(
                    "aetherion.descriptive.statistics_required_summary_unavailable",
                    "TensorSpace did not return every selected scalar summary.");
            }
        }

        DescriptiveNumericalDiagnostic diagnostic = StatisticsDiagnostic(calculation, selection);
        return new DescriptiveScalarStatisticsResult(
            calculation.IsSuccess,
            values.Count,
            numericalUnit,
            calculation.IsSuccess ? mean : null,
            calculation.IsSuccess ? minimum : null,
            calculation.IsSuccess ? maximum : null,
            effectiveSettings,
            [diagnostic],
            calculation.IsSuccess ? null : calculation.ErrorCode ?? "aetherion.descriptive.statistics_failed",
            calculation.IsSuccess ? null : calculation.ErrorMessage);
    }

    internal static DescriptiveMetricOperationResult AnalyzeResidualsForTesting(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint checkpoint) =>
        AnalyzeResidualsCore(transformation, numericContext, cancellationToken, checkpoint);

    private static DescriptiveMetricOperationResult AnalyzeResidualsCore(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        ArgumentNullException.ThrowIfNull(numericContext);
        using CancellationTokenSource? linked = CreateLinkedCancellationSource(cancellationToken, numericContext.CancellationToken);
        CancellationToken effectiveToken = GetEffectiveToken(cancellationToken, numericContext.CancellationToken, linked);
        CheckCancellation(effectiveToken, "before-validation", checkpoint);
        ArgumentNullException.ThrowIfNull(transformation);
        EffectiveDescriptiveNumericContext effectiveSettings = EffectiveDescriptiveNumericContext.From(numericContext);
        CheckCancellation(effectiveToken, "before-resource-validation", checkpoint);
        if (!TryValidateResourceLimit(transformation, out string? resourceError))
        {
            return Failure(transformation, effectiveSettings, "aetherion.descriptive.resource_limit", resourceError!, metrics: FailedResidualMetrics(transformation, []));
        }

        CheckCancellation(effectiveToken, "before-identity-validation", checkpoint);
        string? identityError = ValidateTransformation(transformation, effectiveToken, checkpoint);
        if (identityError is not null)
        {
            return Failure(transformation, effectiveSettings, "aetherion.descriptive.effective_identity_mismatch", identityError, metrics: FailedResidualMetrics(transformation, []));
        }

        TransformedObservationSeries residual = transformation.ResidualSignal;
        ImmutableArray<ObservationCoordinateMapping> support = residual.SourceMappings;
        CheckCancellation(effectiveToken, "before-residual-analysis", checkpoint);
        NumericContext effectiveContext = CreateEffectiveContext(numericContext, effectiveToken);
        DescriptiveStatisticSelection directSelection = DescriptiveStatisticSelection.Mean
            | DescriptiveStatisticSelection.RootMeanSquare;
        NumericResult<ResidualDescription> residualCalculation = new ResidualDescriber().Describe(
            CreateSampledSeries(residual.Values, residual.NumericalUnit, numericContext, effectiveToken, checkpoint),
            new ResidualDescriptionOptions(new DescriptiveStatisticsOptions(directSelection)),
            effectiveContext);
        CheckCancellation(effectiveToken, "after-residual-description", checkpoint);

        DescriptiveNumericalDiagnostic residualDiagnostic = residualCalculation.IsSuccess
            ? new DescriptiveNumericalDiagnostic(
                residualCalculation.Value.Diagnostics.AlgorithmDescriptor,
                "statistics=" + (int)directSelection + ";includeEnergy=false",
                residualCalculation.Value.Diagnostics.WorkEstimateVersion,
                residualCalculation.Value.Diagnostics.EstimatedWorkUnits,
                residualCalculation.Value.Diagnostics.MemoryEstimateVersion,
                residualCalculation.Value.Diagnostics.EstimatedAdditionalMemoryBytes,
                ToWarnings(residualCalculation.Warnings))
            : FailureDiagnostic(
                new AlgorithmDescriptor(
                    "tensorspace.signal.analysis.residual.description",
                    new Version(1, 0, 0),
                    AlgorithmCapability.Utility,
                    "Finite residual observations on their existing uniform or timestamped axis",
                    "1.0",
                    "1.0"),
                "statistics=" + (int)directSelection + ";includeEnergy=false",
                residualCalculation.ErrorCode,
                residualCalculation.ErrorMessage,
                residualCalculation.Warnings);

        if (!residualCalculation.IsSuccess)
        {
            return Failure(
                transformation,
                effectiveSettings,
                residualCalculation.ErrorCode,
                residualCalculation.ErrorMessage,
                [residualDiagnostic],
                [
                    FailedMetric(ResidualMeanMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualMeanAbsoluteMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualRmsMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualMaximumAbsoluteMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, null, support),
                ]);
        }

        ResidualDescription described = residualCalculation.Value;
        NumericResult<DescriptiveStatisticsResult> absoluteCalculation = AnalyzeAbsoluteProjection(
            residual.Values,
            residual.NumericalUnit,
            numericContext,
            effectiveToken,
            DescriptiveStatisticSelection.Mean | DescriptiveStatisticSelection.Maximum,
            checkpoint);
        CheckCancellation(effectiveToken, "after-residual-absolute-statistics", checkpoint);
        DescriptiveNumericalDiagnostic projectionStepDiagnostic = ProjectionDiagnostic(residual.Count);
        DescriptiveNumericalDiagnostic projectionDiagnostic = StatisticsDiagnostic(
            absoluteCalculation,
            DescriptiveStatisticSelection.Mean | DescriptiveStatisticSelection.Maximum);
        if (!absoluteCalculation.IsSuccess)
        {
            if (IsAbsoluteProjectionFailure(absoluteCalculation))
            {
                DescriptiveNumericalDiagnostic failedProjection = ProjectionFailureDiagnostic(absoluteCalculation);
                return Failure(
                    transformation,
                    effectiveSettings,
                    absoluteCalculation.ErrorCode,
                    absoluteCalculation.ErrorMessage,
                    [residualDiagnostic, failedProjection],
                    [
                        FailedMetric(ResidualMeanMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                        FailedMetric(ResidualMeanAbsoluteMetric, residual.NumericalUnit, residual, [], [failedProjection], residual.Count, residual.Count, support),
                        FailedMetric(ResidualRmsMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                        FailedMetric(ResidualMaximumAbsoluteMetric, residual.NumericalUnit, residual, [], [failedProjection], residual.Count, null, support),
                    ]);
            }

            return Failure(
                transformation,
                effectiveSettings,
                absoluteCalculation.ErrorCode,
                absoluteCalculation.ErrorMessage,
                [residualDiagnostic, projectionStepDiagnostic, projectionDiagnostic],
                [
                    FailedMetric(ResidualMeanMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualMeanAbsoluteMetric, residual.NumericalUnit, residual, [], [residualDiagnostic, projectionStepDiagnostic, projectionDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualRmsMetric, residual.NumericalUnit, residual, [], [residualDiagnostic], residual.Count, residual.Count, support),
                    FailedMetric(ResidualMaximumAbsoluteMetric, residual.NumericalUnit, residual, [], [projectionStepDiagnostic, projectionDiagnostic], residual.Count, null, support),
                ]);
        }

        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = [residualDiagnostic, projectionStepDiagnostic, projectionDiagnostic];
        DescriptiveStatisticsResult absoluteStats = absoluteCalculation.Value;
        ImmutableArray<DescriptiveMetricValue> metrics =
        [
            MapMetric(ResidualMeanMetric, described.Statistics.Mean, residual.Count, residual.Count, residual.NumericalUnit, residual, support, [residualDiagnostic]),
            MapMetric(ResidualMeanAbsoluteMetric, absoluteStats.Mean, residual.Count, residual.Count, residual.NumericalUnit, residual, support, [projectionStepDiagnostic, projectionDiagnostic]),
            MapMetric(ResidualRmsMetric, described.Statistics.RootMeanSquare, residual.Count, residual.Count, residual.NumericalUnit, residual, support, [residualDiagnostic]),
            MapMetric(ResidualMaximumAbsoluteMetric, absoluteStats.Maximum, residual.Count, null, residual.NumericalUnit, residual, support, [projectionStepDiagnostic, projectionDiagnostic]),
        ];
        CheckCancellation(effectiveToken, "before-residual-result-publication", checkpoint);
        return Success(transformation, effectiveSettings, metrics, null, diagnostics);
    }

    private static DescriptiveMetricOperationResult AnalyzeDifferences(
        SignalTransformationResult transformation,
        NumericContext numericContext,
        int order,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint,
        Func<SampledSeries, NumericContext, NumericResult<DescriptiveStatisticsResult>>? rmsStatisticsOverride = null)
    {
        ArgumentNullException.ThrowIfNull(numericContext);
        using CancellationTokenSource? linked = CreateLinkedCancellationSource(cancellationToken, numericContext.CancellationToken);
        CancellationToken effectiveToken = GetEffectiveToken(cancellationToken, numericContext.CancellationToken, linked);
        CheckCancellation(effectiveToken, "before-validation", checkpoint);
        ArgumentNullException.ThrowIfNull(transformation);
        EffectiveDescriptiveNumericContext effectiveSettings = EffectiveDescriptiveNumericContext.From(numericContext);
        CheckCancellation(effectiveToken, "before-resource-validation", checkpoint);
        if (!TryValidateResourceLimit(transformation, out string? resourceError))
        {
            TransformedObservationSeries limitedSignal = transformation.TransformedSignal;
            return Failure(
                transformation,
                effectiveSettings,
                "aetherion.descriptive.resource_limit",
                resourceError!,
                metrics: FailedDifferenceMetrics(limitedSignal, order, [], [], 0, includeExpectedSupport: false),
                series: FailedDifferenceSeries(limitedSignal, order, [], [], [], 0, includeExpectedSupport: false));
        }

        CheckCancellation(effectiveToken, "before-identity-validation", checkpoint);
        string? identityError = ValidateTransformation(transformation, effectiveToken, checkpoint);
        if (identityError is not null)
        {
            TransformedObservationSeries invalidSignal = transformation.TransformedSignal;
            ImmutableArray<ObservationCoordinateMapping> expectedSupport = MapExpectedDifferenceSupport(invalidSignal, order, effectiveToken, checkpoint);
            return Failure(
                transformation,
                effectiveSettings,
                "aetherion.descriptive.effective_identity_mismatch",
                identityError,
                metrics: FailedDifferenceMetrics(invalidSignal, order, [], [], 0, expectedSupportOverride: expectedSupport),
                series: FailedDifferenceSeries(invalidSignal, order, [], expectedSupport, [], 0));
        }

        TransformedObservationSeries signal = transformation.TransformedSignal;
        string seriesMetricId = order == 1 ? FirstDifferenceMetric : SecondDifferenceMetric;
        string absoluteMetricId = order == 1 ? MeanAbsoluteFirstDifferenceMetric : MeanAbsoluteSecondDifferenceMetric;
        string rmsMetricId = order == 1 ? RmsFirstDifferenceMetric : RmsSecondDifferenceMetric;
        int outputCount = Math.Max(0, signal.Count - order);
        int minimumCount = order + 1;
        ImmutableArray<ObservationCoordinateMapping> mappedSupport = MapExpectedDifferenceSupport(signal, order, effectiveToken, checkpoint);
        if (signal.Count < minimumCount)
        {
            DescriptiveMetricValue seriesMetric = UndefinedMetric(seriesMetricId, 0, null, signal.NumericalUnit, signal, [], InsufficientSamples, 0, mappedSupport);
            DescriptiveMetricValue absoluteMetric = UndefinedMetric(absoluteMetricId, 0, 0, signal.NumericalUnit, signal, [], InsufficientSamples, outputCount, mappedSupport);
            DescriptiveMetricValue rmsMetric = UndefinedMetric(rmsMetricId, 0, 0, signal.NumericalUnit, signal, [], InsufficientSamples, outputCount, mappedSupport);
            DescriptiveSeriesResult undefinedSeries = new(
                seriesMetricId,
                "1",
                DescriptiveMetricStatus.MathematicallyUndefined,
                [],
                signal.Count,
                signal.NumericalUnit,
                signal.SignalDomainIdentifier,
                signal.EffectiveSignalIdentity,
                order,
                [],
                InsufficientSamples,
                outputCount,
                0,
                mappedSupport,
                [],
                effectiveToken);
            CheckCancellation(effectiveToken, "before-undefined-difference-result-publication", checkpoint);
            return Success(transformation, effectiveSettings, [seriesMetric, absoluteMetric, rmsMetric], undefinedSeries, []);
        }

        CheckCancellation(effectiveToken, "before-difference-input-projection", checkpoint);
        SampledSeries sampledInput = CreateSampledSeries(signal.Values, signal.NumericalUnit, numericContext, effectiveToken, checkpoint);
        NumericContext effectiveContext = CreateEffectiveContext(numericContext, effectiveToken);
        NumericResult<DifferentialOutput> differenceCalculation = RunDifference(sampledInput, order, effectiveContext);
        CheckCancellation(effectiveToken, "after-backward-difference", checkpoint);
        DescriptiveNumericalDiagnostic differenceDiagnostic = differenceCalculation.IsSuccess
            ? new DescriptiveNumericalDiagnostic(
                differenceCalculation.Value.Diagnostics.AlgorithmDescriptor,
                "operation=raw-backward-order-" + order,
                differenceCalculation.Value.Diagnostics.WorkEstimateVersion,
                differenceCalculation.Value.Diagnostics.EstimatedWorkUnits,
                differenceCalculation.Value.Diagnostics.MemoryEstimateVersion,
                differenceCalculation.Value.Diagnostics.EstimatedAdditionalMemoryBytes,
                ToWarnings(differenceCalculation.Warnings))
            : FailureDiagnostic(
                DifferenceDescriptor(order),
                "operation=raw-backward-order-" + order,
                differenceCalculation.ErrorCode,
                differenceCalculation.ErrorMessage,
                differenceCalculation.Warnings);
        if (!differenceCalculation.IsSuccess)
        {
            return FailedDifference(
                transformation,
                effectiveSettings,
                signal,
                seriesMetricId,
                absoluteMetricId,
                rmsMetricId,
                differenceCalculation.ErrorCode,
                differenceCalculation.ErrorMessage,
                differenceDiagnostic,
                expectedSupport: mappedSupport);
        }

        DifferentialOutput difference = differenceCalculation.Value;
        if (!ValidateDifferenceResult(difference, signal, order))
        {
            const string errorCode = "aetherion.descriptive.tensorspace_difference_metadata_inconsistent";
            const string errorMessage = "TensorSpace difference metadata does not match the requested raw backward stencil or source coordinate support.";
            DescriptiveNumericalDiagnostic invalidDiagnostic = FailureDiagnostic(
                difference.Diagnostics.AlgorithmDescriptor,
                "operation=raw-backward-order-" + order,
                errorCode,
                errorMessage,
                differenceCalculation.Warnings);
            return FailedDifference(
                transformation,
                effectiveSettings,
                signal,
                seriesMetricId,
                absoluteMetricId,
                rmsMetricId,
                errorCode,
                errorMessage,
                invalidDiagnostic,
                expectedSupport: mappedSupport);
        }

        ImmutableArray<DescriptiveSeriesPoint>.Builder points = ImmutableArray.CreateBuilder<DescriptiveSeriesPoint>(difference.Series.Count);
        int originalOffset = signal.OriginalFittingRelativeCoordinates[0];
        for (int index = 0; index < difference.Series.Count; index++)
        {
            CheckCancellation(effectiveToken, "difference-coordinate-mapping", checkpoint);
            int endpoint = checked(originalOffset + index + order);
            double evaluation = originalOffset + index + (order == 1 ? 0.5d : 1d);
            int availability = endpoint;
            ObservationCoordinateMapping sourceMapping = signal.SourceMappings[index + order];
            if (sourceMapping.NumericalCoordinate != endpoint)
            {
                const string errorCode = "aetherion.descriptive.source_coordinate_mismatch";
                const string errorMessage = "A mapped difference endpoint does not match its original fitting coordinate.";
                DescriptiveNumericalDiagnostic invalidDiagnostic = FailureDiagnostic(
                    difference.Diagnostics.AlgorithmDescriptor,
                    "operation=raw-backward-order-" + order,
                    errorCode,
                    errorMessage,
                    differenceCalculation.Warnings);
                return FailedDifference(
                    transformation,
                    effectiveSettings,
                    signal,
                    seriesMetricId,
                    absoluteMetricId,
                    rmsMetricId,
                    errorCode,
                    errorMessage,
                    invalidDiagnostic,
                    expectedSupport: mappedSupport);
            }

            points.Add(new DescriptiveSeriesPoint(index, endpoint, evaluation, availability, difference.Series[index], sourceMapping));
        }

        ImmutableArray<double>.Builder differenceValueBuilder = ImmutableArray.CreateBuilder<double>(difference.Series.Count);
        for (int index = 0; index < difference.Series.Count; index++)
        {
            CheckCancellation(effectiveToken, "difference-value-materialization", checkpoint);
            differenceValueBuilder.Add(difference.Series[index]);
        }

        ImmutableArray<double> differenceValues = differenceValueBuilder.ToImmutable();
        NumericResult<DescriptiveStatisticsResult> rmsCalculation = rmsStatisticsOverride is null
            ? new DescriptiveStatisticsAnalyzer().Analyze(
                difference.Series,
                new DescriptiveStatisticsOptions(DescriptiveStatisticSelection.RootMeanSquare),
                effectiveContext)
            : rmsStatisticsOverride(difference.Series, effectiveContext);
        CheckCancellation(effectiveToken, "after-rms-statistics", checkpoint);
        DescriptiveNumericalDiagnostic rmsDiagnostic = StatisticsDiagnostic(
            rmsCalculation,
            DescriptiveStatisticSelection.RootMeanSquare);
        if (!rmsCalculation.IsSuccess)
        {
            return FailedDifference(
                transformation,
                effectiveSettings,
                signal,
                seriesMetricId,
                absoluteMetricId,
                rmsMetricId,
                rmsCalculation.ErrorCode,
                rmsCalculation.ErrorMessage,
                rmsDiagnostic,
                [differenceDiagnostic, rmsDiagnostic],
                mappedSupport,
                mappedSupport,
                difference.Series.Count);
        }

        NumericResult<DescriptiveStatisticsResult> absoluteCalculation = AnalyzeAbsoluteProjection(
            differenceValues,
            difference.Series.ValueUnit,
            numericContext,
            effectiveToken,
            DescriptiveStatisticSelection.Mean,
            checkpoint);
        CheckCancellation(effectiveToken, "after-difference-absolute-statistics", checkpoint);
        DescriptiveNumericalDiagnostic projectionStepDiagnostic = ProjectionDiagnostic(differenceValues.Length);
        DescriptiveNumericalDiagnostic projectionDiagnostic = StatisticsDiagnostic(
            absoluteCalculation,
            DescriptiveStatisticSelection.Mean);
        if (!absoluteCalculation.IsSuccess)
        {
            if (IsAbsoluteProjectionFailure(absoluteCalculation))
            {
                DescriptiveNumericalDiagnostic failedProjection = ProjectionFailureDiagnostic(absoluteCalculation);
                return FailedDifference(
                    transformation,
                    effectiveSettings,
                    signal,
                    seriesMetricId,
                    absoluteMetricId,
                    rmsMetricId,
                    absoluteCalculation.ErrorCode,
                    absoluteCalculation.ErrorMessage,
                    failedProjection,
                    [differenceDiagnostic, rmsDiagnostic, failedProjection],
                    mappedSupport,
                    mappedSupport,
                    difference.Series.Count);
            }

            return FailedDifference(
                transformation,
                effectiveSettings,
                signal,
                seriesMetricId,
                absoluteMetricId,
                rmsMetricId,
                absoluteCalculation.ErrorCode,
                absoluteCalculation.ErrorMessage,
                projectionDiagnostic,
                [differenceDiagnostic, rmsDiagnostic, projectionStepDiagnostic, projectionDiagnostic],
                mappedSupport,
                mappedSupport,
                difference.Series.Count);
        }

        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = [differenceDiagnostic, rmsDiagnostic, projectionStepDiagnostic, projectionDiagnostic];
        ImmutableArray<ObservationCoordinateMapping> support = mappedSupport;
        CheckCancellation(effectiveToken, "before-difference-point-materialization", checkpoint);
        ImmutableArray<DescriptiveSeriesPoint> materializedPoints = points.ToImmutable();
        CheckCancellation(effectiveToken, "after-difference-point-materialization", checkpoint);
        DescriptiveSeriesResult seriesResult = new(
            seriesMetricId,
            "1",
            DescriptiveMetricStatus.Available,
            materializedPoints,
            signal.Count,
            difference.Series.ValueUnit,
            signal.SignalDomainIdentifier,
            signal.EffectiveSignalIdentity,
            order,
            [differenceDiagnostic],
            null,
            difference.Series.Count,
            difference.Series.Count,
            mappedSupport,
            mappedSupport,
            effectiveToken);
        DescriptiveMetricValue seriesValue = new(
            seriesMetricId,
            "1",
            DescriptiveMetricStatus.Available,
            null,
            difference.Series.Count,
            null,
            difference.Series.ValueUnit,
            signal.SignalDomainIdentifier,
            signal.EffectiveSignalIdentity,
            support,
            [differenceDiagnostic],
            null,
            seriesResult,
            difference.Series.Count,
            mappedSupport,
            effectiveToken);
        DescriptiveMetricValue absoluteValue = MapMetric(
            absoluteMetricId,
            absoluteCalculation.Value.Mean,
            difference.Series.Count,
            difference.Series.Count,
            difference.Series.ValueUnit,
            signal,
            support,
            [differenceDiagnostic, projectionStepDiagnostic, projectionDiagnostic]);
        DescriptiveMetricValue rmsValue = MapMetric(
            rmsMetricId,
            rmsCalculation.Value.RootMeanSquare,
            difference.Series.Count,
            difference.Series.Count,
            difference.Series.ValueUnit,
            signal,
            support,
            [differenceDiagnostic, rmsDiagnostic]);
        CheckCancellation(effectiveToken, "before-difference-result-publication", checkpoint);
        return Success(transformation, effectiveSettings, [seriesValue, absoluteValue, rmsValue], seriesResult, diagnostics);
    }

    private static NumericResult<DescriptiveStatisticsResult> AnalyzeAbsoluteProjection(
        IReadOnlyList<double> values,
        string valueUnit,
        NumericContext originalContext,
        CancellationToken cancellationToken,
        DescriptiveStatisticSelection selection,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        if (values.Count <= 0 || values.Count > MaximumObservationCount)
        {
            return NumericResult<DescriptiveStatisticsResult>.Failure(
                "aetherion.descriptive.resource_limit",
                $"Absolute-value projection count must be between 1 and {MaximumObservationCount}.");
        }

        CheckCancellation(cancellationToken, "before-absolute-value-projection", checkpoint);
        double[] absoluteValues = new double[values.Count];
        for (int index = 0; index < values.Count; index++)
        {
            CheckCancellation(cancellationToken, "absolute-value-projection", checkpoint);
            double value = values[index];
            if (!double.IsFinite(value))
            {
                return NumericResult<DescriptiveStatisticsResult>.Failure(
                    "analysis.non_finite_input",
                    $"Absolute-value projection requires finite observations; sample {index} is not finite.");
            }

            absoluteValues[index] = Math.Abs(value);
        }

        SampledSeries projected = CreateSampledSeries(absoluteValues, valueUnit, originalContext, cancellationToken, checkpoint);
        return new DescriptiveStatisticsAnalyzer().Analyze(
            projected,
            new DescriptiveStatisticsOptions(selection),
            CreateEffectiveContext(originalContext, cancellationToken));
    }

    private static SampledSeries CreateSampledSeries(
        IReadOnlyList<double> values,
        string valueUnit,
        NumericContext context,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        if (values.Count <= 0 || values.Count > MaximumObservationCount)
        {
            throw new ArgumentOutOfRangeException(nameof(values), $"Numerical input count must be between 1 and {MaximumObservationCount}.");
        }

        CheckCancellation(cancellationToken, "before-numerical-input-construction", checkpoint);
        double[] boundedValues = new double[values.Count];
        for (int index = 0; index < values.Count; index++)
        {
            CheckCancellation(cancellationToken, "numerical-input-copy", checkpoint);
            boundedValues[index] = values[index];
        }
        return new SampledSeries(
            boundedValues,
            TimeAxis.CreateUniform(boundedValues.Length, 1, "observation"),
            valueUnit,
            context.MissingValuePolicy,
            context.InfiniteValuePolicy);
    }

    private static NumericContext CreateEffectiveContext(NumericContext context, CancellationToken cancellationToken) => new(
        context.Seed,
        context.RelativeTolerance,
        context.AbsoluteTolerance,
        context.Budget,
        context.MissingValuePolicy,
        context.InfiniteValuePolicy,
        cancellationToken);

    private static NumericResult<DifferentialOutput> RunDifference(SampledSeries input, int order, NumericContext context)
    {
        BackwardDifferenceAnalyzer analyzer = new();
        if (order == 1)
        {
            NumericResult<FirstDifferenceResult> result = analyzer.FirstDifference(input, context);
            return result.IsSuccess
                ? NumericResult<DifferentialOutput>.Success(new DifferentialOutput(result.Value.Series, result.Value.Diagnostics), result.Warnings)
                : NumericResult<DifferentialOutput>.Failure(result.ErrorCode, result.ErrorMessage, result.Warnings);
        }

        NumericResult<SecondDifferenceResult> secondResult = analyzer.SecondDifference(input, context);
        return secondResult.IsSuccess
            ? NumericResult<DifferentialOutput>.Success(new DifferentialOutput(secondResult.Value.Series, secondResult.Value.Diagnostics), secondResult.Warnings)
            : NumericResult<DifferentialOutput>.Failure(secondResult.ErrorCode, secondResult.ErrorMessage, secondResult.Warnings);
    }

    private static bool ValidateDifferenceResult(DifferentialOutput result, TransformedObservationSeries source, int order)
    {
        DifferentialDiagnostics diagnostics = result.Diagnostics;
        string expectedIdentifier = order == 1
            ? "tensorspace.signal.analysis.differential.backward-first-difference"
            : "tensorspace.signal.analysis.differential.backward-second-difference";
        return diagnostics.Order == order
            && diagnostics.InputSampleCount == source.Count
            && diagnostics.OutputSampleCount == source.Count - order
            && diagnostics.OutputToInputIndexOffset == order
            && diagnostics.AvailabilityCoordinateOffset == order
            && diagnostics.EvaluationCoordinateOffset == (order == 1 ? 0.5 : 1)
            && diagnostics.IsCausal
            && diagnostics.SampleInterval == 1
            && string.Equals(diagnostics.SampleIntervalUnit, "observation", StringComparison.Ordinal)
            && string.Equals(diagnostics.InputValueUnit, source.NumericalUnit, StringComparison.Ordinal)
            && string.Equals(diagnostics.OutputValueUnit, source.NumericalUnit, StringComparison.Ordinal)
            && string.Equals(result.Series.ValueUnit, source.NumericalUnit, StringComparison.Ordinal)
            && result.Series.Count == source.Count - order
            && result.Series.Axis.TryGetUniformSampleInterval(out double interval, out string? unit)
            && interval == 1
            && string.Equals(unit, "observation", StringComparison.Ordinal)
            && string.Equals(diagnostics.AlgorithmDescriptor.Id, expectedIdentifier, StringComparison.Ordinal)
            && diagnostics.AlgorithmDescriptor.Version == new Version(1, 0, 0)
            && diagnostics.AlgorithmDescriptor.OptionsSchemaVersion == "1.0"
            && diagnostics.AlgorithmDescriptor.OutputSchemaVersion == "1.0";
    }

    private static string? ValidateTransformation(
        SignalTransformationResult result,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint,
        string? effectiveOptionsOverride = null)
    {
        SignalTransformationMetadata metadata = result.Metadata;
        string effectiveOptions = effectiveOptionsOverride ?? metadata.EffectiveOptions;
        SignalTransformationConfiguration? configuration = metadata.AlgorithmDescriptor.Id switch
        {
            SignalTransformationConfiguration.IdentityAlgorithmIdentifier => SignalTransformationConfiguration.Identity,
            SignalTransformationConfiguration.TrailingSimpleMovingAverageAlgorithmIdentifier
                when effectiveOptions.StartsWith("{\"windowSize\":", StringComparison.Ordinal)
                    && effectiveOptions.EndsWith('}')
                => ParseSmaConfiguration(effectiveOptions),
            _ => null,
        };
        if (configuration is null
            || !string.Equals(metadata.ConfigurationSchemaIdentifier, SignalTransformationConfiguration.CurrentSchemaIdentifier, StringComparison.Ordinal)
            || !string.Equals(metadata.ConfigurationSchemaVersion, SignalTransformationConfiguration.CurrentSchemaVersion, StringComparison.Ordinal)
            || !string.Equals(metadata.ConfigurationIdentity, configuration.ConfigurationIdentity, StringComparison.Ordinal)
            || !string.Equals(metadata.AlgorithmDescriptor.Id, configuration.AlgorithmIdentifier, StringComparison.Ordinal)
            || !string.Equals(effectiveOptions, configuration.EffectiveOptions, StringComparison.Ordinal)
            || metadata.AlgorithmDescriptor.Version != new Version(1, 0, 0)
            || !string.Equals(metadata.OptionsSchemaVersion, "1.0", StringComparison.Ordinal)
            || !string.Equals(metadata.OutputSchemaVersion, "1.0", StringComparison.Ordinal)
            || !metadata.IsCausal
            || metadata.SampleInterval != 1
            || !string.Equals(metadata.SampleIntervalUnit, "observation", StringComparison.Ordinal)
            || !string.Equals(metadata.NumericalUnit, result.OriginalSeries.Metadata.NumericalUnit, StringComparison.Ordinal)
            || metadata.OutputObservationCount != result.TransformedSignal.Count
            || metadata.OutputObservationCount != result.ResidualSignal.Count)
        {
            return "The transformation configuration metadata is inconsistent with its effective signal and residual identities.";
        }

        EffectiveSignalIdentity expectedSignal = configuration.CreateEffectiveSignalIdentity();
        EffectiveSignalIdentity expectedResidual = configuration.CreateEffectiveResidualIdentity();
        int expectedOffset = configuration.Method == SignalTransformationMethod.Identity ? 0 : configuration.WindowSize!.Value - 1;
        int expectedFirstFittingCoordinate = result.OriginalSeries.Metadata.WindowPolicy == ObservationWindowPolicy.ExpandingHistory
            && configuration.Method == SignalTransformationMethod.TrailingSimpleMovingAverage
                ? expectedOffset
                : 0;
        string expectedAlignment = configuration.Method == SignalTransformationMethod.Identity
            ? "input-sample"
            : "trailing-window-endpoint";
        if (result.TransformedSignal.EffectiveSignalIdentity != expectedSignal
            || result.ResidualSignal.EffectiveSignalIdentity != expectedResidual
            || !string.Equals(result.ResidualSignal.EffectiveSignalIdentity.OriginatingSignalIdentity, result.TransformedSignal.EffectiveSignalIdentity.Value, StringComparison.Ordinal)
            || !CoordinatesAndMappingsMatch(result, cancellationToken, checkpoint)
            || result.Metadata.ExternalWarmupObservationCount != result.OriginalSeries.WarmupValues.Length
            || result.Metadata.ExternalWarmupObservationCount != configuration.RequiredWarmupObservationCount(result.OriginalSeries.Metadata.WindowPolicy)
            || result.Metadata.OutputToInputIndexOffset != expectedOffset
            || result.Metadata.FirstFittingRelativeOutputCoordinate != expectedFirstFittingCoordinate
            || result.TransformedSignal.Count != result.OriginalSeries.FittingValues.Length - expectedFirstFittingCoordinate
            || !string.Equals(result.Metadata.EndpointAlignmentConvention, expectedAlignment, StringComparison.Ordinal)
            || !string.Equals(result.TransformedSignal.NumericalUnit, result.OriginalSeries.Metadata.NumericalUnit, StringComparison.Ordinal)
            || !string.Equals(result.ResidualSignal.NumericalUnit, result.OriginalSeries.Metadata.NumericalUnit, StringComparison.Ordinal))
        {
            return "The transformed signal or endpoint residual identity, unit, or source mapping does not match the effective configuration.";
        }

        for (int index = 0; index < result.TransformedSignal.Count; index++)
        {
            CheckCancellation(cancellationToken, "transformation-validation", checkpoint);
            int coordinate = result.TransformedSignal.OriginalFittingRelativeCoordinates[index];
            if (coordinate >= result.OriginalSeries.FittingMappings.Length
                || !Equals(result.TransformedSignal.SourceMappings[index], result.OriginalSeries.FittingMappings[coordinate])
                || !double.IsFinite(result.TransformedSignal.Values[index])
                || !double.IsFinite(result.ResidualSignal.Values[index]))
            {
                return "A transformed or residual output does not map to a finite original fitting observation.";
            }
        }

        return null;
    }

    private static bool CoordinatesAndMappingsMatch(
        SignalTransformationResult result,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        for (int index = 0; index < result.TransformedSignal.Count; index++)
        {
            CheckCancellation(cancellationToken, "transformation-validation", checkpoint);
            if (result.TransformedSignal.OriginalFittingRelativeCoordinates[index] != result.ResidualSignal.OriginalFittingRelativeCoordinates[index]
                || !Equals(result.TransformedSignal.SourceMappings[index], result.ResidualSignal.SourceMappings[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static ImmutableArray<ObservationCoordinateMapping> MapExpectedDifferenceSupport(
        TransformedObservationSeries signal,
        int order,
        CancellationToken cancellationToken,
        DescriptiveMetricCheckpoint? checkpoint)
    {
        int outputCount = Math.Max(0, signal.Count - order);
        ImmutableArray<ObservationCoordinateMapping>.Builder support = ImmutableArray.CreateBuilder<ObservationCoordinateMapping>(outputCount);
        for (int index = 0; index < outputCount; index++)
        {
            CheckCancellation(cancellationToken, "expected-difference-support-mapping", checkpoint);
            support.Add(signal.SourceMappings[index + order]);
        }

        return support.ToImmutable();
    }

    internal static bool ValidateTransformationOptionsForTesting(SignalTransformationResult result, string recordedOptions) =>
        ValidateTransformation(result, CancellationToken.None, null, recordedOptions) is null;

    private static SignalTransformationConfiguration? ParseSmaConfiguration(string effectiveOptions)
    {
        ReadOnlySpan<char> windowText = effectiveOptions.AsSpan("{\"windowSize\":".Length, effectiveOptions.Length - "{\"windowSize\":".Length - 1);
        return int.TryParse(windowText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int windowSize)
            && windowSize > 0
            ? SignalTransformationConfiguration.TrailingSimpleMovingAverage(windowSize)
            : null;
    }

    private static bool TryValidateResourceLimit(SignalTransformationResult transformation, out string? error)
    {
        long combinedCount = (long)transformation.OriginalSeries.FittingValues.Length + transformation.OriginalSeries.WarmupValues.Length;
        if (combinedCount > MaximumObservationCount || transformation.TransformedSignal.Count > MaximumObservationCount)
        {
            error = $"Combined fitting and warm-up input or transformed output exceeds the Aetherion observation limit of {MaximumObservationCount}.";
            return false;
        }

        error = null;
        return true;
    }

    private static DescriptiveMetricValue MapMetric(
        string identifier,
        AnalysisMetric metric,
        int sampleCount,
        int? denominator,
        string unit,
        TransformedObservationSeries signal,
        ImmutableArray<ObservationCoordinateMapping> support,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        if (metric.TryGetValue(out double value))
        {
            return AvailableMetric(identifier, value, sampleCount, denominator, unit, signal, support, diagnostics);
        }

        return metric.State switch
        {
            AnalysisMetricState.MathematicallyUndefined => UndefinedMetric(
                identifier,
                sampleCount,
                denominator,
                unit,
                signal,
                support,
                metric.ReasonCode ?? "analysis.undefined"),
            AnalysisMetricState.NotRequested => NotRequestedMetric(identifier, sampleCount, denominator, unit, signal, support, diagnostics),
            _ => throw new InvalidOperationException("TensorSpace returned an unsupported analysis-metric state."),
        };
    }

    private static DescriptiveMetricValue AvailableMetric(
        string identifier,
        double value,
        int sampleCount,
        int? denominator,
        string unit,
        TransformedObservationSeries signal,
        ImmutableArray<ObservationCoordinateMapping> support,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics) =>
        new(identifier, "1", DescriptiveMetricStatus.Available, value, sampleCount, denominator, unit, signal.SignalDomainIdentifier, signal.EffectiveSignalIdentity, support, diagnostics, null);

    private static DescriptiveMetricValue UndefinedMetric(
        string identifier,
        int sampleCount,
        int? denominator,
        string unit,
        TransformedObservationSeries signal,
        ImmutableArray<ObservationCoordinateMapping> support,
        string reasonCode,
        int? expectedSampleCount = null,
        ImmutableArray<ObservationCoordinateMapping> expectedSupport = default) =>
        new(identifier, "1", DescriptiveMetricStatus.MathematicallyUndefined, null, sampleCount, denominator, unit, signal.SignalDomainIdentifier, signal.EffectiveSignalIdentity, support, [], reasonCode, expectedSampleCount: expectedSampleCount, expectedCoordinateSupport: expectedSupport);

    private static DescriptiveMetricValue NotRequestedMetric(
        string identifier,
        int expectedSampleCount,
        int? denominator,
        string unit,
        TransformedObservationSeries signal,
        ImmutableArray<ObservationCoordinateMapping> expectedSupport,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics) =>
        new(identifier, "1", DescriptiveMetricStatus.NotRequested, null, 0, denominator, unit, signal.SignalDomainIdentifier, signal.EffectiveSignalIdentity, [], diagnostics, null, expectedSampleCount: expectedSampleCount, expectedCoordinateSupport: expectedSupport);

    private static DescriptiveMetricValue FailedMetric(
        string identifier,
        string unit,
        TransformedObservationSeries signal,
        ImmutableArray<ObservationCoordinateMapping> realizedSupport,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        int expectedSampleCount,
        int? denominator,
        ImmutableArray<ObservationCoordinateMapping> expectedSupport) =>
        new(identifier, "1", DescriptiveMetricStatus.NumericalExecutionFailure, null, 0, denominator, unit, signal.SignalDomainIdentifier, signal.EffectiveSignalIdentity, realizedSupport, diagnostics, null, expectedSampleCount: expectedSampleCount, expectedCoordinateSupport: expectedSupport);

    private static DescriptiveMetricOperationResult FailedDifference(
        SignalTransformationResult transformation,
        EffectiveDescriptiveNumericContext settings,
        TransformedObservationSeries signal,
        string seriesMetricId,
        string absoluteMetricId,
        string rmsMetricId,
        string errorCode,
        string errorMessage,
        DescriptiveNumericalDiagnostic diagnostic,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = default,
        ImmutableArray<ObservationCoordinateMapping> expectedSupport = default,
        ImmutableArray<ObservationCoordinateMapping> realizedSupport = default,
        int realizedOutputCount = 0)
    {
        ImmutableArray<DescriptiveNumericalDiagnostic> allDiagnostics = diagnostics.IsDefault ? [diagnostic] : diagnostics;
        int order = seriesMetricId == FirstDifferenceMetric ? 1 : 2;
        int expectedOutputCount = Math.Max(0, signal.Count - order);
        ImmutableArray<ObservationCoordinateMapping> expected = expectedSupport.IsDefault ? [] : expectedSupport;
        ImmutableArray<ObservationCoordinateMapping> realized = realizedSupport.IsDefault ? [] : realizedSupport;
        DescriptiveSeriesResult failedSeries = FailedDifferenceSeries(signal, order, allDiagnostics, expected, realized, realizedOutputCount);
        return Failure(
            transformation,
            settings,
            errorCode,
            errorMessage,
            allDiagnostics,
            [
                FailedMetric(seriesMetricId, signal.NumericalUnit, signal, [], DifferenceDiagnostics(allDiagnostics), expectedOutputCount, null, expected),
                FailedMetric(absoluteMetricId, signal.NumericalUnit, signal, [], SummaryDiagnostics(absoluteMetricId, allDiagnostics), expectedOutputCount, expectedOutputCount, expected),
                FailedMetric(rmsMetricId, signal.NumericalUnit, signal, [], SummaryDiagnostics(rmsMetricId, allDiagnostics), expectedOutputCount, expectedOutputCount, expected),
            ],
            failedSeries);
    }

    private static ImmutableArray<DescriptiveNumericalDiagnostic> DifferenceDiagnostics(ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics) =>
        diagnostics.IsEmpty ? [] : [diagnostics[0]];

    private static DescriptiveSeriesResult FailedDifferenceSeries(
        TransformedObservationSeries signal,
        int order,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        ImmutableArray<ObservationCoordinateMapping> expectedSupport,
        ImmutableArray<ObservationCoordinateMapping> realizedSupport,
        int realizedOutputCount,
        bool includeExpectedSupport = true) =>
        new(
            order == 1 ? FirstDifferenceMetric : SecondDifferenceMetric,
            "1",
            DescriptiveMetricStatus.NumericalExecutionFailure,
            [],
            signal.Count,
            signal.NumericalUnit,
            signal.SignalDomainIdentifier,
            signal.EffectiveSignalIdentity,
            order,
            diagnostics,
            null,
            Math.Max(0, signal.Count - order),
            realizedOutputCount,
            includeExpectedSupport ? expectedSupport : [],
            realizedSupport);

    private static ImmutableArray<DescriptiveNumericalDiagnostic> SummaryDiagnostics(
        string metricIdentifier,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        if (metricIdentifier == RmsFirstDifferenceMetric || metricIdentifier == RmsSecondDifferenceMetric)
        {
            return diagnostics.Length >= 2 ? [diagnostics[0], diagnostics[1]] : diagnostics;
        }

        return diagnostics.Length >= 4
            ? [diagnostics[0], diagnostics[2], diagnostics[3]]
            : diagnostics.Length >= 3
                ? [diagnostics[0], diagnostics[2]]
                : diagnostics.IsEmpty ? [] : [diagnostics[0]];
    }

    private static ImmutableArray<DescriptiveMetricValue> FailedSignalMetrics(
        SignalTransformationResult transformation,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        TransformedObservationSeries signal = transformation.TransformedSignal;
        ImmutableArray<ObservationCoordinateMapping> expectedSupport = signal.SourceMappings;
        return
        [
            FailedMetric(ObservationCountMetric, "observation", signal, [], diagnostics, signal.Count, null, expectedSupport),
            FailedMetric(MinimumMetric, signal.NumericalUnit, signal, [], diagnostics, signal.Count, null, expectedSupport),
            FailedMetric(MaximumMetric, signal.NumericalUnit, signal, [], diagnostics, signal.Count, null, expectedSupport),
            FailedMetric(MeanMetric, signal.NumericalUnit, signal, [], diagnostics, signal.Count, signal.Count, expectedSupport),
            FailedMetric(PopulationStandardDeviationMetric, signal.NumericalUnit, signal, [], diagnostics, signal.Count, signal.Count, expectedSupport),
            signal.Count < 2
                ? UndefinedMetric(NetChangeMetric, 0, null, signal.NumericalUnit, signal, [], InsufficientSamples, signal.Count, expectedSupport)
                : FailedMetric(NetChangeMetric, signal.NumericalUnit, signal, [], diagnostics, signal.Count, null, expectedSupport),
        ];
    }

    private static ImmutableArray<DescriptiveMetricValue> FailedResidualMetrics(
        SignalTransformationResult transformation,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics)
    {
        TransformedObservationSeries residual = transformation.ResidualSignal;
        ImmutableArray<ObservationCoordinateMapping> expectedSupport = residual.SourceMappings;
        return
        [
            FailedMetric(ResidualMeanMetric, residual.NumericalUnit, residual, [], diagnostics, residual.Count, residual.Count, expectedSupport),
            FailedMetric(ResidualMeanAbsoluteMetric, residual.NumericalUnit, residual, [], diagnostics, residual.Count, residual.Count, expectedSupport),
            FailedMetric(ResidualRmsMetric, residual.NumericalUnit, residual, [], diagnostics, residual.Count, residual.Count, expectedSupport),
            FailedMetric(ResidualMaximumAbsoluteMetric, residual.NumericalUnit, residual, [], diagnostics, residual.Count, null, expectedSupport),
        ];
    }

    private static ImmutableArray<DescriptiveMetricValue> FailedDifferenceMetrics(
        TransformedObservationSeries signal,
        int order,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        ImmutableArray<ObservationCoordinateMapping> realizedSupport,
        int realizedOutputCount,
        bool includeExpectedSupport = true,
        ImmutableArray<ObservationCoordinateMapping> expectedSupportOverride = default)
    {
        int expectedCount = Math.Max(0, signal.Count - order);
        ImmutableArray<ObservationCoordinateMapping> expectedSupport = !expectedSupportOverride.IsDefault
            ? expectedSupportOverride
            : !includeExpectedSupport || expectedCount == 0
                ? []
                : signal.SourceMappings.Skip(order).Take(expectedCount).ToImmutableArray();
        string seriesIdentifier = order == 1 ? FirstDifferenceMetric : SecondDifferenceMetric;
        string absoluteIdentifier = order == 1 ? MeanAbsoluteFirstDifferenceMetric : MeanAbsoluteSecondDifferenceMetric;
        string rmsIdentifier = order == 1 ? RmsFirstDifferenceMetric : RmsSecondDifferenceMetric;
        return
        [
            FailedMetric(seriesIdentifier, signal.NumericalUnit, signal, realizedSupport, DifferenceDiagnostics(diagnostics), expectedCount, null, expectedSupport),
            FailedMetric(absoluteIdentifier, signal.NumericalUnit, signal, [], diagnostics, expectedCount, expectedCount, expectedSupport),
            FailedMetric(rmsIdentifier, signal.NumericalUnit, signal, [], SummaryDiagnostics(rmsIdentifier, diagnostics), expectedCount, expectedCount, expectedSupport),
        ];
    }

    private static DescriptiveMetricOperationResult Success(
        SignalTransformationResult transformation,
        EffectiveDescriptiveNumericContext settings,
        ImmutableArray<DescriptiveMetricValue> metrics,
        DescriptiveSeriesResult? series,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics) =>
        new(true, transformation, metrics, series, diagnostics, settings, null, null);

    private static DescriptiveMetricOperationResult Failure(
        SignalTransformationResult transformation,
        EffectiveDescriptiveNumericContext settings,
        string errorCode,
        string errorMessage,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics = default,
        ImmutableArray<DescriptiveMetricValue> metrics = default,
        DescriptiveSeriesResult? series = null) =>
        new(false, transformation, metrics.IsDefault ? [] : metrics, series, diagnostics.IsDefault ? [] : diagnostics, settings, errorCode, errorMessage);

    private static DescriptiveNumericalDiagnostic StatisticsDiagnostic(
        NumericResult<DescriptiveStatisticsResult> result,
        DescriptiveStatisticSelection selection,
        AlgorithmDescriptor? overrideDescriptor = null,
        string prefix = "") => result.IsSuccess
        ? new DescriptiveNumericalDiagnostic(
            overrideDescriptor ?? result.Value.AlgorithmDescriptor,
            prefix + "statistics=" + (int)selection,
            result.Value.WorkEstimateVersion,
            result.Value.EstimatedWorkUnits,
            result.Value.MemoryEstimateVersion,
            result.Value.EstimatedAdditionalMemoryBytes,
            ToWarnings(result.Warnings))
        : FailureDiagnostic(
            overrideDescriptor ?? StatisticsDescriptor,
            prefix + "statistics=" + (int)selection,
            result.ErrorCode,
            result.ErrorMessage,
            result.Warnings);

    private static AlgorithmDescriptor StatisticsDescriptor => new(
        "tensorspace.signal.analysis.statistics.descriptive",
        new Version(1, 0, 0),
        AlgorithmCapability.Utility,
        "Finite observations on uniform or timestamped axes; spacing is not used",
        "1.0",
        "1.0");

    private static AlgorithmDescriptor DifferenceDescriptor(int order) => new(
        order == 1
            ? "tensorspace.signal.analysis.differential.backward-first-difference"
            : "tensorspace.signal.analysis.differential.backward-second-difference",
        new Version(1, 0, 0),
        AlgorithmCapability.Transform,
        "Finite observations on a uniform axis with a positive finite sample interval",
        "1.0",
        "1.0");

    private static DescriptiveNumericalDiagnostic FailureDiagnostic(
        AlgorithmDescriptor descriptor,
        string options,
        string errorCode,
        string errorMessage,
        IEnumerable<NumericWarning> warnings) =>
        new(descriptor, options, null, null, null, null, ToWarnings(warnings), errorCode, errorMessage);

    private static ImmutableArray<DescriptiveMetricDiagnostic> ToWarnings(IEnumerable<NumericWarning> warnings) =>
        warnings.Select(warning => new DescriptiveMetricDiagnostic(warning.Code, warning.Message)).ToImmutableArray();

    private static DescriptiveNumericalDiagnostic ProjectionDiagnostic(int observationCount) =>
        new(AbsoluteProjectionDescriptor, "projection=pointwise-absolute-value;allocation=absolute-values+sample-copy", 1, observationCount, 1, checked((long)observationCount * 2 * sizeof(double)), []);

    private static bool IsAbsoluteProjectionFailure(NumericResult<DescriptiveStatisticsResult> result) =>
        result.ErrorCode is "aetherion.descriptive.resource_limit" or "analysis.non_finite_input";

    private static DescriptiveNumericalDiagnostic ProjectionFailureDiagnostic(NumericResult<DescriptiveStatisticsResult> result) =>
        FailureDiagnostic(
            AbsoluteProjectionDescriptor,
            "projection=pointwise-absolute-value;allocation=absolute-values+sample-copy",
            result.ErrorCode,
            result.ErrorMessage,
            result.Warnings);

    private static CancellationTokenSource? CreateLinkedCancellationSource(CancellationToken applicationToken, CancellationToken contextToken) =>
        applicationToken.CanBeCanceled && contextToken.CanBeCanceled && applicationToken != contextToken
            ? CancellationTokenSource.CreateLinkedTokenSource(applicationToken, contextToken)
            : null;

    private static CancellationToken GetEffectiveToken(
        CancellationToken applicationToken,
        CancellationToken contextToken,
        CancellationTokenSource? linked) => linked?.Token
            ?? (applicationToken.CanBeCanceled ? applicationToken : contextToken);

    private static void CheckCancellation(
        CancellationToken token,
        string checkpoint,
        DescriptiveMetricCheckpoint? testCheckpoint = null)
    {
        token.ThrowIfCancellationRequested();
        testCheckpoint?.Invoke(checkpoint, token);
        token.ThrowIfCancellationRequested();
    }

    private sealed record DifferentialOutput(SampledSeries Series, DifferentialDiagnostics Diagnostics);
}