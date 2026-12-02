using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

public enum WindowSensitivityExecutionLifecycleStatus
{
    Completed = 0,
    CompletedWithFailures = 1,
    Failed = 2,
}

public enum WindowSensitivityPredicateState
{
    Unestablished = 0,
    EstablishedFalse = 1,
    EstablishedTrue = 2,
}

public enum WindowSensitivityCellExecutionStatus
{
    NotAttemptedPreflightExcluded = 0,
    NotAttemptedExecutionStopped = 1,
    Succeeded = 2,
    Failed = 3,
}

public enum WindowSensitivityPopulationExecutionState
{
    Ineligible = 0,
    NotAttempted = 1,
    Succeeded = 2,
    Failed = 3,
}

public enum WindowSensitivityRealizedSupportState
{
    Available = 0,
    DefinedEmpty = 1,
    UnavailableDueToExpectedSupport = 2,
    UnavailableDueToConfigurationFailure = 3,
}

public enum WindowSensitivityMetricState
{
    Available = 0,
    MathematicallyUndefined = 1,
    Unavailable = 2,
    CalculationFailure = 3,
}

public enum WindowSensitivityAggregateValueRole
{
    CellMetric = 0,
    C01Metric = 1,
    C02Reference = 2,
    C02Comparison = 3,
    C02SignedDifference = 4,
    C03MeanDifference = 5,
}

public enum WindowSensitivityNumericalOperationKind
{
    ConfigurationTransformation = 0,
    SignalMetrics = 1,
    ResidualMetrics = 2,
    FirstDifferenceMetrics = 3,
    SecondDifferenceMetrics = 4,
    C01MatchedIdentityRms = 5,
    C03SupplementaryMean = 6,
    C03PrimaryMean = 7,
    AggregateStatistics = 8,
    C01MatchedAlternateRms = 9,
}

public enum WindowSensitivityNumericalOperationStatus
{
    NotAttempted = 0,
    AttemptedSucceeded = 1,
    AttemptedFailed = 2,
}

public sealed record WindowSensitivityNumericalOperationEvidence
{
    public WindowSensitivityNumericalOperationEvidence(
        int candidateOrdinal,
        int? configurationIndex,
        string evidenceKey,
        WindowSensitivityNumericalOperationKind operation,
        WindowSensitivityNumericalOperationStatus status,
        bool adapterInvoked,
        int tensorSpaceOperationReservations,
        int? tensorSpaceOperationAttemptsObserved,
        int diagnosticReferenceOccurrences,
        int warningReferenceOccurrences)
    {
        if (candidateOrdinal < -1 || configurationIndex is < 0 or >= 16
            || string.IsNullOrWhiteSpace(evidenceKey) || !Enum.IsDefined(operation) || !Enum.IsDefined(status)
            || adapterInvoked != (status != WindowSensitivityNumericalOperationStatus.NotAttempted)
            || tensorSpaceOperationReservations < 0 || tensorSpaceOperationAttemptsObserved is < 0
            || (tensorSpaceOperationAttemptsObserved.HasValue && tensorSpaceOperationAttemptsObserved > tensorSpaceOperationReservations)
            || diagnosticReferenceOccurrences < 0 || warningReferenceOccurrences < 0)
            throw new ArgumentOutOfRangeException(nameof(status));
        CandidateOrdinal = candidateOrdinal;
        ConfigurationIndex = configurationIndex;
        EvidenceKey = evidenceKey.Trim();
        Operation = operation;
        Status = status;
        AdapterInvoked = adapterInvoked;
        TensorSpaceOperationReservations = tensorSpaceOperationReservations;
        TensorSpaceOperationAttemptsObserved = tensorSpaceOperationAttemptsObserved;
        DiagnosticReferenceOccurrences = diagnosticReferenceOccurrences;
        WarningReferenceOccurrences = warningReferenceOccurrences;
    }

    public int CandidateOrdinal { get; }
    public int? ConfigurationIndex { get; }
    public string EvidenceKey { get; }
    public WindowSensitivityNumericalOperationKind Operation { get; }
    public WindowSensitivityNumericalOperationStatus Status { get; }
    public bool AdapterInvoked { get; }
    public int TensorSpaceOperationReservations { get; }
    public int? TensorSpaceOperationAttemptsObserved { get; }
    public int DiagnosticReferenceOccurrences { get; }
    public int WarningReferenceOccurrences { get; }
}

public sealed record WindowSensitivityExecutionResourcePolicy
{
    public const int HardMaximumConfigurationAttempts = 4_096;
    public const int HardMaximumC01MatchedRmsOperations = 3_840;
    public const int HardMaximumAdapterInvocations = 50_768;
    public const int HardMaximumTensorSpaceOperations = 71_248;
    public const long HardMaximumRetainedSeriesValues = 4_244_480;
    public const long HardMaximumReconstructedPreparationEntries = 1_071_360;
    public const int HardMaximumComparisonRecords = 12_288;
    public const long HardMaximumComparisonPoints = 5_000_000;
    public const long HardMaximumC01MatchedPoints = 2_383_872;
    public const long HardMaximumC03PairSpecificPoints = 1_281_024;
    public const long HardMaximumC03PrimaryPoints = 764_928;
    public const int HardMaximumAggregateRecords = 1_872;
    public const long HardMaximumAggregateOriginSlots = 479_232;
    public const long HardMaximumDiagnosticReferences = 100_000;
    public const long HardMaximumWarningReferences = 1_000_000;
    public const long HardMaximumAuthoritativePreflightRevalidationEntries = 1_071_360;
    public const long HardMaximumFittingSnapshotDecimalValues = 266_496;
    public const long HardMaximumWarmupDecimalValues = 5_376;
    public const long HardMaximumRetainedOriginalSeriesValues = 1_071_360;
    public const long HardMaximumRealizedSupportRecords = 22_528;
    public const long HardMaximumRealizedSupportPointRecords = 3_734_784;
    public const long HardMaximumRealizedSupportOperandOccurrences = 12_609_536;
    public const long HardMaximumSourceMappingReferenceOccurrences = 173_523_200;
    public const long HardMaximumMetricRecords = 147_280;
    public const long HardMaximumComparisonMetricRecords = 79_872;
    public const int HardMaximumPeakC01RmsScratchEntries = 1_196;
    public long MaximumAuthoritativePreflightRevalidationEntries => HardMaximumAuthoritativePreflightRevalidationEntries;
    public long MaximumFittingSnapshotDecimalValues => HardMaximumFittingSnapshotDecimalValues;
    public long MaximumWarmupDecimalValues => HardMaximumWarmupDecimalValues;
    public long MaximumRetainedOriginalSeriesValues => HardMaximumRetainedOriginalSeriesValues;
    public long MaximumRealizedSupportRecords => HardMaximumRealizedSupportRecords;
    public long MaximumRealizedSupportPointRecords => HardMaximumRealizedSupportPointRecords;
    public long MaximumRealizedSupportOperandOccurrences => HardMaximumRealizedSupportOperandOccurrences;
    public long MaximumSourceMappingReferenceOccurrences => HardMaximumSourceMappingReferenceOccurrences;
    public long MaximumMetricRecords => HardMaximumMetricRecords;
    public long MaximumComparisonMetricRecords => HardMaximumComparisonMetricRecords;
    public long MaximumC02MetricRecords => 43_008;
    public long MaximumC02ScalarValueOccurrences => 129_024;
    public long MaximumScalarValueOccurrences => 708_080;
    public long MaximumC03ComparisonOperandOccurrences => 7_127_040;
    public long MaximumC03PrimaryPairOperandOccurrences => 2_660_352;
    public long MaximumC03MeanRecords => 24_576;
    public long MaximumLocalTransformationContextIdentityCalculations => 7_127_040;
    public long MaximumC01RmsScratchValueOccurrences => 2_383_872;
    public int MaximumC01MatchedRmsOperations { get; }
    public int MaximumPeakTemporarySupportIndexOperandEntries => 12_375;
    public int MaximumPeakC01RmsScratchValues => 598;
    public int MaximumPeakC01RmsScratchEntries => HardMaximumPeakC01RmsScratchEntries;
    public int MaximumPeakC01DirectionScratchEntries => 1_209;
    public int MaximumPeakC03MeanScratchValues => 126;
    public int MaximumPeakAggregateScratchEntries => 512;
    public int MaximumIdentityEncodingBufferBytes => 4_096;

