using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using TensorSpace.Core.Data;
using TensorSpace.Core.Diagnostics;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;
using TensorSpace.SignalProcessing.Smoothing;

namespace Aetherion.Analysis.TensorSpace;

public static class TensorSpaceSignalTransformationAdapter
{
    public static SignalTransformationAdapterResult Transform(
        ObservationDomainSeries series,
        SignalTransformationConfiguration configuration,
        NumericContext numericContext,
        CancellationToken cancellationToken = default) =>
        Transform(series, configuration, numericContext, cancellationToken, null);

    internal static SignalTransformationAdapterResult Transform(
        ObservationDomainSeries series,
        SignalTransformationConfiguration configuration,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(numericContext);

        using CancellationTokenSource? linkedCancellation = CreateLinkedCancellationSource(
            cancellationToken,
            numericContext.CancellationToken);
        CancellationToken effectiveCancellationToken = linkedCancellation?.Token
            ?? (cancellationToken.CanBeCanceled ? cancellationToken : numericContext.CancellationToken);
        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "before-input-conversion");

        int requiredWarmupCount = configuration.RequiredWarmupObservationCount(series.Metadata.WindowPolicy);
        if (series.WarmupValues.Length != requiredWarmupCount)
        {
            return Failure(
                SignalTransformationStatus.InvalidConfiguration,
                "aetherion.a2.signal_transformation.warmup_configuration_mismatch",
                $"The effective transformation requires {requiredWarmupCount} external warm-up observations, but preparation supplied {series.WarmupValues.Length}.");
        }

        long combinedCount = (long)series.WarmupValues.Length + series.FittingValues.Length;
        if (combinedCount > ObservationDomainResourcePolicy.MaximumPreparedObservationCount)
        {
            return Failure(
                SignalTransformationStatus.ResourceBudgetFailure,
                "aetherion.a2.signal_transformation.preparation_resource_limit",
                $"Combined fitting and warm-up input exceeds the Aetherion preparation limit of {ObservationDomainResourcePolicy.MaximumPreparedObservationCount} observations.");
        }

