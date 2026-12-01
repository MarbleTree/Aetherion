using System.Collections.Immutable;
using TensorSpace.Core.Execution;
using TensorSpace.Core.Metadata;

namespace Aetherion.Analysis.Contracts;

public enum DescriptiveMetricStatus
{
    Available = 0,
    MathematicallyUndefined = 1,
    NotRequested = 2,
    NumericalExecutionFailure = 3,
}

public sealed record EffectiveDescriptiveNumericContext(
    int? Seed,
    double AbsoluteTolerance,
    double RelativeTolerance,
    int MaximumWorkUnits,
    int MaximumMemoryMegabytes,
    TimeSpan? MaximumWallClockTime,
    string MissingValuePolicy,
    string InfiniteValuePolicy)
{
    internal static EffectiveDescriptiveNumericContext From(NumericContext context) => new(
        context.Seed,
        context.AbsoluteTolerance,
        context.RelativeTolerance,
        context.Budget.MaxIterations,
        context.Budget.MaxMemoryMegabytes,
        context.Budget.MaxWallClockTime,
        context.MissingValuePolicy.ToString(),
        context.InfiniteValuePolicy.ToString());
}

public sealed record DescriptiveNumericalDiagnostic(
    AlgorithmDescriptor AlgorithmDescriptor,
    string EffectiveOptions,
    int? WorkEstimateVersion,
    long? EstimatedWorkUnits,
    int? MemoryEstimateVersion,
    long? EstimatedAdditionalMemoryBytes,
    ImmutableArray<DescriptiveMetricDiagnostic> Warnings,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public AlgorithmDescriptor AlgorithmDescriptor { get; init; } = AlgorithmDescriptor ?? throw new ArgumentNullException(nameof(AlgorithmDescriptor));

    public string EffectiveOptions { get; init; } = EffectiveOptions ?? throw new ArgumentNullException(nameof(EffectiveOptions));

    public int? WorkEstimateVersion { get; init; } = WorkEstimateVersion is > 0 ? WorkEstimateVersion : WorkEstimateVersion is null ? null : throw new ArgumentOutOfRangeException(nameof(WorkEstimateVersion));

    public long? EstimatedWorkUnits { get; init; } = EstimatedWorkUnits is >= 0 ? EstimatedWorkUnits : EstimatedWorkUnits is null ? null : throw new ArgumentOutOfRangeException(nameof(EstimatedWorkUnits));

    public int? MemoryEstimateVersion { get; init; } = MemoryEstimateVersion is > 0 ? MemoryEstimateVersion : MemoryEstimateVersion is null ? null : throw new ArgumentOutOfRangeException(nameof(MemoryEstimateVersion));

    public long? EstimatedAdditionalMemoryBytes { get; init; } = EstimatedAdditionalMemoryBytes is >= 0 ? EstimatedAdditionalMemoryBytes : EstimatedAdditionalMemoryBytes is null ? null : throw new ArgumentOutOfRangeException(nameof(EstimatedAdditionalMemoryBytes));

    public ImmutableArray<DescriptiveMetricDiagnostic> Warnings { get; init; } = Warnings.IsDefault
        ? throw new ArgumentException("Warnings must be initialized.", nameof(Warnings))
        : Warnings;

    public string? ErrorCode { get; init; } = string.IsNullOrWhiteSpace(ErrorCode) ? null : ErrorCode.Trim();

    public string? ErrorMessage { get; init; } = ErrorMessage?.Trim();

    public bool EstimatesAvailable => WorkEstimateVersion.HasValue
        && EstimatedWorkUnits.HasValue
        && MemoryEstimateVersion.HasValue
        && EstimatedAdditionalMemoryBytes.HasValue;
}

public sealed record DescriptiveMetricDiagnostic
{
    public DescriptiveMetricDiagnostic(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(message);
        Code = code.Trim();
        Message = message.Trim();
    }

    public string Code { get; }

    public string Message { get; }
}