    public WindowSensitivityExecutionResourcePolicy(
        int maximumConfigurationAttempts = HardMaximumConfigurationAttempts,
        int maximumAdapterInvocations = HardMaximumAdapterInvocations,
        int maximumTensorSpaceOperations = HardMaximumTensorSpaceOperations,
        long maximumRetainedSeriesValues = HardMaximumRetainedSeriesValues,
        long maximumReconstructedPreparationEntries = HardMaximumReconstructedPreparationEntries,
        int maximumComparisonRecords = HardMaximumComparisonRecords,
        long maximumComparisonPoints = HardMaximumComparisonPoints,
        long maximumC01MatchedPoints = HardMaximumC01MatchedPoints,
        long maximumC03PairSpecificPoints = HardMaximumC03PairSpecificPoints,
        long maximumC03PrimaryPoints = HardMaximumC03PrimaryPoints,
        int maximumAggregateRecords = HardMaximumAggregateRecords,
        long maximumAggregateOriginSlots = HardMaximumAggregateOriginSlots,
        long maximumDiagnosticReferences = HardMaximumDiagnosticReferences,
        long maximumWarningReferences = HardMaximumWarningReferences,
        int maximumC01MatchedRmsOperations = HardMaximumC01MatchedRmsOperations)
    {
        Validate(maximumConfigurationAttempts, 0, HardMaximumConfigurationAttempts, nameof(maximumConfigurationAttempts));
        Validate(maximumAdapterInvocations, 0, HardMaximumAdapterInvocations, nameof(maximumAdapterInvocations));
        Validate(maximumTensorSpaceOperations, 0, HardMaximumTensorSpaceOperations, nameof(maximumTensorSpaceOperations));
        Validate(maximumRetainedSeriesValues, 0, HardMaximumRetainedSeriesValues, nameof(maximumRetainedSeriesValues));
        Validate(maximumReconstructedPreparationEntries, 0, HardMaximumReconstructedPreparationEntries, nameof(maximumReconstructedPreparationEntries));
        Validate(maximumComparisonRecords, 0, HardMaximumComparisonRecords, nameof(maximumComparisonRecords));
        Validate(maximumComparisonPoints, 0, HardMaximumComparisonPoints, nameof(maximumComparisonPoints));
        Validate(maximumC01MatchedPoints, 0, HardMaximumC01MatchedPoints, nameof(maximumC01MatchedPoints));
        Validate(maximumC03PairSpecificPoints, 0, HardMaximumC03PairSpecificPoints, nameof(maximumC03PairSpecificPoints));
        Validate(maximumC03PrimaryPoints, 0, HardMaximumC03PrimaryPoints, nameof(maximumC03PrimaryPoints));
        Validate(maximumAggregateRecords, 0, HardMaximumAggregateRecords, nameof(maximumAggregateRecords));
        Validate(maximumAggregateOriginSlots, 0, HardMaximumAggregateOriginSlots, nameof(maximumAggregateOriginSlots));
        Validate(maximumDiagnosticReferences, 0, HardMaximumDiagnosticReferences, nameof(maximumDiagnosticReferences));
        Validate(maximumWarningReferences, 0, HardMaximumWarningReferences, nameof(maximumWarningReferences));
        Validate(maximumC01MatchedRmsOperations, 0, HardMaximumC01MatchedRmsOperations, nameof(maximumC01MatchedRmsOperations));
        MaximumConfigurationAttempts = maximumConfigurationAttempts;
        MaximumAdapterInvocations = maximumAdapterInvocations;
        MaximumTensorSpaceOperations = maximumTensorSpaceOperations;
        MaximumRetainedSeriesValues = maximumRetainedSeriesValues;
        MaximumReconstructedPreparationEntries = maximumReconstructedPreparationEntries;
        MaximumComparisonRecords = maximumComparisonRecords;
        MaximumComparisonPoints = maximumComparisonPoints;
        MaximumC01MatchedPoints = maximumC01MatchedPoints;
        MaximumC03PairSpecificPoints = maximumC03PairSpecificPoints;
        MaximumC03PrimaryPoints = maximumC03PrimaryPoints;
        MaximumAggregateRecords = maximumAggregateRecords;
        MaximumAggregateOriginSlots = maximumAggregateOriginSlots;
        MaximumDiagnosticReferences = maximumDiagnosticReferences;
        MaximumWarningReferences = maximumWarningReferences;
        MaximumC01MatchedRmsOperations = maximumC01MatchedRmsOperations;
    }

    public static WindowSensitivityExecutionResourcePolicy Default { get; } = new();
    public int MaximumConfigurationAttempts { get; }
    public int MaximumAdapterInvocations { get; }
    public int MaximumTensorSpaceOperations { get; }
    public long MaximumRetainedSeriesValues { get; }
    public long MaximumReconstructedPreparationEntries { get; }
    public int MaximumComparisonRecords { get; }
    public long MaximumComparisonPoints { get; }
    public long MaximumC01MatchedPoints { get; }
    public long MaximumC03PairSpecificPoints { get; }
    public long MaximumC03PrimaryPoints { get; }
    public int MaximumAggregateRecords { get; }
    public long MaximumAggregateOriginSlots { get; }
    public long MaximumDiagnosticReferences { get; }
    public long MaximumWarningReferences { get; }

    public bool IsNoGreaterThan(WindowSensitivityExecutionResourcePolicy limit) =>
        MaximumConfigurationAttempts <= limit.MaximumConfigurationAttempts
        && MaximumAdapterInvocations <= limit.MaximumAdapterInvocations
        && MaximumTensorSpaceOperations <= limit.MaximumTensorSpaceOperations
        && MaximumRetainedSeriesValues <= limit.MaximumRetainedSeriesValues
        && MaximumReconstructedPreparationEntries <= limit.MaximumReconstructedPreparationEntries
        && MaximumComparisonRecords <= limit.MaximumComparisonRecords
        && MaximumComparisonPoints <= limit.MaximumComparisonPoints
        && MaximumC01MatchedPoints <= limit.MaximumC01MatchedPoints
        && MaximumC03PairSpecificPoints <= limit.MaximumC03PairSpecificPoints
        && MaximumC03PrimaryPoints <= limit.MaximumC03PrimaryPoints
        && MaximumAggregateRecords <= limit.MaximumAggregateRecords
        && MaximumAggregateOriginSlots <= limit.MaximumAggregateOriginSlots
        && MaximumDiagnosticReferences <= limit.MaximumDiagnosticReferences
        && MaximumWarningReferences <= limit.MaximumWarningReferences
        && MaximumC01MatchedRmsOperations <= limit.MaximumC01MatchedRmsOperations;

    private static void Validate(int value, int minimum, int maximum, string name)
    {
        if (value < minimum || value > maximum) throw new ArgumentOutOfRangeException(name);
    }

    private static void Validate(long value, long minimum, long maximum, string name)
    {
        if (value < minimum || value > maximum) throw new ArgumentOutOfRangeException(name);
    }
}

