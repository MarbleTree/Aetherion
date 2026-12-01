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
    long EstimatedWorkUnits,
    long EstimatedAdditionalMemoryBytes,
    ImmutableArray<DescriptiveMetricDiagnostic> Warnings,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public AlgorithmDescriptor AlgorithmDescriptor { get; init; } = AlgorithmDescriptor ?? throw new ArgumentNullException(nameof(AlgorithmDescriptor));

    public string EffectiveOptions { get; init; } = EffectiveOptions ?? throw new ArgumentNullException(nameof(EffectiveOptions));

    public long EstimatedWorkUnits { get; init; } = EstimatedWorkUnits >= 0 ? EstimatedWorkUnits : throw new ArgumentOutOfRangeException(nameof(EstimatedWorkUnits));

    public long EstimatedAdditionalMemoryBytes { get; init; } = EstimatedAdditionalMemoryBytes >= 0 ? EstimatedAdditionalMemoryBytes : throw new ArgumentOutOfRangeException(nameof(EstimatedAdditionalMemoryBytes));

    public ImmutableArray<DescriptiveMetricDiagnostic> Warnings { get; init; } = Warnings.IsDefault
        ? throw new ArgumentException("Warnings must be initialized.", nameof(Warnings))
        : Warnings;

    public string? ErrorCode { get; init; } = string.IsNullOrWhiteSpace(ErrorCode) ? null : ErrorCode.Trim();

    public string? ErrorMessage { get; init; } = ErrorMessage?.Trim();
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
        DescriptiveSeriesResult? seriesResult = null)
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

        if ((status == DescriptiveMetricStatus.Available && value.HasValue == (seriesResult is not null))
            || (status != DescriptiveMetricStatus.Available && (value.HasValue || seriesResult is not null))
            || (value.HasValue && !double.IsFinite(value.Value))
            || (status == DescriptiveMetricStatus.MathematicallyUndefined) != (reasonCode is not null)
            || !string.Equals(effectiveSignalIdentity.DomainFamilyIdentifier, signalDomainFamilyIdentifier, StringComparison.Ordinal)
            || originalCoordinateSupport.IsDefault
            || numericalDiagnostics.IsDefault
            || (seriesResult is not null
                && (!string.Equals(seriesResult.MetricIdentifier, identifier, StringComparison.Ordinal)
                    || !string.Equals(seriesResult.MetricVersion, version, StringComparison.Ordinal)
                    || seriesResult.Status != status
                    || seriesResult.Points.Length != sampleCount
                    || !string.Equals(seriesResult.NumericalUnit, numericalUnit, StringComparison.Ordinal)
                    || !string.Equals(seriesResult.SignalDomainFamilyIdentifier, signalDomainFamilyIdentifier, StringComparison.Ordinal)
                    || seriesResult.EffectiveSignalIdentity != effectiveSignalIdentity
                    || !originalCoordinateSupport.SequenceEqual(seriesResult.Points.Select(point => point.SourceMapping)))))
        {
            throw new ArgumentException("Metric state, value, and reason code are inconsistent.");
        }

        Identifier = identifier;
        Version = version;
        Status = status;
        Value = value;
        SampleCount = sampleCount;
        Denominator = denominator;
        NumericalUnit = numericalUnit.Trim();
        SignalDomainFamilyIdentifier = signalDomainFamilyIdentifier;
        EffectiveSignalIdentity = effectiveSignalIdentity;
        OriginalCoordinateSupport = originalCoordinateSupport;
        NumericalDiagnostics = numericalDiagnostics;
        ReasonCode = reasonCode;
        SeriesResult = seriesResult;
    }

    public string Identifier { get; }

    public string Version { get; }

    public DescriptiveMetricStatus Status { get; }

    public double? Value { get; }

    public int SampleCount { get; }

    public int? Denominator { get; }

    public string NumericalUnit { get; }

    public string SignalDomainFamilyIdentifier { get; }

    public EffectiveSignalIdentity EffectiveSignalIdentity { get; }

    public ImmutableArray<ObservationCoordinateMapping> OriginalCoordinateSupport { get; }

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
        string? reasonCode)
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
            || (status == DescriptiveMetricStatus.Available && points.IsEmpty)
            || (status != DescriptiveMetricStatus.Available && !points.IsEmpty)
            || (status == DescriptiveMetricStatus.MathematicallyUndefined) != (reasonCode is not null))
        {
            throw new ArgumentException("Descriptive series state and content are inconsistent.");
        }

        for (int index = 0; index < points.Length; index++)
        {
            DescriptiveSeriesPoint point = points[index];
            double expectedEvaluationCoordinate = point.OriginalFittingEndpointCoordinate - (differenceOrder == 1 ? 0.5d : 1d);
            if (point.LocalNumericalIndex != index
                || point.CausalAvailabilityCoordinate != point.OriginalFittingEndpointCoordinate
                || point.NumericalEvaluationCoordinate != expectedEvaluationCoordinate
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
            || numericContext is null)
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