public sealed class DescriptiveMetricValue
{
    internal DescriptiveMetricValue(
        string identifier,
        string version,
        DescriptiveMetricStatus status,
        double? value,
        int sampleCount,
        int? denominator,
        string numericalUnit,
        string signalDomainFamilyIdentifier,
        EffectiveSignalIdentity effectiveSignalIdentity,
        ImmutableArray<ObservationCoordinateMapping> originalCoordinateSupport,
        ImmutableArray<DescriptiveNumericalDiagnostic> numericalDiagnostics,
        string? reasonCode,
        DescriptiveSeriesResult? seriesResult = null,
        int? expectedSampleCount = null,
        ImmutableArray<ObservationCoordinateMapping> expectedCoordinateSupport = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        ArgumentException.ThrowIfNullOrWhiteSpace(signalDomainFamilyIdentifier);
        ArgumentNullException.ThrowIfNull(effectiveSignalIdentity);
        if (!Enum.IsDefined(status) || sampleCount < 0 || denominator is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }
        int effectiveExpectedSampleCount = expectedSampleCount ?? sampleCount;
        ImmutableArray<ObservationCoordinateMapping> effectiveExpectedSupport = expectedCoordinateSupport.IsDefault
            ? originalCoordinateSupport
            : expectedCoordinateSupport;

        if (seriesResult is not null)
        {
            if (originalCoordinateSupport.Length != seriesResult.Points.Length)
            {
                throw new ArgumentException("Series metric coordinate support must align with its points.");
            }

            for (int index = 0; index < originalCoordinateSupport.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Equals(originalCoordinateSupport[index], seriesResult.Points[index].SourceMapping))
                {
                    throw new ArgumentException("Series metric coordinate support must align with its points.");
                }
            }
        }

        bool available = status == DescriptiveMetricStatus.Available;
        if ((available && value.HasValue == (seriesResult is not null))
            || (status != DescriptiveMetricStatus.Available && (value.HasValue || seriesResult is not null))
            || (value.HasValue && !double.IsFinite(value.Value))
            || (status == DescriptiveMetricStatus.MathematicallyUndefined) != (reasonCode is not null)
            || !string.Equals(effectiveSignalIdentity.DomainFamilyIdentifier, signalDomainFamilyIdentifier, StringComparison.Ordinal)
            || originalCoordinateSupport.IsDefault
            || effectiveExpectedSampleCount < 0
            || effectiveExpectedSupport.IsDefault
            || effectiveExpectedSupport.Length > effectiveExpectedSampleCount
            || numericalDiagnostics.IsDefault
            || (available
                && (sampleCount <= 0
                    || effectiveExpectedSampleCount != sampleCount
                    || originalCoordinateSupport.Length != sampleCount
                    || effectiveExpectedSupport.Length != effectiveExpectedSampleCount
                    || !originalCoordinateSupport.SequenceEqual(effectiveExpectedSupport)))
            || (!available && (sampleCount != 0 || !originalCoordinateSupport.IsEmpty))
            || (seriesResult is not null
                && (!string.Equals(seriesResult.MetricIdentifier, identifier, StringComparison.Ordinal)
                    || !string.Equals(seriesResult.MetricVersion, version, StringComparison.Ordinal)
                    || seriesResult.Status != status
                    || seriesResult.Points.Length != sampleCount
                    || !string.Equals(seriesResult.NumericalUnit, numericalUnit, StringComparison.Ordinal)
                    || !string.Equals(seriesResult.SignalDomainFamilyIdentifier, signalDomainFamilyIdentifier, StringComparison.Ordinal)
                    || seriesResult.EffectiveSignalIdentity != effectiveSignalIdentity)))
        {
            throw new ArgumentException("Metric state, value, and reason code are inconsistent.");
        }

        Identifier = identifier;
        Version = version;
        Status = status;
        Value = value;
        SampleCount = sampleCount;
        ExpectedSampleCount = effectiveExpectedSampleCount;
        Denominator = denominator;
        NumericalUnit = numericalUnit.Trim();
        SignalDomainFamilyIdentifier = signalDomainFamilyIdentifier;
        EffectiveSignalIdentity = effectiveSignalIdentity;
        OriginalCoordinateSupport = originalCoordinateSupport;
        ExpectedCoordinateSupport = effectiveExpectedSupport;
        ExpectedCoordinateSupportComplete = ExpectedCoordinateSupport.Length == ExpectedSampleCount;
        NumericalDiagnostics = numericalDiagnostics;
        ReasonCode = reasonCode;
        SeriesResult = seriesResult;
    }

    public string Identifier { get; }

    public string Version { get; }

    public DescriptiveMetricStatus Status { get; }

    public double? Value { get; }

    public int SampleCount { get; }

    public int ExpectedSampleCount { get; }

    public int RealizedSampleCount => SampleCount;

    public int? Denominator { get; }

    public string NumericalUnit { get; }

    public string SignalDomainFamilyIdentifier { get; }

    public EffectiveSignalIdentity EffectiveSignalIdentity { get; }

    public ImmutableArray<ObservationCoordinateMapping> OriginalCoordinateSupport { get; }

    public ImmutableArray<ObservationCoordinateMapping> ExpectedCoordinateSupport { get; }

    public bool ExpectedCoordinateSupportComplete { get; }

    public ImmutableArray<DescriptiveNumericalDiagnostic> NumericalDiagnostics { get; }

    public string? ReasonCode { get; }

    public DescriptiveSeriesResult? SeriesResult { get; }
}