public sealed record WindowSensitivityExecutionRetentionCounts(
    long CandidateRecords,
    long ConfigurationRecords,
    long AttemptedConfigurations,
    long AdapterInvocations,
    long TensorSpaceOperationsReserved,
    long C01MatchedRmsOperations,
    long ReconstructedPreparationEntries,
    long RetainedSeriesValues,
    long ComparisonRecords,
    long ComparisonPoints,
    long C01MatchedPoints,
    long C03PairSpecificPoints,
    long C03PrimaryPoints,
    long AggregateRecords,
    long AggregateOriginSlots,
    long DiagnosticReferences)
{
    public long WarningReferences { get; init; }
    public long AuthoritativePreflightRevalidationEntries { get; init; }
    public long AuthoritativePreflightSupportIndexOperandOccurrences { get; init; }
    public long AuthoritativePreflightPeakSupportIndexOperandEntries { get; init; }
    public long FittingSnapshotDecimalValues { get; init; }
    public long WarmupDecimalValues { get; init; }
    public long RetainedOriginalSeriesValues { get; init; }
    public long PrincipalSeriesValues { get; init; }
    public long RealizedSupportRecords { get; init; }
    public long RealizedSupportPointRecords { get; init; }
    public long RealizedSupportOperandOccurrences { get; init; }
    public long SourceMappingReferenceOccurrences { get; init; }
    public long MetricRecords { get; init; }
    public long ComparisonMetricRecords { get; init; }
    public long C02MetricRecords { get; init; }
    public long C02ScalarValueOccurrences { get; init; }
    public long ScalarValueOccurrences { get; init; }
    public long C03ComparisonOperandOccurrences { get; init; }
    public long C03PrimaryPairOperandOccurrences { get; init; }
    public long C03SupplementaryMeanRecords { get; init; }
    public long C03PrimaryMeanRecords { get; init; }
    public long LocalTransformationContextIdentityCalculations { get; init; }
    public long C01RmsScratchValueOccurrences { get; init; }
    public long NumericalDiagnosticReferences { get; init; }
    public long NumericalWarningReferences { get; init; }
    public long PeakTemporarySupportIndexOperandEntries { get; init; }
    public long PeakC01RmsScratchValues { get; init; }
    public long PeakC01RmsScratchEntries { get; init; }
    public long PeakC01DirectionScratchEntries { get; init; }
    public long PeakC03MeanScratchValues { get; init; }
    public long PeakAggregateScratchEntries { get; init; }
    public long IdentityEncodingBufferBytes { get; init; }
    public long? TensorSpaceOperationAttemptsObserved { get; init; }
}

public sealed class WindowSensitivityCellExecution
{
    internal WindowSensitivityCellExecution(
        WindowSensitivityConfigurationPreflight preflight,
        WindowSensitivityCellExecutionStatus status,
        SignalTransformationResult? transformation,
        DescriptiveMetricOperationResult? signalMetrics,
        DescriptiveMetricOperationResult? residualMetrics,
        DescriptiveMetricOperationResult? firstDifferenceMetrics,
        DescriptiveMetricOperationResult? secondDifferenceMetrics,
        string? failureCode,
        IEnumerable<string> diagnosticCodes,
        IEnumerable<string>? warningCodes = null)
    {
        ArgumentNullException.ThrowIfNull(preflight);
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        ImmutableArray<string> diagnostics = MaterializeCodes(diagnosticCodes, 64);
        ImmutableArray<string> warnings = MaterializeCodes(warningCodes ?? [], 64);
        bool succeeded = status == WindowSensitivityCellExecutionStatus.Succeeded;
        if (succeeded != (transformation is not null && signalMetrics?.Succeeded == true && residualMetrics?.Succeeded == true
            && firstDifferenceMetrics?.Succeeded == true && secondDifferenceMetrics?.Succeeded == true)
            || (status == WindowSensitivityCellExecutionStatus.Failed) != (failureCode is not null)
            || (preflight.EligibilityStatus == WindowSensitivityEligibilityStatus.Excluded
                ? status != WindowSensitivityCellExecutionStatus.NotAttemptedPreflightExcluded
                : status == WindowSensitivityCellExecutionStatus.NotAttemptedPreflightExcluded)
            || (succeeded && (!ReferenceEquals(signalMetrics!.SourceTransformationResult, transformation)
                || !ReferenceEquals(residualMetrics!.SourceTransformationResult, transformation)
                || !ReferenceEquals(firstDifferenceMetrics!.SourceTransformationResult, transformation)
                || !ReferenceEquals(secondDifferenceMetrics!.SourceTransformationResult, transformation)))
            || (!succeeded && (transformation is not null || signalMetrics is not null || residualMetrics is not null
                || firstDifferenceMetrics is not null || secondDifferenceMetrics is not null)))
        {
            throw new ArgumentException("Window-sensitivity cell execution status and numerical evidence disagree.");
        }

        Preflight = preflight;
        Status = status;
        Transformation = transformation;
        SignalMetrics = signalMetrics;
        ResidualMetrics = residualMetrics;
        FirstDifferenceMetrics = firstDifferenceMetrics;
        SecondDifferenceMetrics = secondDifferenceMetrics;
        FailureCode = failureCode;
        DiagnosticCodes = diagnostics;
        WarningCodes = warnings;
    }

    public WindowSensitivityConfigurationPreflight Preflight { get; }
    public WindowSensitivityCellExecutionStatus Status { get; }
    public bool Succeeded => Status == WindowSensitivityCellExecutionStatus.Succeeded;
    public SignalTransformationResult? Transformation { get; }
    public DescriptiveMetricOperationResult? SignalMetrics { get; }
    public DescriptiveMetricOperationResult? ResidualMetrics { get; }
    public DescriptiveMetricOperationResult? FirstDifferenceMetrics { get; }
    public DescriptiveMetricOperationResult? SecondDifferenceMetrics { get; }
    public string? FailureCode { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    public ImmutableArray<string> WarningCodes { get; }

    public ImmutableArray<DescriptiveMetricValue> ScalarMetrics => Succeeded
        ? SignalMetrics!.Metrics.AddRange(ResidualMetrics!.Metrics).AddRange(FirstDifferenceMetrics!.Metrics.Where(metric => metric.SeriesResult is null)).AddRange(SecondDifferenceMetrics!.Metrics.Where(metric => metric.SeriesResult is null))
        : [];

    public ImmutableArray<DescriptiveSeriesResult> DifferenceSeries => Succeeded
        ? [FirstDifferenceMetrics!.Series!, SecondDifferenceMetrics!.Series!]
        : [];

    private static ImmutableArray<string> MaterializeCodes(IEnumerable<string> source, long max)
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<string>.Builder builder = ImmutableArray.CreateBuilder<string>();
        foreach (string code in source)
        {
            if (builder.Count >= max) throw new ArgumentException("Diagnostic code inventory exceeds its limit.", nameof(source));
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            if (!builder.Contains(code)) builder.Add(code);
        }
        return builder.ToImmutable();
    }
}

public sealed class WindowSensitivityRealizedOperand
{
    internal WindowSensitivityRealizedOperand(
        WindowExpectedSupportOperand expected,
        int localIndex,
        double value)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        Expected = expected;
        LocalIndex = localIndex;
        Value = value;
    }
    public WindowExpectedSupportOperand Expected { get; }
    public int LocalIndex { get; }
    public double Value { get; }
}

public sealed class WindowSensitivityRealizedSupportPoint
{
    internal WindowSensitivityRealizedSupportPoint(
        string authoritativeKey,
        IEnumerable<WindowSensitivityRealizedOperand> operands,
        IEnumerable<WindowSensitivityRealizedConfigurationValue> evaluatedValues)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authoritativeKey);
        ArgumentNullException.ThrowIfNull(operands);
        ArgumentNullException.ThrowIfNull(evaluatedValues);
        ImmutableArray<WindowSensitivityRealizedOperand>.Builder builder = ImmutableArray.CreateBuilder<WindowSensitivityRealizedOperand>();
        foreach (WindowSensitivityRealizedOperand operand in operands)
        {
            if (builder.Count >= 48) throw new ArgumentException("Realized support point exceeds its bounded operand inventory.", nameof(operands));
            ArgumentNullException.ThrowIfNull(operand);
            builder.Add(operand);
        }
        if (builder.Count == 0) throw new ArgumentException("Realized support points require operands.", nameof(operands));
        ImmutableArray<WindowSensitivityRealizedConfigurationValue> evaluations = evaluatedValues.ToImmutableArray();
        if (evaluations.IsEmpty || evaluations.Length > 16
            || evaluations.Select(item => item.ConfigurationIndex).Distinct().Count() != evaluations.Length)
            throw new ArgumentException("Realized support points require unique evaluated values for each required configuration.", nameof(evaluatedValues));
        AuthoritativeKey = authoritativeKey;
        Operands = builder.ToImmutable();
        EvaluatedValues = evaluations;
    }
    public string AuthoritativeKey { get; }
    public ImmutableArray<WindowSensitivityRealizedOperand> Operands { get; }
    public ImmutableArray<WindowSensitivityRealizedConfigurationValue> EvaluatedValues { get; }
    public double ValueFor(int configurationIndex) => EvaluatedValues.Single(value => value.ConfigurationIndex == configurationIndex).Value;
}