        SampledSeries sampledInput = CreateCombinedSampledSeries(
            series,
            numericContext,
            effectiveCancellationToken,
            cancellationCheckpoint);
        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "after-sampled-input-construction");
        ISignalSmoother smoother = configuration.Method switch
        {
            SignalTransformationMethod.Identity => new IdentitySmoother(),
            SignalTransformationMethod.TrailingSimpleMovingAverage => new SimpleMovingAverageSmoother(
                new SimpleMovingAverageOptions(configuration.WindowSize!.Value)),
            _ => throw new InvalidOperationException("The validated transformation method is unsupported."),
        };

        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "before-tensorspace-execution");
        NumericContext executionContext = new(
            numericContext.Seed,
            numericContext.RelativeTolerance,
            numericContext.AbsoluteTolerance,
            numericContext.Budget,
            numericContext.MissingValuePolicy,
            numericContext.InfiniteValuePolicy,
            effectiveCancellationToken);

        NumericResult<SmoothingResult> execution = smoother.Smooth(sampledInput, executionContext);
        if (!execution.IsSuccess)
        {
            if (string.Equals(execution.ErrorCode, SmoothingErrorCodes.CancellationRequested, StringComparison.Ordinal)
                && effectiveCancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(effectiveCancellationToken);
            }

            return Failure(
                MapFailureStatus(execution.ErrorCode),
                execution.ErrorCode,
                execution.ErrorMessage);
        }

        SmoothingResult smoothing = execution.Value;
        SmoothingDiagnostics diagnostics = smoothing.Diagnostics;
        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "before-result-validation");
        if (!IsConsistent(
                smoothing,
                sampledInput,
                series,
                configuration,
                smoother.AlgorithmDescriptor,
                effectiveCancellationToken,
                cancellationCheckpoint))
        {
            return Failure(
                SignalTransformationStatus.InconsistentTensorSpaceResult,
                "aetherion.a2.signal_transformation.tensor_space_alignment_inconsistent",
                "TensorSpace returned output counts, endpoint mapping, units, causality, or diagnostics inconsistent with the requested transformation.");
        }

        int firstFittingCoordinate = diagnostics.OutputToInputIndexOffset - series.WarmupValues.Length;
        if (firstFittingCoordinate < 0)
        {
            return Failure(
                SignalTransformationStatus.InconsistentTensorSpaceResult,
                "aetherion.a2.signal_transformation.tensor_space_warmup_output_present",
                "TensorSpace returned outputs whose endpoint coordinates precede the requested fitting window.");
        }

        ImmutableArray<double>.Builder transformedValues = ImmutableArray.CreateBuilder<double>();
        ImmutableArray<double>.Builder residualValues = ImmutableArray.CreateBuilder<double>();
        ImmutableArray<int>.Builder fittingCoordinates = ImmutableArray.CreateBuilder<int>();
        ImmutableArray<ObservationCoordinateMapping>.Builder sourceMappings = ImmutableArray.CreateBuilder<ObservationCoordinateMapping>();
        for (int outputIndex = 0; outputIndex < diagnostics.OutputSampleCount; outputIndex++)
        {
            CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "output-mapping");
            int combinedInputEndpointIndex = checked(outputIndex + diagnostics.OutputToInputIndexOffset);
            int fittingCoordinate = combinedInputEndpointIndex - series.WarmupValues.Length;
            if (fittingCoordinate < 0)
            {
                continue;
            }

            if (fittingCoordinate >= series.FittingValues.Length)
            {
                return Failure(
                    SignalTransformationStatus.InconsistentTensorSpaceResult,
                    "aetherion.a2.signal_transformation.tensor_space_output_outside_fitting_window",
                    "A TensorSpace output endpoint does not map to an original fitting observation.");
            }

            transformedValues.Add(smoothing.SmoothedSeries[outputIndex]);
            residualValues.Add(smoothing.ResidualSeries[outputIndex]);
            fittingCoordinates.Add(fittingCoordinate);
            sourceMappings.Add(series.FittingMappings[fittingCoordinate]);
        }

        int expectedFirstFittingCoordinate = series.Metadata.WindowPolicy == ObservationWindowPolicy.ExpandingHistory
            && configuration.Method == SignalTransformationMethod.TrailingSimpleMovingAverage
                ? configuration.WindowSize!.Value - 1
                : 0;
        int expectedOutputCount = series.FittingValues.Length - expectedFirstFittingCoordinate;
        if (transformedValues.Count != expectedOutputCount
            || fittingCoordinates.Count != expectedOutputCount
            || (fittingCoordinates.Count > 0 && fittingCoordinates[0] != expectedFirstFittingCoordinate)
            || (fittingCoordinates.Count > 0 && fittingCoordinates[^1] != series.FittingValues.Length - 1))
        {
            return Failure(
                SignalTransformationStatus.InconsistentTensorSpaceResult,
                "aetherion.a2.signal_transformation.tensor_space_fitting_output_count_inconsistent",
                "TensorSpace output count or first/last fitting coordinate does not match the requested rolling or expanding transformation.");
        }

        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "before-result-construction");
        ImmutableArray<int> localIndices = Enumerable.Range(0, transformedValues.Count).ToImmutableArray();
        TransformedObservationSeries transformedSignal = new(
            configuration.CreateEffectiveSignalIdentity(),
            series.Metadata.NumericalUnit,
            transformedValues,
            localIndices,
            fittingCoordinates,
            sourceMappings);
        TransformedObservationSeries residualSignal = new(
            configuration.CreateEffectiveResidualIdentity(),
            series.Metadata.NumericalUnit,
            residualValues,
            localIndices,
            fittingCoordinates,
            sourceMappings);
        ImmutableArray<SignalTransformationDiagnostic> executionDiagnostics = execution.Warnings
            .Select(warning => new SignalTransformationDiagnostic(
                warning.Code,
                warning.Message,
                SignalTransformationDiagnosticSeverity.Warning))
            .ToImmutableArray();
        SignalTransformationMetadata metadata = new(
            configuration,
            diagnostics,
            series.FittingValues.Length,
            series.WarmupValues.Length,
            expectedFirstFittingCoordinate,
            numericContext.Budget,
            executionDiagnostics);
        SignalTransformationResult result = new(series, transformedSignal, residualSignal, metadata);
        SignalTransformationAdapterResult success = SignalTransformationAdapterResult.Success(result, executionDiagnostics);
        CheckCancellation(effectiveCancellationToken, cancellationCheckpoint, "before-success-publication");
        return success;
    }

    private static SampledSeries CreateCombinedSampledSeries(
        ObservationDomainSeries series,
        NumericContext numericContext,
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint)
    {
        int sampleCount = series.WarmupValues.Length + series.FittingValues.Length;
        double[] samples = new double[sampleCount];
        for (int index = 0; index < sampleCount; index++)
        {
            CheckCancellation(cancellationToken, cancellationCheckpoint, "input-conversion");
            decimal sourceValue = index < series.WarmupValues.Length
                ? series.WarmupValues[index]
                : series.FittingValues[index - series.WarmupValues.Length];
            if (sourceValue <= 0)
            {
                throw new ObservationDomainSampleConversionException(
                    "aetherion.analysis.signal_transformation.invalid_numeric_input",
                    $"Prepared observation at combined index {index} must be positive.",
                    index);
            }

            double converted = decimal.ToDouble(sourceValue);
            if (!double.IsFinite(converted))
            {
                throw new ObservationDomainSampleConversionException(
                    "aetherion.analysis.signal_transformation.non_finite_conversion",
                    $"Prepared observation at combined index {index} did not convert to a finite binary64 value.",
                    index);
            }

            samples[index] = converted;
        }

        CheckCancellation(cancellationToken, cancellationCheckpoint, "after-input-conversion");
        return new SampledSeries(
            samples,
            TimeAxis.CreateUniform(samples.Length, 1, ObservationDomainSampledSeriesAdapter.SampleIntervalUnit),
            series.Metadata.NumericalUnit,
            numericContext.MissingValuePolicy,
            numericContext.InfiniteValuePolicy);
    }

    private static bool IsConsistent(
        SmoothingResult result,
        SampledSeries input,
        ObservationDomainSeries source,
        SignalTransformationConfiguration configuration,
        AlgorithmDescriptor expectedAlgorithmDescriptor,
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint)
    {
        SmoothingDiagnostics diagnostics = result.Diagnostics;
        int expectedWindowSize = configuration.WindowSize ?? 1;
        int expectedOffset = configuration.Method == SignalTransformationMethod.Identity ? 0 : expectedWindowSize - 1;
        int expectedOutputCount = input.Count - expectedOffset;
        if (configuration.Method == SignalTransformationMethod.TrailingSimpleMovingAverage
            && expectedWindowSize > input.Count)
        {
            return false;
        }

        string expectedAlgorithmIdentifier = configuration.AlgorithmIdentifier;
        if (diagnostics.AlgorithmDescriptor != expectedAlgorithmDescriptor
            || !string.Equals(diagnostics.AlgorithmDescriptor.Id, expectedAlgorithmIdentifier, StringComparison.Ordinal)
            || diagnostics.AlgorithmDescriptor.Version != new Version(1, 0, 0)
            || diagnostics.AlgorithmDescriptor.Capability != AlgorithmCapability.Transform
            || !string.Equals(diagnostics.AlgorithmDescriptor.OptionsSchemaVersion, "1.0", StringComparison.Ordinal)
            || !string.Equals(diagnostics.AlgorithmDescriptor.OutputSchemaVersion, "1.0", StringComparison.Ordinal)
            || diagnostics.InputSampleCount != input.Count
            || diagnostics.OutputSampleCount != expectedOutputCount
            || diagnostics.WindowSize != expectedWindowSize
            || diagnostics.FirstValidInputIndex != expectedOffset
            || diagnostics.LastValidInputIndex != input.Count - 1
            || diagnostics.WarmupSampleCount != expectedOffset
            || diagnostics.OutputToInputIndexOffset != expectedOffset
            || !diagnostics.IsCausal
            || !string.Equals(
                diagnostics.EndpointAlignmentConvention,
                configuration.Method == SignalTransformationMethod.Identity ? "input-sample" : "trailing-window-endpoint",
                StringComparison.Ordinal)
            || diagnostics.TheoreticalGroupDelaySamples != (configuration.Method == SignalTransformationMethod.Identity
                ? 0d
                : expectedOffset / 2d)
            || diagnostics.SampleInterval != 1d
            || !string.Equals(diagnostics.SampleIntervalUnit, ObservationDomainSampledSeriesAdapter.SampleIntervalUnit, StringComparison.Ordinal)
            || !string.Equals(diagnostics.ValueUnit, source.Metadata.NumericalUnit, StringComparison.Ordinal)
            || result.SmoothedSeries.Count != expectedOutputCount
            || result.ResidualSeries.Count != expectedOutputCount
            || !result.SmoothedSeries.Axis.TryGetUniformSampleInterval(out double transformedInterval, out string? transformedIntervalUnit)
            || transformedInterval != 1d
            || !string.Equals(transformedIntervalUnit, ObservationDomainSampledSeriesAdapter.SampleIntervalUnit, StringComparison.Ordinal)
            || !result.ResidualSeries.Axis.TryGetUniformSampleInterval(out double residualInterval, out string? residualIntervalUnit)
            || residualInterval != 1d
            || !string.Equals(residualIntervalUnit, ObservationDomainSampledSeriesAdapter.SampleIntervalUnit, StringComparison.Ordinal)
            || !string.Equals(result.SmoothedSeries.ValueUnit, source.Metadata.NumericalUnit, StringComparison.Ordinal)
            || !string.Equals(result.ResidualSeries.ValueUnit, source.Metadata.NumericalUnit, StringComparison.Ordinal))
        {
            return false;
        }

        for (int index = 0; index < result.SmoothedSeries.Count; index++)
        {
            CheckCancellation(cancellationToken, cancellationCheckpoint, "result-validation");
            if (!double.IsFinite(result.SmoothedSeries[index])
                || !double.IsFinite(result.ResidualSeries[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static SignalTransformationStatus MapFailureStatus(string errorCode) => errorCode switch
    {
        SmoothingErrorCodes.WindowExceedsInput => SignalTransformationStatus.InsufficientHistory,
        SmoothingErrorCodes.InvalidAxisKind => SignalTransformationStatus.UnsupportedSampling,
        SmoothingErrorCodes.NonFiniteInput => SignalTransformationStatus.InvalidNumericInput,
        SmoothingErrorCodes.ResourceBudgetExceeded => SignalTransformationStatus.ResourceBudgetFailure,
        SmoothingErrorCodes.TimeBudgetExceeded => SignalTransformationStatus.TimeBudgetFailure,
        _ => SignalTransformationStatus.NumericalFailure,
    };

    private static CancellationTokenSource? CreateLinkedCancellationSource(
        CancellationToken requestToken,
        CancellationToken contextToken)
    {
        if (requestToken.CanBeCanceled
            && contextToken.CanBeCanceled
            && requestToken != contextToken)
        {
            return CancellationTokenSource.CreateLinkedTokenSource(requestToken, contextToken);
        }

        return null;
    }

    private static void CheckCancellation(
        CancellationToken cancellationToken,
        Action<string, CancellationToken>? cancellationCheckpoint,
        string checkpoint)
    {
        cancellationCheckpoint?.Invoke(checkpoint, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static SignalTransformationAdapterResult Failure(
        SignalTransformationStatus status,
        string code,
        string message) =>
        SignalTransformationAdapterResult.Failure(
            status,
            new SignalTransformationDiagnostic(code, message, SignalTransformationDiagnosticSeverity.Error));
}