public sealed record DescriptiveSeriesPoint
{
    public DescriptiveSeriesPoint(
        int localNumericalIndex,
        int originalFittingEndpointCoordinate,
        double numericalEvaluationCoordinate,
        int causalAvailabilityCoordinate,
        double value,
        ObservationCoordinateMapping sourceMapping)
    {
        ArgumentNullException.ThrowIfNull(sourceMapping);
        if (localNumericalIndex < 0
            || originalFittingEndpointCoordinate < 0
            || !double.IsFinite(numericalEvaluationCoordinate)
            || causalAvailabilityCoordinate < originalFittingEndpointCoordinate
            || !double.IsFinite(value)
            || sourceMapping.NumericalCoordinate != originalFittingEndpointCoordinate)
        {
            throw new ArgumentOutOfRangeException(nameof(localNumericalIndex), "Difference values and coordinates must be finite and endpoint-aligned.");
        }

        LocalNumericalIndex = localNumericalIndex;
        OriginalFittingEndpointCoordinate = originalFittingEndpointCoordinate;
        NumericalEvaluationCoordinate = numericalEvaluationCoordinate;
        CausalAvailabilityCoordinate = causalAvailabilityCoordinate;
        Value = value;
        SourceMapping = sourceMapping;
    }

    public int LocalNumericalIndex { get; }

    public int OriginalFittingEndpointCoordinate { get; }

    public double NumericalEvaluationCoordinate { get; }

    public int CausalAvailabilityCoordinate { get; }

    public double Value { get; }

    public ObservationCoordinateMapping SourceMapping { get; }
}

public sealed class DescriptiveSeriesResult
{
    internal DescriptiveSeriesResult(
        string metricIdentifier,
        string metricVersion,
        DescriptiveMetricStatus status,
        ImmutableArray<DescriptiveSeriesPoint> points,
        int inputObservationCount,
        string numericalUnit,
        string signalDomainFamilyIdentifier,
        EffectiveSignalIdentity effectiveSignalIdentity,
        int differenceOrder,
        ImmutableArray<DescriptiveNumericalDiagnostic> numericalDiagnostics,
        string? reasonCode,
        int? expectedOutputCount = null,
        int? realizedOutputCount = null,
        ImmutableArray<ObservationCoordinateMapping> expectedCoordinateSupport = default,
        ImmutableArray<ObservationCoordinateMapping> realizedCoordinateSupport = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metricIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(metricVersion);
        ArgumentNullException.ThrowIfNull(effectiveSignalIdentity);
        if (!Enum.IsDefined(status)
            || inputObservationCount < 0
            || differenceOrder is < 1 or > 2
            || string.IsNullOrWhiteSpace(numericalUnit)
            || string.IsNullOrWhiteSpace(signalDomainFamilyIdentifier)
            || !string.Equals(effectiveSignalIdentity.DomainFamilyIdentifier, signalDomainFamilyIdentifier, StringComparison.Ordinal)
            || points.IsDefault
            || numericalDiagnostics.IsDefault
            || expectedOutputCount is < 0
            || realizedOutputCount is < 0
            || (status == DescriptiveMetricStatus.Available && points.IsEmpty)
            || (status != DescriptiveMetricStatus.Available && !points.IsEmpty)
            || (status == DescriptiveMetricStatus.MathematicallyUndefined) != (reasonCode is not null))
        {
            throw new ArgumentException("Descriptive series state and content are inconsistent.");
        }

        ExpectedOutputCount = expectedOutputCount ?? points.Length;
        RealizedOutputCount = realizedOutputCount ?? points.Length;
        ExpectedCoordinateSupport = expectedCoordinateSupport.IsDefault
            ? points.Select(point => point.SourceMapping).ToImmutableArray()
            : expectedCoordinateSupport;
        RealizedCoordinateSupport = realizedCoordinateSupport.IsDefault
            ? points.Select(point => point.SourceMapping).ToImmutableArray()
            : realizedCoordinateSupport;
        ExpectedCoordinateSupportComplete = ExpectedCoordinateSupport.Length == ExpectedOutputCount;
        RealizedCoordinateSupportComplete = RealizedCoordinateSupport.Length == RealizedOutputCount;
        if (ExpectedOutputCount != Math.Max(0, inputObservationCount - differenceOrder)
            || RealizedOutputCount > ExpectedOutputCount
            || ExpectedCoordinateSupport.Length > ExpectedOutputCount
            || RealizedCoordinateSupport.Length > RealizedOutputCount
            || (status == DescriptiveMetricStatus.MathematicallyUndefined
                && (RealizedOutputCount != 0 || !RealizedCoordinateSupport.IsEmpty))
            || (status == DescriptiveMetricStatus.Available
                && (RealizedOutputCount != ExpectedOutputCount
                    || points.Length != RealizedOutputCount
                    || !ExpectedCoordinateSupportComplete
                    || !RealizedCoordinateSupportComplete))
            || (status != DescriptiveMetricStatus.Available && !points.IsEmpty))
        {
            throw new ArgumentException("Expected and realized difference counts/support do not match the declared stencil.");
        }

        for (int index = 0; index < points.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DescriptiveSeriesPoint point = points[index];
            double expectedEvaluationCoordinate = point.OriginalFittingEndpointCoordinate - (differenceOrder == 1 ? 0.5d : 1d);
            if (point.LocalNumericalIndex != index
                || point.CausalAvailabilityCoordinate != point.OriginalFittingEndpointCoordinate
                || point.NumericalEvaluationCoordinate != expectedEvaluationCoordinate
                || !Equals(RealizedCoordinateSupport[index], point.SourceMapping)
                || !Equals(ExpectedCoordinateSupport[index], point.SourceMapping)
                || (index > 0 && point.OriginalFittingEndpointCoordinate != points[index - 1].OriginalFittingEndpointCoordinate + 1))
            {
                throw new ArgumentException("Difference series points must be ordered and aligned to the declared stencil.");
            }
        }

        MetricIdentifier = metricIdentifier;
        MetricVersion = metricVersion;
        Status = status;
        Points = points;
        InputObservationCount = inputObservationCount;
        NumericalUnit = numericalUnit;
        SignalDomainFamilyIdentifier = signalDomainFamilyIdentifier;
        EffectiveSignalIdentity = effectiveSignalIdentity;
        DifferenceOrder = differenceOrder;
        NumericalDiagnostics = numericalDiagnostics;
        ReasonCode = reasonCode;
    }