public sealed record WindowSensitivityRealizedConfigurationValue(int ConfigurationIndex, int ResultSeriesLocalIndex, double Value);

public sealed class WindowSensitivityRealizedSupport
{
    internal WindowSensitivityRealizedSupport(
        WindowExpectedComparisonSupport expected,
        WindowSensitivityRealizedSupportState state,
        IEnumerable<WindowSensitivityRealizedSupportPoint> points,
        string? unavailableReasonCode,
        string identity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        ArgumentNullException.ThrowIfNull(points);
        ImmutableArray<WindowSensitivityRealizedSupportPoint>.Builder builder = ImmutableArray.CreateBuilder<WindowSensitivityRealizedSupportPoint>();
        string? previous = null;
        foreach (WindowSensitivityRealizedSupportPoint point in points)
        {
            if (builder.Count >= WindowSensitivityResourcePolicy.HardMaximumExpandingFittingObservations) throw new ArgumentException("Realized support exceeds its fixed bound.", nameof(points));
            ArgumentNullException.ThrowIfNull(point);
            if (previous is not null && StringComparer.Ordinal.Compare(previous, point.AuthoritativeKey) >= 0) throw new ArgumentException("Realized support keys must be unique and canonical.", nameof(points));
            builder.Add(point);
            previous = point.AuthoritativeKey;
        }
        ImmutableArray<WindowSensitivityRealizedSupportPoint> immutable = builder.ToImmutable();
        if ((state is WindowSensitivityRealizedSupportState.UnavailableDueToExpectedSupport or WindowSensitivityRealizedSupportState.UnavailableDueToConfigurationFailure)
                ? string.IsNullOrWhiteSpace(unavailableReasonCode) || !immutable.IsEmpty
                : unavailableReasonCode is not null || ((state == WindowSensitivityRealizedSupportState.DefinedEmpty) != immutable.IsEmpty)
            || !StringComparer.Ordinal.Equals(identity, WindowSensitivityExecutionIdentity.CalculateRealizedSupportIdentity(expected, state, unavailableReasonCode, immutable, cancellationToken)))
        {
            throw new ArgumentException("Realized support state, identity, and keys disagree.");
        }
        Expected = expected;
        State = state;
        Points = immutable;
        UnavailableReasonCode = unavailableReasonCode;
        Identity = identity;
    }
    public WindowExpectedComparisonSupport Expected { get; }
    public WindowSensitivityRealizedSupportState State { get; }
    public ImmutableArray<WindowSensitivityRealizedSupportPoint> Points { get; }
    public string? UnavailableReasonCode { get; }
    public string Identity { get; }
}

public sealed class WindowSensitivityPopulationExecution
{
    internal WindowSensitivityPopulationExecution(WindowPopulationEligibility eligibility, WindowSensitivityPopulationExecutionState state)
    {
        ArgumentNullException.ThrowIfNull(eligibility);
        if (!Enum.IsDefined(state)
            || (eligibility.Eligible ? state == WindowSensitivityPopulationExecutionState.Ineligible : state != WindowSensitivityPopulationExecutionState.Ineligible))
        {
            throw new ArgumentException("Population execution state contradicts preflight eligibility.");
        }
        Eligibility = eligibility;
        State = state;
        RealizedPopulationIdentity = WindowSensitivityExecutionIdentity.CalculateRealizedPopulationIdentity(
            eligibility.PopulationIdentity,
            eligibility.PopulationKey,
            eligibility.Eligible,
            state);
    }
    public WindowPopulationEligibility Eligibility { get; }
    public WindowSensitivityPopulationExecutionState State { get; }
    public bool RealizedMember => State == WindowSensitivityPopulationExecutionState.Succeeded;
    public string RealizedPopulationIdentity { get; }
}

public sealed record WindowSensitivityComparisonMetric
{
    internal WindowSensitivityComparisonMetric(
        string identifier,
        WindowSensitivityMetricState state,
        double? value,
        int expectedCount,
        int realizedCount,
        string unit,
        string? reasonCode,
        int? numerator = null,
        int? denominator = null,
        ImmutableArray<int> directionContingencyCounts = default,
        EffectiveDescriptiveNumericContext? numericContext = null,
        ImmutableArray<DescriptiveNumericalDiagnostic> numericalDiagnostics = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        if (!Enum.IsDefined(state) || expectedCount < 0 || realizedCount < 0 || realizedCount > expectedCount
            || (state == WindowSensitivityMetricState.Available) != value.HasValue
            || (value.HasValue && !double.IsFinite(value.Value))
            || (state is WindowSensitivityMetricState.MathematicallyUndefined or WindowSensitivityMetricState.Unavailable or WindowSensitivityMetricState.CalculationFailure)
                != !string.IsNullOrWhiteSpace(reasonCode)
            || (numerator.HasValue != denominator.HasValue)
            || (numerator.HasValue && (numerator.Value < 0 || denominator!.Value < 0 || numerator.Value > denominator.Value))
            || (!directionContingencyCounts.IsDefault && directionContingencyCounts.Length != 9)
            || (!numericalDiagnostics.IsDefault && numericalDiagnostics.Length > 64))
        {
            throw new ArgumentException("Comparison metric state and support evidence disagree.");
        }
        Identifier = identifier.Trim();
        State = state;
        Value = value;
        ExpectedCount = expectedCount;
        RealizedCount = realizedCount;
        Unit = unit.Trim();
        ReasonCode = reasonCode;
        Numerator = numerator;
        Denominator = denominator;
        DirectionContingencyCounts = directionContingencyCounts.IsDefault ? [] : directionContingencyCounts;
        NumericContext = numericContext;
        NumericalDiagnostics = numericalDiagnostics.IsDefault ? [] : numericalDiagnostics;
    }
    public string Identifier { get; }
    public WindowSensitivityMetricState State { get; }
    public double? Value { get; }
    public int ExpectedCount { get; }
    public int RealizedCount { get; }
    public string Unit { get; }
    public string? ReasonCode { get; }
    public int? Numerator { get; }
    public int? Denominator { get; }
    public ImmutableArray<int> DirectionContingencyCounts { get; }
    public EffectiveDescriptiveNumericContext? NumericContext { get; }
    public ImmutableArray<DescriptiveNumericalDiagnostic> NumericalDiagnostics { get; }
}

public sealed class WindowSensitivityC01Comparison
{
    internal WindowSensitivityC01Comparison(string populationKey, string windowIdentifier, string transformedIdentifier, IEnumerable<WindowSensitivityRealizedSupport> supports, IEnumerable<WindowSensitivityComparisonMetric> metrics)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(windowIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(transformedIdentifier);
        Supports = Materialize(supports, 3);
        Metrics = Materialize(metrics, 4);
        if (Supports.Length != 3 || Metrics.Length != 4) throw new ArgumentException("C01 requires three support domains and four metrics.");
        PopulationKey = populationKey;
        WindowIdentifier = windowIdentifier;
        TransformedIdentifier = transformedIdentifier;
    }
    public string PopulationKey { get; }
    public string WindowIdentifier { get; }
    public string TransformedIdentifier { get; }
    public ImmutableArray<WindowSensitivityRealizedSupport> Supports { get; }
    public ImmutableArray<WindowSensitivityComparisonMetric> Metrics { get; }
    private static ImmutableArray<T> Materialize<T>(IEnumerable<T> source, int count) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<T>.Builder builder = ImmutableArray.CreateBuilder<T>();
        foreach (T item in source) { if (builder.Count >= count) throw new ArgumentException("Inventory exceeds its fixed size.", nameof(source)); builder.Add(item ?? throw new ArgumentException("Inventory contains null.", nameof(source))); }
        return builder.ToImmutable();
    }
}

public sealed record WindowSensitivityFullWindowMetric
{
    internal WindowSensitivityFullWindowMetric(string metricIdentifier, string unit, WindowSensitivityMetricState referenceState, double? referenceValue, string? referenceReason, WindowSensitivityMetricState comparisonState, double? comparisonValue, string? comparisonReason, WindowSensitivityMetricState differenceState, double? signedDifference, string? differenceReason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metricIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        Validate(referenceState, referenceValue, referenceReason);
        Validate(comparisonState, comparisonValue, comparisonReason);
        Validate(differenceState, signedDifference, differenceReason);
        MetricIdentifier = metricIdentifier;
        Unit = unit;
        ReferenceState = referenceState;
        ReferenceValue = referenceValue;
        ReferenceReason = referenceReason;
        ComparisonState = comparisonState;
        ComparisonValue = comparisonValue;
        ComparisonReason = comparisonReason;
        DifferenceState = differenceState;
        SignedDifference = signedDifference;
        DifferenceReason = differenceReason;
    }
    public string MetricIdentifier { get; }
    public string Unit { get; }
    public WindowSensitivityMetricState ReferenceState { get; }
    public double? ReferenceValue { get; }
    public string? ReferenceReason { get; }
    public WindowSensitivityMetricState ComparisonState { get; }
    public double? ComparisonValue { get; }
    public string? ComparisonReason { get; }
    public WindowSensitivityMetricState DifferenceState { get; }
    public double? SignedDifference { get; }
    public string? DifferenceReason { get; }
    private static void Validate(WindowSensitivityMetricState state, double? value, string? reason)
    {
        if (!Enum.IsDefined(state) || (state == WindowSensitivityMetricState.Available) != value.HasValue || (value.HasValue && !double.IsFinite(value.Value))
            || (state == WindowSensitivityMetricState.Available ? reason is not null : string.IsNullOrWhiteSpace(reason)))
            throw new ArgumentException("Full-window metric state and value disagree.");
    }
}

public sealed class WindowSensitivityC02Comparison
{
    internal WindowSensitivityC02Comparison(
        string populationKey,
        string alternateWindow,
        string transformation,
        string? referenceFittingSupportIdentity,
        string? comparisonFittingSupportIdentity,
        int referenceOutputLength,
        int comparisonOutputLength,
        DateOnly? referenceFittingStart,
        DateOnly? comparisonFittingStart,
        IEnumerable<WindowSensitivityFullWindowMetric> metrics)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        Metrics = Materialize(metrics, 14);
        if (Metrics.Length != 14) throw new ArgumentException("C02 requires all fourteen scalar metrics.", nameof(metrics));
        PopulationKey = populationKey;
        AlternateWindow = alternateWindow;
        Transformation = transformation;
        ReferenceFittingSupportIdentity = referenceFittingSupportIdentity;
        ComparisonFittingSupportIdentity = comparisonFittingSupportIdentity;
        ReferenceOutputLength = referenceOutputLength;
        ComparisonOutputLength = comparisonOutputLength;
        ReferenceFittingStart = referenceFittingStart;
        ComparisonFittingStart = comparisonFittingStart;
    }
    public string PopulationKey { get; }
    public string AlternateWindow { get; }
    public string Transformation { get; }
    public string? ReferenceFittingSupportIdentity { get; }
    public string? ComparisonFittingSupportIdentity { get; }
    public int ReferenceOutputLength { get; }
    public int ComparisonOutputLength { get; }
    public DateOnly? ReferenceFittingStart { get; }
    public DateOnly? ComparisonFittingStart { get; }
    public ImmutableArray<WindowSensitivityFullWindowMetric> Metrics { get; }
    private static ImmutableArray<T> Materialize<T>(IEnumerable<T> source, int maximum) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<T>.Builder builder = ImmutableArray.CreateBuilder<T>();
        foreach (T item in source) { if (builder.Count >= maximum) throw new ArgumentException("Inventory exceeds its fixed size.", nameof(source)); builder.Add(item ?? throw new ArgumentException("Inventory contains null.", nameof(source))); }
        return builder.ToImmutable();
    }
}

public sealed record WindowSensitivityComparisonOperand(
    int ConfigurationIndex,
    int ResultSeriesLocalIndex,
    int TransformedOperandLocalIndex,
    int FittingRelativeCoordinate,
    double EvaluationCoordinate,
    int AvailabilityCoordinate,
    ObservationCoordinateMapping SourceMapping,
    double TransformedOperandValue);

public sealed class WindowSensitivityC03Point
{
    internal WindowSensitivityC03Point(
        string authoritativeKey,
        WindowSensitivityRealizedSupport supportEvidence,
        IEnumerable<WindowSensitivityComparisonOperand> orderedOperands,
        int leftConfigurationIndex,
        int rightConfigurationIndex,
        double leftValue,
        double rightValue,
        IEnumerable<string?> leftOutputContextIdentities,
        IEnumerable<string?> rightOutputContextIdentities,
        WindowSensitivityPredicateState numericalAgreement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authoritativeKey);
        ArgumentNullException.ThrowIfNull(supportEvidence);
        ArgumentNullException.ThrowIfNull(orderedOperands);
        OrderedOperands = orderedOperands.ToImmutableArray();
        LeftOutputContextIdentities = leftOutputContextIdentities.ToImmutableArray();
        RightOutputContextIdentities = rightOutputContextIdentities.ToImmutableArray();
        int stencilWidth = supportEvidence.Expected.Domain switch
        {
            WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
            WindowSupportDomain.FirstDifferences => 2,
            WindowSupportDomain.SecondDifferences => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(supportEvidence)),
        };
        WindowSensitivityRealizedSupportPoint? supportPoint = supportEvidence.Points
            .FirstOrDefault(point => StringComparer.Ordinal.Equals(point.AuthoritativeKey, authoritativeKey));
        WindowSensitivityComparisonOperand[] expectedOperands = supportPoint is null
            ? []
            : [.. SelectConfigurationOperands(supportPoint, leftConfigurationIndex), .. SelectConfigurationOperands(supportPoint, rightConfigurationIndex)];
        if (supportPoint is null || OrderedOperands.Length != stencilWidth * 2
            || !OrderedOperands.SequenceEqual(expectedOperands)
            || supportEvidence.Expected.Role is not (WindowExpectedSupportRole.C03Pair or WindowExpectedSupportRole.Complete16Matrix)
            || LeftOutputContextIdentities.IsEmpty || LeftOutputContextIdentities.Length > 3
            || RightOutputContextIdentities.Length != LeftOutputContextIdentities.Length
            || !Enum.IsDefined(numericalAgreement)
            || !double.IsFinite(leftValue) || !double.IsFinite(rightValue))
            throw new ArgumentException("C03 points require the ordered source operands for both selected configurations.", nameof(orderedOperands));
        AuthoritativeKey = authoritativeKey;
        SupportEvidence = supportEvidence;
        LeftConfigurationIndex = leftConfigurationIndex;
        RightConfigurationIndex = rightConfigurationIndex;
        LeftValue = leftValue;
        RightValue = rightValue;
        SignedDifference = CheckedSubtract(LeftValue, RightValue);
        AuthoritativeEndpointMatch = WindowSensitivityPredicateState.EstablishedTrue;
        CompleteOrderedStencilMatch = WindowSensitivityPredicateState.EstablishedTrue;
        LocalTransformationContextMatch = LeftOutputContextIdentities.Any(identity => identity is null)
            || RightOutputContextIdentities.Any(identity => identity is null)
                ? WindowSensitivityPredicateState.Unestablished
                : LeftOutputContextIdentities.SequenceEqual(RightOutputContextIdentities, StringComparer.Ordinal)
                    ? WindowSensitivityPredicateState.EstablishedTrue
                    : WindowSensitivityPredicateState.EstablishedFalse;
        NumericalAgreement = numericalAgreement;
        UnexpectedExactAgreementViolation = LocalTransformationContextMatch == WindowSensitivityPredicateState.EstablishedTrue
            && NumericalAgreement != WindowSensitivityPredicateState.EstablishedTrue;
    }
    public string AuthoritativeKey { get; }
    public WindowSensitivityRealizedSupport SupportEvidence { get; }
    public ImmutableArray<WindowSensitivityComparisonOperand> OrderedOperands { get; }
    public int LeftConfigurationIndex { get; }
    public int RightConfigurationIndex { get; }
    public double LeftValue { get; }
    public double RightValue { get; }
    public double SignedDifference { get; }
    public ImmutableArray<string?> LeftOutputContextIdentities { get; }
    public ImmutableArray<string?> RightOutputContextIdentities { get; }
    public WindowSensitivityPredicateState AuthoritativeEndpointMatch { get; }
    public WindowSensitivityPredicateState CompleteOrderedStencilMatch { get; }
    public WindowSensitivityPredicateState LocalTransformationContextMatch { get; }
    public WindowSensitivityPredicateState NumericalAgreement { get; }
    public bool UnexpectedExactAgreementViolation { get; }
    internal static double CheckedSubtract(double left, double right)
    {
        double difference = left - right;
        if (!double.IsFinite(difference)) throw new ArithmeticException("Pointwise signed difference is non-finite.");
        return difference;
    }

    private static IEnumerable<WindowSensitivityComparisonOperand> SelectConfigurationOperands(
        WindowSensitivityRealizedSupportPoint point,
        int configurationIndex) => point.Operands
        .Where(operand => operand.Expected.ConfigurationIndex == configurationIndex)
        .Select(operand => new WindowSensitivityComparisonOperand(
            operand.Expected.ConfigurationIndex,
            operand.Expected.ExpectedResultSeriesLocalIndex,
            operand.Expected.TransformedValueOperandLocalIndex,
            operand.Expected.FittingRelativeCoordinate,
            (double)operand.Expected.ExpectedNumericalEvaluationCoordinate,
            operand.Expected.ExpectedAvailabilityCoordinate,
            operand.Expected.SourceMapping,
            operand.Value));
}