    public string MetricIdentifier { get; }

    public string MetricVersion { get; }

    public DescriptiveMetricStatus Status { get; }

    public ImmutableArray<DescriptiveSeriesPoint> Points { get; }

    public int InputObservationCount { get; }

    public int ExpectedOutputCount { get; }

    public int RealizedOutputCount { get; }

    public ImmutableArray<ObservationCoordinateMapping> ExpectedCoordinateSupport { get; }

    public bool ExpectedCoordinateSupportComplete { get; }

    public ImmutableArray<ObservationCoordinateMapping> RealizedCoordinateSupport { get; }

    public bool RealizedCoordinateSupportComplete { get; }

    public string NumericalUnit { get; }

    public string SignalDomainFamilyIdentifier { get; }

    public EffectiveSignalIdentity EffectiveSignalIdentity { get; }

    public int DifferenceOrder { get; }

    public int ObservationStepOrder => DifferenceOrder;

    public ImmutableArray<DescriptiveNumericalDiagnostic> NumericalDiagnostics { get; }

    public string? ReasonCode { get; }
}

public sealed class DescriptiveMetricOperationResult
{
    internal DescriptiveMetricOperationResult(
        bool succeeded,
        SignalTransformationResult sourceTransformationResult,
        ImmutableArray<DescriptiveMetricValue> metrics,
        DescriptiveSeriesResult? series,
        ImmutableArray<DescriptiveNumericalDiagnostic> diagnostics,
        EffectiveDescriptiveNumericContext numericContext,
        string? errorCode,
        string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(sourceTransformationResult);
        if ((errorCode is null) != (errorMessage is null)
            || succeeded == (errorCode is not null)
            || metrics.IsDefault
            || diagnostics.IsDefault
            || numericContext is null
            || (succeeded && (metrics.Any(metric => metric.Status == DescriptiveMetricStatus.NumericalExecutionFailure)
                || series?.Status == DescriptiveMetricStatus.NumericalExecutionFailure))
            || (!succeeded && (metrics.Any(metric => metric.Status == DescriptiveMetricStatus.Available)
                || series?.Status == DescriptiveMetricStatus.Available)))
        {
            throw new ArgumentException("Operation status and failure details are inconsistent.");
        }

        Succeeded = succeeded;
        SourceTransformationResult = sourceTransformationResult;
        Metrics = metrics;
        Series = series;
        Diagnostics = diagnostics;
        NumericContext = numericContext;
        ErrorCode = errorCode?.Trim();
        ErrorMessage = errorMessage?.Trim();
    }

    public bool Succeeded { get; }

    public SignalTransformationResult SourceTransformationResult { get; }

    public ImmutableArray<DescriptiveMetricValue> Metrics { get; }

    public DescriptiveSeriesResult? Series { get; }

    public ImmutableArray<DescriptiveNumericalDiagnostic> Diagnostics { get; }

    public EffectiveDescriptiveNumericContext NumericContext { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }
}