public sealed class WindowSensitivityC03DomainSummary
{
    internal WindowSensitivityC03DomainSummary(WindowSensitivityRealizedSupport supportEvidence, WindowSensitivityComparisonMetric metric, IEnumerable<WindowSensitivityC03Point> points)
    {
        ArgumentNullException.ThrowIfNull(supportEvidence);
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(points);
        Points = points.ToImmutableArray();
        if (Points.Length > supportEvidence.Expected.OrderedKeys.Length
            || Points.Length > WindowSensitivityResourcePolicy.HardMaximumExpandingFittingObservations
            || Points.Any(point => !ReferenceEquals(point.SupportEvidence, supportEvidence)))
            throw new ArgumentOutOfRangeException(nameof(points));
        SupportEvidence = supportEvidence;
        Domain = supportEvidence.Expected.Domain;
        ExpectedIdentity = supportEvidence.Expected.ExpectedSupportIdentity;
        RealizedIdentity = supportEvidence.Identity;
        ExpectedCount = supportEvidence.Expected.OrderedKeys.Length;
        Metric = metric;
    }
    public WindowSensitivityRealizedSupport SupportEvidence { get; }
    public WindowSupportDomain Domain { get; }
    public string ExpectedIdentity { get; }
    public string RealizedIdentity { get; }
    public int ExpectedCount { get; }
    public int RealizedCount => Points.Length;
    public WindowSensitivityComparisonMetric Metric { get; }
    public ImmutableArray<WindowSensitivityC03Point> Points { get; }
}

public sealed class WindowSensitivityC03Comparison
{
    internal WindowSensitivityC03Comparison(string populationKey, string alternateWindow, string transformation, bool primary, IEnumerable<WindowSensitivityC03DomainSummary> domains)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        ArgumentNullException.ThrowIfNull(domains);
        Domains = domains.ToImmutableArray();
        if (Domains.Length != 4 || !Domains.Select(domain => domain.Domain).SequenceEqual(Enum.GetValues<WindowSupportDomain>()))
            throw new ArgumentException("C03 requires the four canonical support domains.", nameof(domains));
        PopulationKey = populationKey;
        AlternateWindow = alternateWindow;
        Transformation = transformation;
        Primary = primary;
    }
    public string PopulationKey { get; }
    public string AlternateWindow { get; }
    public string Transformation { get; }
    public bool Primary { get; }
    public ImmutableArray<WindowSensitivityC03DomainSummary> Domains { get; }
}

public sealed record WindowSensitivityAggregateOriginValue(
    int CandidateOrdinal,
    WindowSensitivityMetricState State,
    double? Value,
    string? ReasonCode);

public sealed class WindowSensitivityAggregateRecord
{
    internal WindowSensitivityAggregateRecord(
        string aggregateKey,
        string populationKey,
        string metricIdentifier,
        WindowSensitivityAggregateValueRole valueRole,
        string unit,
        int expectedOrigins,
        int eligibleOrigins,
        int attemptedOrigins,
        int successfulOrigins,
        IEnumerable<WindowSensitivityAggregateOriginValue> originValues,
        AggregateSummaryStatus summaryStatus,
        double? mean,
        double? minimum,
        double? maximum,
        string? summaryFailureCode,
        EffectiveDescriptiveNumericContext? numericContext = null,
        ImmutableArray<DescriptiveNumericalDiagnostic> numericalDiagnostics = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(metricIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        ArgumentNullException.ThrowIfNull(originValues);
        OriginValues = originValues.ToImmutableArray();
        if (!Enum.IsDefined(valueRole) || !Enum.IsDefined(summaryStatus) || expectedOrigins < 0 || eligibleOrigins < 0 || attemptedOrigins < 0 || successfulOrigins < 0
            || eligibleOrigins > expectedOrigins || attemptedOrigins > eligibleOrigins || successfulOrigins > attemptedOrigins
            || OriginValues.Length != expectedOrigins
            || OriginValues.Select(value => value.CandidateOrdinal).Where((ordinal, index) => ordinal != index).Any()
            || mean.HasValue != minimum.HasValue || mean.HasValue != maximum.HasValue
            || (summaryStatus == AggregateSummaryStatus.Available && (!mean.HasValue || summaryFailureCode is not null))
            || (summaryStatus == AggregateSummaryStatus.NoDefinedValues && (mean.HasValue || summaryFailureCode is not null))
            || (summaryStatus == AggregateSummaryStatus.CalculationFailure && (mean.HasValue || string.IsNullOrWhiteSpace(summaryFailureCode)))
            || (!numericalDiagnostics.IsDefault && numericalDiagnostics.Length > 64)
            || (mean.HasValue && (!double.IsFinite(mean.Value) || !double.IsFinite(minimum!.Value) || !double.IsFinite(maximum!.Value))))
            throw new ArgumentException("Aggregate counts and summary do not reconcile.");
        AggregateKey = aggregateKey;
        PopulationKey = populationKey;
        MetricIdentifier = metricIdentifier;
        ValueRole = valueRole;
        Unit = unit;
        ExpectedOrigins = expectedOrigins;
        EligibleOrigins = eligibleOrigins;
        AttemptedOrigins = attemptedOrigins;
        SuccessfulOrigins = successfulOrigins;
        SummaryStatus = summaryStatus;
        Mean = mean;
        Minimum = minimum;
        Maximum = maximum;
        SummaryFailureCode = summaryFailureCode;
        NumericContext = numericContext;
        NumericalDiagnostics = numericalDiagnostics.IsDefault ? [] : numericalDiagnostics;
    }
    public string AggregateKey { get; }
    public string PopulationKey { get; }
    public string MetricIdentifier { get; }
    public WindowSensitivityAggregateValueRole ValueRole { get; }
    public string Unit { get; }
    public int ExpectedOrigins { get; }
    public int EligibleOrigins { get; }
    public int AttemptedOrigins { get; }
    public int SuccessfulOrigins { get; }
    public int FailedOrigins => AttemptedOrigins - SuccessfulOrigins;
    public int ExcludedOrigins => ExpectedOrigins - EligibleOrigins;
    public int NotAttemptedOrigins => EligibleOrigins - AttemptedOrigins;
    public int DefinedOrigins => OriginValues.Count(value => value.State == WindowSensitivityMetricState.Available);
    public int UndefinedOrigins => OriginValues.Count(value => value.State == WindowSensitivityMetricState.MathematicallyUndefined);
    public int UnavailableOrigins => OriginValues.Count(value => value.State is WindowSensitivityMetricState.Unavailable or WindowSensitivityMetricState.CalculationFailure);
    public int CoverageNumerator => DefinedOrigins;
    public int CoverageDenominator => ExpectedOrigins;
    public double Coverage => CoverageDenominator == 0 ? 0d : (double)CoverageNumerator / CoverageDenominator;
    public ImmutableArray<WindowSensitivityAggregateOriginValue> OriginValues { get; }
    public AggregateSummaryStatus SummaryStatus { get; }
    public double? Mean { get; }
    public double? Minimum { get; }
    public double? Maximum { get; }
    public string? SummaryFailureCode { get; }
    public EffectiveDescriptiveNumericContext? NumericContext { get; }
    public ImmutableArray<DescriptiveNumericalDiagnostic> NumericalDiagnostics { get; }
}

public sealed class WindowSensitivityCandidateExecution
{
    internal WindowSensitivityCandidateExecution(
        WindowSensitivityCandidatePreflight preflight,
        IEnumerable<WindowSensitivityCellExecution> configurations,
        IEnumerable<WindowSensitivityPopulationExecution> populations,
        IEnumerable<WindowSensitivityRealizedSupport> realizedSupports,
        IEnumerable<WindowSensitivityC01Comparison> c01Comparisons,
        IEnumerable<WindowSensitivityC02Comparison> c02Comparisons,
        IEnumerable<WindowSensitivityC03Comparison> c03Comparisons)
    {
        ArgumentNullException.ThrowIfNull(preflight);
        Preflight = preflight;
        Configurations = Materialize(configurations, 16);
        Populations = Materialize(populations, 57);
        RealizedSupports = Materialize(realizedSupports, 88);
        C01Comparisons = Materialize(c01Comparisons, 12);
        C02Comparisons = Materialize(c02Comparisons, 12);
        C03Comparisons = Materialize(c03Comparisons, 24);
        if (Configurations.Length != 16 || Populations.Length != 57 || RealizedSupports.Length != 88
            || C01Comparisons.Length != 12 || C02Comparisons.Length != 12 || C03Comparisons.Length != 24
            || Configurations.Where((item, index) => !ReferenceEquals(item.Preflight, preflight.Configurations[index])).Any()
            || Populations.Where((item, index) => !ReferenceEquals(item.Eligibility, preflight.Populations[index])).Any()
            || RealizedSupports.Where((item, index) => !ReferenceEquals(item.Expected, preflight.ExpectedSupports[index])).Any())
            throw new ArgumentException("Execution evidence differs from the immutable preflight inventory.");
    }
    public WindowSensitivityCandidatePreflight Preflight { get; }
    public ImmutableArray<WindowSensitivityCellExecution> Configurations { get; }
    public ImmutableArray<WindowSensitivityPopulationExecution> Populations { get; }
    public ImmutableArray<WindowSensitivityRealizedSupport> RealizedSupports { get; }
    public ImmutableArray<WindowSensitivityC01Comparison> C01Comparisons { get; }
    public ImmutableArray<WindowSensitivityC02Comparison> C02Comparisons { get; }
    public ImmutableArray<WindowSensitivityC03Comparison> C03Comparisons { get; }
    private static ImmutableArray<T> Materialize<T>(IEnumerable<T> source, int max) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<T>.Builder builder = ImmutableArray.CreateBuilder<T>();
        foreach (T item in source) { if (builder.Count >= max) throw new ArgumentException("Execution inventory exceeds its fixed size.", nameof(source)); builder.Add(item ?? throw new ArgumentException("Execution inventory contains null.", nameof(source))); }
        return builder.ToImmutable();
    }
}

public sealed class WindowSensitivityExecutionResult
{
    internal WindowSensitivityExecutionResult(
        WindowSensitivityExecutionLifecycleStatus status,
        WindowSensitivitySpecification specification,
        string preflightIdentity,
        IEnumerable<WindowSensitivityCandidateExecution> candidates,
        IEnumerable<WindowSensitivityAggregateRecord> aggregates,
        IEnumerable<WindowSensitivityNumericalOperationEvidence> numericalOperations,
        WindowSensitivityExecutionRetentionCounts expectedCounts,
        WindowSensitivityExecutionRetentionCounts actualCounts,
        string? executionPolicyIdentity,
        string? numericalResultIdentity,
        string? resultContentIdentity,
        IEnumerable<string> failureCodes,
        NumericalDependencyEvidence? dependencyEvidence)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(expectedCounts);
        ArgumentNullException.ThrowIfNull(actualCounts);
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        Candidates = Materialize(candidates, specification.ResourcePolicy.MaximumCandidateOrigins);
        Aggregates = Materialize(aggregates, WindowSensitivityExecutionResourcePolicy.HardMaximumAggregateRecords);
        NumericalOperations = Materialize(numericalOperations, WindowSensitivityExecutionResourcePolicy.HardMaximumAdapterInvocations);
        FailureCodes = MaterializeCodes(failureCodes, WindowSensitivityExecutionResourcePolicy.HardMaximumDiagnosticReferences);
        bool failed = status == WindowSensitivityExecutionLifecycleStatus.Failed;
        long expectedAttempts = Candidates.Sum(candidate => candidate.Preflight.Configurations.LongCount(
            cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        long expectedC01Points = Candidates.Sum(candidate => candidate.C01Comparisons.Sum(comparison =>
            comparison.Supports.Sum(support => (long)support.Points.Length)));
        long expectedC03PairPoints = Candidates.Sum(candidate => candidate.RealizedSupports
            .Where(support => support.Expected.Role == WindowExpectedSupportRole.C03Pair)
            .Sum(support => (long)support.Points.Length));
        long expectedC03PrimaryPoints = Candidates.Sum(candidate => candidate.C03Comparisons
            .Where(comparison => comparison.Primary)
            .Sum(comparison => comparison.Domains.Sum(domain => (long)domain.Points.Length)));
        long expectedSeriesValues = Candidates.Sum(candidate => candidate.Configurations
            .Where(cell => cell.Succeeded)
            .Sum(cell => (long)cell.Transformation!.TransformedSignal.Values.Length
                + cell.Transformation.ResidualSignal.Values.Length
                + cell.DifferenceSeries.Sum(series => (long)series.Points.Length)));
        long invokedAdapters = NumericalOperations.LongCount(operation => operation.AdapterInvoked);
        long reservedTensorSpaceOperations = NumericalOperations.Sum(operation => (long)operation.TensorSpaceOperationReservations);
        long c01MatchedRmsOperations = NumericalOperations.LongCount(operation => operation.AdapterInvoked
            && operation.Operation is WindowSensitivityNumericalOperationKind.C01MatchedIdentityRms
                or WindowSensitivityNumericalOperationKind.C01MatchedAlternateRms);
        if (NumericalOperations.Any(operation => operation.AdapterInvoked
                != (operation.Status != WindowSensitivityNumericalOperationStatus.NotAttempted))
            || invokedAdapters != actualCounts.AdapterInvocations
            || reservedTensorSpaceOperations != actualCounts.TensorSpaceOperationsReserved
            || c01MatchedRmsOperations != actualCounts.C01MatchedRmsOperations
            || actualCounts.TensorSpaceOperationAttemptsObserved.HasValue)
            throw new ArgumentException("Operation evidence and reserved numerical capacity do not reconcile.", nameof(numericalOperations));
        if (failed
            ? Candidates.Length != 0 || !Aggregates.IsEmpty || FailureCodes.IsEmpty || executionPolicyIdentity is not null
                || numericalResultIdentity is not null || resultContentIdentity is not null || dependencyEvidence is not null
            : Candidates.Length != specification.CandidateSchedule.Length
            || Candidates.Where((candidate, index) => candidate.Preflight.Origin != specification.CandidateSchedule[index]).Any()
            || Aggregates.Length != 1_872
            || Aggregates.Select(aggregate => aggregate.AggregateKey).Distinct(StringComparer.Ordinal).Count() != 1_872
            || (status == WindowSensitivityExecutionLifecycleStatus.CompletedWithFailures) != FailureCodes.Any()
            || status == WindowSensitivityExecutionLifecycleStatus.Completed && Candidates.SelectMany(candidate => candidate.Configurations).Any(cell => cell.Status == WindowSensitivityCellExecutionStatus.Failed)
            || string.IsNullOrWhiteSpace(preflightIdentity) || string.IsNullOrWhiteSpace(executionPolicyIdentity)
            || string.IsNullOrWhiteSpace(numericalResultIdentity) || string.IsNullOrWhiteSpace(resultContentIdentity)
            || dependencyEvidence is null
            || expectedCounts.CandidateRecords != Candidates.Length
            || expectedCounts.ConfigurationRecords != checked((long)Candidates.Length * 16)
            || actualCounts.CandidateRecords != Candidates.Length
            || actualCounts.ConfigurationRecords != checked((long)Candidates.Length * 16)
            || actualCounts.AttemptedConfigurations != expectedAttempts
            || actualCounts.AdapterInvocations > expectedCounts.AdapterInvocations
            || actualCounts.TensorSpaceOperationsReserved > expectedCounts.TensorSpaceOperationsReserved
            || actualCounts.C01MatchedRmsOperations > expectedCounts.C01MatchedRmsOperations
            || actualCounts.PeakC01RmsScratchEntries > expectedCounts.PeakC01RmsScratchEntries
            || actualCounts.ReconstructedPreparationEntries > expectedCounts.ReconstructedPreparationEntries
            || actualCounts.RetainedSeriesValues != expectedSeriesValues
            || actualCounts.RetainedSeriesValues > expectedCounts.RetainedSeriesValues
            || actualCounts.FittingSnapshotDecimalValues > expectedCounts.FittingSnapshotDecimalValues
            || actualCounts.WarmupDecimalValues > expectedCounts.WarmupDecimalValues
            || actualCounts.PrincipalSeriesValues > expectedCounts.PrincipalSeriesValues
            || actualCounts.ComparisonRecords != checked((long)Candidates.Length * 48)
            || actualCounts.ComparisonRecords > expectedCounts.ComparisonRecords
            || actualCounts.C01MatchedPoints != expectedC01Points
            || actualCounts.C03PairSpecificPoints != expectedC03PairPoints
            || actualCounts.C03PrimaryPoints != expectedC03PrimaryPoints
            || actualCounts.ComparisonPoints != checked(expectedC01Points + expectedC03PairPoints + expectedC03PrimaryPoints)
            || actualCounts.ComparisonPoints > expectedCounts.ComparisonPoints
            || actualCounts.C01MatchedPoints > expectedCounts.C01MatchedPoints
            || actualCounts.C03PairSpecificPoints > expectedCounts.C03PairSpecificPoints
            || actualCounts.C03PrimaryPoints > expectedCounts.C03PrimaryPoints
            || actualCounts.AggregateRecords != Aggregates.Length
            || actualCounts.AggregateOriginSlots != checked((long)Aggregates.Length * Candidates.Length)
            || actualCounts.DiagnosticReferences > expectedCounts.DiagnosticReferences
            || actualCounts.WarningReferences > expectedCounts.WarningReferences)
            throw new ArgumentException(
                $"Completed execution lifecycle and retention counts disagree. Expected={expectedCounts}; Actual={actualCounts}; "
                + $"DerivedAttempts={expectedAttempts}; C01Points={expectedC01Points}; C03PairPoints={expectedC03PairPoints}; "
                + $"C03PrimaryPoints={expectedC03PrimaryPoints}; SeriesValues={expectedSeriesValues}.");
        Status = status;
        Specification = specification;
        PreflightIdentity = preflightIdentity;
        ExpectedRetentionCounts = expectedCounts;
        ActualRetentionCounts = actualCounts;
        ExecutionPolicyIdentity = executionPolicyIdentity;
        NumericalResultIdentity = numericalResultIdentity;
        ResultContentIdentity = resultContentIdentity;
        DependencyEvidence = dependencyEvidence;
    }
    public WindowSensitivityExecutionLifecycleStatus Status { get; }
    public bool Succeeded => Status == WindowSensitivityExecutionLifecycleStatus.Completed;
    public WindowSensitivitySpecification Specification { get; }
    public string PreflightIdentity { get; }
    public ImmutableArray<WindowSensitivityCandidateExecution> Candidates { get; }
    public ImmutableArray<WindowSensitivityAggregateRecord> Aggregates { get; }
    public ImmutableArray<WindowSensitivityNumericalOperationEvidence> NumericalOperations { get; }
    public WindowSensitivityExecutionRetentionCounts ExpectedRetentionCounts { get; }
    public WindowSensitivityExecutionRetentionCounts ActualRetentionCounts { get; }
    public string? ExecutionPolicyIdentity { get; }
    public string? NumericalResultIdentity { get; }
    public string? ResultContentIdentity { get; }
    public ImmutableArray<string> FailureCodes { get; }
    public NumericalDependencyEvidence? DependencyEvidence { get; }

    internal static WindowSensitivityExecutionResult Failed(
        WindowSensitivitySpecification specification,
        string failureCode,
        IEnumerable<WindowSensitivityNumericalOperationEvidence>? numericalOperations = null,
        WindowSensitivityExecutionRetentionCounts? actualCounts = null) =>
        new(
            WindowSensitivityExecutionLifecycleStatus.Failed,
            specification,
            string.Empty,
            [],
            [],
            numericalOperations ?? [],
            new WindowSensitivityExecutionRetentionCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            actualCounts ?? new WindowSensitivityExecutionRetentionCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            null,
            null,
            null,
            [failureCode],
            null);

    private static ImmutableArray<T> Materialize<T>(IEnumerable<T> source, int max) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<T>.Builder builder = ImmutableArray.CreateBuilder<T>();
        foreach (T item in source) { if (builder.Count >= max) throw new ArgumentException("Execution result exceeds its fixed bound.", nameof(source)); builder.Add(item ?? throw new ArgumentException("Execution result contains null.", nameof(source))); }
        return builder.ToImmutable();
    }

    private static ImmutableArray<string> MaterializeCodes(IEnumerable<string> source, long max)
    {
        ArgumentNullException.ThrowIfNull(source);
        ImmutableArray<string>.Builder builder = ImmutableArray.CreateBuilder<string>();
        foreach (string code in source) { if (builder.Count >= max) throw new ArgumentException("Failure inventory exceeds its fixed bound.", nameof(source)); ArgumentException.ThrowIfNullOrWhiteSpace(code); builder.Add(code); }
        return builder.ToImmutable();
    }
}
