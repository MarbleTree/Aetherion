using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

public enum ExperimentExecutionLifecycleStatus
{
    Completed = 0,
    CompletedWithFailures = 1,
    Failed = 2,
    Canceled = 3,
    Incomplete = 4,
}

public enum AggregateSummaryStatus
{
    Available = 0,
    NoDefinedValues = 1,
    CalculationFailure = 2,
}

public enum ConfigurationExecutionStatus
{
    NotAttemptedPreflightExcluded = 0,
    NotAttemptedExecutionStopped = 1,
    Succeeded = 2,
    Failed = 3,
    Canceled = 4,
    Interrupted = 5,
}

public enum DescriptiveExperimentOperationKind
{
    AnalyzeSignal = 0,
    AnalyzeFirstDifferences = 1,
    AnalyzeSecondDifferences = 2,
    AnalyzeResiduals = 3,
}

public enum DescriptiveComparisonPopulation
{
    PrimaryRealizedCohort = 0,
    SupplementaryPairwise = 1,
}

public enum MatchedSupportDomain
{
    Levels = 0,
    FirstDifferences = 1,
    SecondDifferences = 2,
}

public enum DirectionClass
{
    Down = 0,
    Flat = 1,
    Up = 2,
}

public enum ComparisonMetricStatus
{
    Defined = 0,
    MathematicallyUndefined = 1,
    CalculationFailure = 2,
}

public sealed record DescriptiveExperimentExecutionResourcePolicy
{
    public const int HardMaximumConfigurationAttempts = 8_000;
    public const int AdapterInvocationsPerConfiguration = 5;
    public const int HardMaximumAggregateStatisticsOperations = 80;
    public const int HardMaximumNumericalAdapterInvocations = 40_080;
    public const int PrincipalSeriesValuesPerConfiguration = 501;
    public const int HardMaximumRetainedNumericalSeriesValues = 4_008_000;
    public const int RetainedCoordinateMappingsPerConfiguration = 2_508;
    public const int RetainedFittingCoordinateMappingsPerCandidate = 126;
    public const int MaximumComparisonsPerCandidate = 6;
    public const int MatchedCoordinatePairsPerComparison = 375;
    public const int RetainedCoordinateMappingsPerComparison = 750;
    public const int MetricRecordsPerConfiguration = 16;
    public const int MetricRecordsPerComparison = 4;
    public const int MaximumDiagnosticsPerAdapterInvocation = 64;
    public const int AdapterInvocationsWithDiagnosticsPerConfiguration = 5;
    public const int HardMaximumRetainedCoordinateMappings = 29_316_000;
    public const int HardMaximumRetainedMetricRecords = 176_000;
    public const int HardMaximumRetainedComparisonRecords = 12_000;
    public const int HardMaximumRetainedMatchedCoordinatePairs = 4_500_000;
    public const int HardMaximumRetainedDiagnosticRecords = 2_565_120;
    public const int HardMaximumRetainedDiagnosticSummaryReferences = 1_024_000;
    public const long HardMaximumRetainedDiagnosticWarningReferences = 164_167_680;
    public const int HardMaximumWarningsPerDiagnostic = 64;
    public const int HardMaximumRetainedAggregates = 80;
    public const int HardMaximumExecutionFailureCodes = HardMaximumConfigurationAttempts + HardMaximumRetainedAggregates + 64;

    public DescriptiveExperimentExecutionResourcePolicy(
        int maximumConfigurationAttempts = HardMaximumConfigurationAttempts,
        int maximumNumericalAdapterInvocations = HardMaximumNumericalAdapterInvocations,
        int maximumRetainedNumericalSeriesValues = HardMaximumRetainedNumericalSeriesValues,
        int maximumRetainedCoordinateMappings = HardMaximumRetainedCoordinateMappings,
        int maximumRetainedMetricRecords = HardMaximumRetainedMetricRecords,
        int maximumRetainedComparisonRecords = HardMaximumRetainedComparisonRecords,
        int maximumRetainedMatchedCoordinatePairs = HardMaximumRetainedMatchedCoordinatePairs,
        int maximumRetainedDiagnosticRecords = HardMaximumRetainedDiagnosticRecords,
        int maximumRetainedDiagnosticSummaryReferences = HardMaximumRetainedDiagnosticSummaryReferences,
        long maximumRetainedDiagnosticWarningReferences = HardMaximumRetainedDiagnosticWarningReferences,
        int maximumWarningsPerDiagnostic = HardMaximumWarningsPerDiagnostic,
        int maximumRetainedAggregates = HardMaximumRetainedAggregates)
    {
        Validate(maximumConfigurationAttempts, 0, HardMaximumConfigurationAttempts, nameof(maximumConfigurationAttempts));
        Validate(maximumNumericalAdapterInvocations, 0, HardMaximumNumericalAdapterInvocations, nameof(maximumNumericalAdapterInvocations));
        Validate(maximumRetainedNumericalSeriesValues, 0, HardMaximumRetainedNumericalSeriesValues, nameof(maximumRetainedNumericalSeriesValues));
        Validate(maximumRetainedCoordinateMappings, 0, HardMaximumRetainedCoordinateMappings, nameof(maximumRetainedCoordinateMappings));
        Validate(maximumRetainedMetricRecords, 0, HardMaximumRetainedMetricRecords, nameof(maximumRetainedMetricRecords));
        Validate(maximumRetainedComparisonRecords, 0, HardMaximumRetainedComparisonRecords, nameof(maximumRetainedComparisonRecords));
        Validate(maximumRetainedMatchedCoordinatePairs, 0, HardMaximumRetainedMatchedCoordinatePairs, nameof(maximumRetainedMatchedCoordinatePairs));
        Validate(maximumRetainedDiagnosticRecords, 0, HardMaximumRetainedDiagnosticRecords, nameof(maximumRetainedDiagnosticRecords));
        Validate(maximumRetainedDiagnosticSummaryReferences, 0, HardMaximumRetainedDiagnosticSummaryReferences, nameof(maximumRetainedDiagnosticSummaryReferences));
        Validate(maximumRetainedDiagnosticWarningReferences, 0, HardMaximumRetainedDiagnosticWarningReferences, nameof(maximumRetainedDiagnosticWarningReferences));
        Validate(maximumWarningsPerDiagnostic, 0, HardMaximumWarningsPerDiagnostic, nameof(maximumWarningsPerDiagnostic));
        Validate(maximumRetainedAggregates, 0, HardMaximumRetainedAggregates, nameof(maximumRetainedAggregates));
        MaximumConfigurationAttempts = maximumConfigurationAttempts;
        MaximumNumericalAdapterInvocations = maximumNumericalAdapterInvocations;
        MaximumRetainedNumericalSeriesValues = maximumRetainedNumericalSeriesValues;
        MaximumRetainedCoordinateMappings = maximumRetainedCoordinateMappings;
        MaximumRetainedMetricRecords = maximumRetainedMetricRecords;
        MaximumRetainedComparisonRecords = maximumRetainedComparisonRecords;
        MaximumRetainedMatchedCoordinatePairs = maximumRetainedMatchedCoordinatePairs;
        MaximumRetainedDiagnosticRecords = maximumRetainedDiagnosticRecords;
        MaximumRetainedDiagnosticSummaryReferences = maximumRetainedDiagnosticSummaryReferences;
        MaximumRetainedDiagnosticWarningReferences = maximumRetainedDiagnosticWarningReferences;
        MaximumWarningsPerDiagnostic = maximumWarningsPerDiagnostic;
        MaximumRetainedAggregates = maximumRetainedAggregates;
    }

    public static DescriptiveExperimentExecutionResourcePolicy Default { get; } = new();

    public int MaximumConfigurationAttempts { get; }
    public int MaximumNumericalAdapterInvocations { get; }
    public int MaximumRetainedNumericalSeriesValues { get; }
    public int MaximumRetainedCoordinateMappings { get; }
    public int MaximumRetainedMetricRecords { get; }
    public int MaximumRetainedComparisonRecords { get; }
    public int MaximumRetainedMatchedCoordinatePairs { get; }
    public int MaximumRetainedDiagnosticRecords { get; }
    public int MaximumRetainedDiagnosticSummaryReferences { get; }
    public long MaximumRetainedDiagnosticWarningReferences { get; }
    public int MaximumWarningsPerDiagnostic { get; }
    public int MaximumRetainedAggregates { get; }

    internal bool IsNoGreaterThan(DescriptiveExperimentExecutionResourcePolicy limits) =>
        MaximumConfigurationAttempts <= limits.MaximumConfigurationAttempts
        && MaximumNumericalAdapterInvocations <= limits.MaximumNumericalAdapterInvocations
        && MaximumRetainedNumericalSeriesValues <= limits.MaximumRetainedNumericalSeriesValues
        && MaximumRetainedCoordinateMappings <= limits.MaximumRetainedCoordinateMappings
        && MaximumRetainedMetricRecords <= limits.MaximumRetainedMetricRecords
        && MaximumRetainedComparisonRecords <= limits.MaximumRetainedComparisonRecords
        && MaximumRetainedMatchedCoordinatePairs <= limits.MaximumRetainedMatchedCoordinatePairs
        && MaximumRetainedDiagnosticRecords <= limits.MaximumRetainedDiagnosticRecords
        && MaximumRetainedDiagnosticSummaryReferences <= limits.MaximumRetainedDiagnosticSummaryReferences
        && MaximumRetainedDiagnosticWarningReferences <= limits.MaximumRetainedDiagnosticWarningReferences
        && MaximumWarningsPerDiagnostic <= limits.MaximumWarningsPerDiagnostic
        && MaximumRetainedAggregates <= limits.MaximumRetainedAggregates;

    private static void Validate(int value, int minimum, int maximum, string name)
    {
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(name, $"Value must be between {minimum} and {maximum}.");
        }
    }

    private static void Validate(long value, long minimum, long maximum, string name)
    {
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(name, $"Value must be between {minimum} and {maximum}.");
        }
    }
}

public sealed class NumericalAssemblyEvidence
{
    internal NumericalAssemblyEvidence(string assemblyIdentity, string location, string sha256)
    {
        AssemblyIdentity = DescriptiveExperimentSourceReference.RequireText(assemblyIdentity, nameof(assemblyIdentity));
        Location = DescriptiveExperimentSourceReference.RequireText(location, nameof(location));
        Sha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(sha256, nameof(sha256));
    }

    public string AssemblyIdentity { get; }
    public string Location { get; }
    public string Sha256 { get; }
}

public sealed class NumericalDependencyEvidence
{
    internal NumericalDependencyEvidence(
        string sourceCommit,
        string sourceEvidenceProvenance,
        bool buildTimeSourceWorkingTreeClean,
        string corePackageIdentity,
        string corePackageArchiveSha256,
        string coreResolvedPackageSha256,
        string signalProcessingPackageIdentity,
        string signalProcessingPackageArchiveSha256,
        string signalProcessingResolvedPackageSha256,
        NumericalAssemblyEvidence coreAssembly,
        NumericalAssemblyEvidence signalProcessingAssembly,
        string runtimeDescription,
        string processArchitecture,
        string operatingSystemArchitecture)
    {
        ArgumentNullException.ThrowIfNull(coreAssembly);
        ArgumentNullException.ThrowIfNull(signalProcessingAssembly);
        NumericalDependencyBaseline baseline = NumericalDependencyBaseline.AcceptedTensorSpaceT5;
        if (sourceCommit != NumericalDependencyBaseline.AcceptedTensorSpaceT5SourceCommit
            || sourceEvidenceProvenance != NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance
            || buildTimeSourceWorkingTreeClean != NumericalDependencyBaseline.AcceptedBuildTimeSourceWorkingTreeClean
            || corePackageIdentity != "TensorSpace.Core/1.0.0"
            || signalProcessingPackageIdentity != "TensorSpace.SignalProcessing/1.0.0"
            || corePackageArchiveSha256 != baseline.CorePackageArchiveSha256
            || coreResolvedPackageSha256 != baseline.CorePackageArchiveSha256
            || signalProcessingPackageArchiveSha256 != baseline.SignalProcessingPackageArchiveSha256
            || signalProcessingResolvedPackageSha256 != baseline.SignalProcessingPackageArchiveSha256
            || coreAssembly.Sha256 != baseline.CoreAssemblySha256
            || signalProcessingAssembly.Sha256 != baseline.SignalProcessingAssemblySha256)
        {
            throw new ArgumentException("Numerical dependency evidence does not identify the accepted TensorSpace T5 baseline.");
        }

        SourceCommit = sourceCommit;
        SourceEvidenceProvenance = sourceEvidenceProvenance;
        BuildTimeSourceWorkingTreeClean = buildTimeSourceWorkingTreeClean;
        CorePackageIdentity = corePackageIdentity;
        CorePackageArchiveSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(corePackageArchiveSha256, nameof(corePackageArchiveSha256));
        CoreResolvedPackageSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(coreResolvedPackageSha256, nameof(coreResolvedPackageSha256));
        SignalProcessingPackageIdentity = signalProcessingPackageIdentity;
        SignalProcessingPackageArchiveSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(signalProcessingPackageArchiveSha256, nameof(signalProcessingPackageArchiveSha256));
        SignalProcessingResolvedPackageSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(signalProcessingResolvedPackageSha256, nameof(signalProcessingResolvedPackageSha256));
        CoreAssembly = coreAssembly;
        SignalProcessingAssembly = signalProcessingAssembly;
        RuntimeDescription = DescriptiveExperimentSourceReference.RequireText(runtimeDescription, nameof(runtimeDescription));
        ProcessArchitecture = DescriptiveExperimentSourceReference.RequireText(processArchitecture, nameof(processArchitecture));
        OperatingSystemArchitecture = DescriptiveExperimentSourceReference.RequireText(operatingSystemArchitecture, nameof(operatingSystemArchitecture));
    }

    public string SourceCommit { get; }
    public string SourceEvidenceProvenance { get; }
    public bool BuildTimeSourceWorkingTreeClean { get; }
    public string CorePackageIdentity { get; }
    public string CorePackageArchiveSha256 { get; }
    public string CoreResolvedPackageSha256 { get; }
    public string SignalProcessingPackageIdentity { get; }
    public string SignalProcessingPackageArchiveSha256 { get; }
    public string SignalProcessingResolvedPackageSha256 { get; }
    public NumericalAssemblyEvidence CoreAssembly { get; }
    public NumericalAssemblyEvidence SignalProcessingAssembly { get; }
    public string RuntimeDescription { get; }
    public string ProcessArchitecture { get; }
    public string OperatingSystemArchitecture { get; }
}

public sealed record DescriptiveExperimentOperationExecution
{
    internal DescriptiveExperimentOperationExecution(
        DescriptiveExperimentOperationKind operation,
        DescriptiveMetricOperationResult result)
    {
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        Result = result ?? throw new ArgumentNullException(nameof(result));
        Operation = operation;
    }

    public DescriptiveExperimentOperationKind Operation { get; }
    public DescriptiveMetricOperationResult Result { get; }
}

public sealed class DescriptiveExperimentConfigurationExecution
{
    internal DescriptiveExperimentConfigurationExecution(
        DescriptiveExperimentConfigurationPreflight preflight,
        ConfigurationExecutionStatus status,
        SignalTransformationResult? transformation,
        IEnumerable<DescriptiveExperimentOperationExecution> operations,
        IEnumerable<string> diagnosticCodes,
        IEnumerable<SignalTransformationDiagnostic>? transformationDiagnostics = null)
    {
        Preflight = preflight ?? throw new ArgumentNullException(nameof(preflight));
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        ImmutableArray<DescriptiveExperimentOperationExecution> operationArray = [.. operations];
        ImmutableArray<string> diagnosticArray = [.. diagnosticCodes];
        ImmutableArray<SignalTransformationDiagnostic> transformationDiagnosticArray = transformationDiagnostics is null
            ? []
            : [.. transformationDiagnostics];
        if (operationArray.Length > 4
            || diagnosticArray.Length > 64
            || transformationDiagnosticArray.Length > 64
            || diagnosticArray.Any(string.IsNullOrWhiteSpace)
            || (!transformationDiagnosticArray.IsEmpty && (status != ConfigurationExecutionStatus.Failed || transformation is not null))
            || (preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
                ? status != ConfigurationExecutionStatus.NotAttemptedPreflightExcluded || transformation is not null || !operationArray.IsEmpty
                : status == ConfigurationExecutionStatus.NotAttemptedPreflightExcluded)
            || (status == ConfigurationExecutionStatus.Succeeded
                && (transformation is null
                    || operationArray.Length != 4
                    || operationArray.Any(operation => !operation.Result.Succeeded)
                    || operationArray.Sum(operation => operation.Result.Metrics.Length) != 16
                    || operationArray.SelectMany(operation => operation.Result.Metrics)
                        .Select(metric => metric.Identifier)
                        .Distinct(StringComparer.Ordinal)
                        .Count() != 16))
            || (transformation is null && operationArray.Length > 0)
            || operationArray.Any(operation => transformation is null || !ReferenceEquals(operation.Result.SourceTransformationResult, transformation)))
        {
            throw new ArgumentException("Configuration execution status and retained numerical evidence are inconsistent.");
        }

        for (int index = 0; index < operationArray.Length; index++)
        {
            if ((int)operationArray[index].Operation != index)
            {
                throw new ArgumentException("Numerical operations must be retained in their declared order.", nameof(operations));
            }
        }

        if (status == ConfigurationExecutionStatus.Failed && diagnosticArray.IsEmpty)
        {
            throw new ArgumentException("Failed configuration execution requires a stable diagnostic code.", nameof(diagnosticCodes));
        }

        Status = status;
        Transformation = transformation;
        Operations = operationArray;
        Metrics = operationArray.SelectMany(operation => operation.Result.Metrics).ToImmutableArray();
        DiagnosticCodes = diagnosticArray;
        TransformationDiagnostics = transformationDiagnosticArray;
    }

    public DescriptiveExperimentConfigurationPreflight Preflight { get; }
    public ConfigurationExecutionStatus Status { get; }
    public bool Succeeded => Status == ConfigurationExecutionStatus.Succeeded;
    public SignalTransformationResult? Transformation { get; }
    public ImmutableArray<DescriptiveExperimentOperationExecution> Operations { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    public ImmutableArray<SignalTransformationDiagnostic> TransformationDiagnostics { get; }
    public ImmutableArray<DescriptiveMetricValue> Metrics { get; }
}

public sealed class DescriptiveExperimentCandidateExecution
{
    internal DescriptiveExperimentCandidateExecution(
        DescriptiveExperimentCandidateOrigin preflight,
        IEnumerable<DescriptiveExperimentConfigurationExecution> configurations)
    {
        Preflight = preflight ?? throw new ArgumentNullException(nameof(preflight));
        ArgumentNullException.ThrowIfNull(configurations);
        Configurations = [.. configurations];
        if (Configurations.Length != 4
            || Configurations.Where((configuration, index) => configuration.Preflight != preflight.Configurations[index]).Any())
        {
            throw new ArgumentException("Candidate execution must preserve the four ordered preflight dispositions.", nameof(configurations));
        }
    }

    public DescriptiveExperimentCandidateOrigin Preflight { get; }
    public ImmutableArray<DescriptiveExperimentConfigurationExecution> Configurations { get; }
}

public sealed record MatchedCoordinatePair
{
    internal MatchedCoordinatePair(
        ObservationCoordinateMapping reference,
        ObservationCoordinateMapping transformed,
        int referenceLocalNumericalIndex,
        int transformedLocalNumericalIndex,
        double referenceEvaluationCoordinate,
        double transformedEvaluationCoordinate,
        int referenceCausalAvailabilityCoordinate,
        int transformedCausalAvailabilityCoordinate)
    {
        Reference = reference ?? throw new ArgumentNullException(nameof(reference));
        Transformed = transformed ?? throw new ArgumentNullException(nameof(transformed));
        if (reference.NumericalCoordinate != transformed.NumericalCoordinate
            || reference != transformed
            || referenceLocalNumericalIndex < 0
            || transformedLocalNumericalIndex < 0
            || !double.IsFinite(referenceEvaluationCoordinate)
            || !double.IsFinite(transformedEvaluationCoordinate)
            || referenceCausalAvailabilityCoordinate < reference.NumericalCoordinate
            || transformedCausalAvailabilityCoordinate < transformed.NumericalCoordinate)
        {
            throw new ArgumentException("Matched endpoints must have identical original coordinates, source mappings, and valid numerical metadata.");
        }

        ReferenceLocalNumericalIndex = referenceLocalNumericalIndex;
        TransformedLocalNumericalIndex = transformedLocalNumericalIndex;
        ReferenceEvaluationCoordinate = referenceEvaluationCoordinate;
        TransformedEvaluationCoordinate = transformedEvaluationCoordinate;
        ReferenceCausalAvailabilityCoordinate = referenceCausalAvailabilityCoordinate;
        TransformedCausalAvailabilityCoordinate = transformedCausalAvailabilityCoordinate;
    }

    public ObservationCoordinateMapping Reference { get; }
    public ObservationCoordinateMapping Transformed { get; }
    public int OriginalEndpointCoordinate => Reference.NumericalCoordinate;
    public int ReferenceLocalNumericalIndex { get; }
    public int TransformedLocalNumericalIndex { get; }
    public double ReferenceEvaluationCoordinate { get; }
    public double TransformedEvaluationCoordinate { get; }
    public int ReferenceCausalAvailabilityCoordinate { get; }
    public int TransformedCausalAvailabilityCoordinate { get; }
}

public sealed class MatchedComparisonSupport
{
    internal MatchedComparisonSupport(
        MatchedSupportDomain domain,
        int expectedCount,
        IEnumerable<MatchedCoordinatePair> coordinates,
        string numericalUnit)
    {
        if (!Enum.IsDefined(domain)) throw new ArgumentOutOfRangeException(nameof(domain));
        if (expectedCount < 0) throw new ArgumentOutOfRangeException(nameof(expectedCount));
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        Coordinates = [.. coordinates];
        if (Coordinates.Length > expectedCount
            || Coordinates.Select(item => item.OriginalEndpointCoordinate).Distinct().Count() != Coordinates.Length
            || !Coordinates.SequenceEqual(Coordinates.OrderBy(item => item.OriginalEndpointCoordinate)))
        {
            throw new ArgumentException("Matched support must be unique, ordered, and within expected support.", nameof(coordinates));
        }

        Domain = domain;
        ExpectedCount = expectedCount;
        NumericalUnit = numericalUnit.Trim();
    }

    public MatchedSupportDomain Domain { get; }
    public int ExpectedCount { get; }
    public int RealizedCount => Coordinates.Length;
    public ImmutableArray<MatchedCoordinatePair> Coordinates { get; }
    public string NumericalUnit { get; }
}

public sealed class DescriptiveComparisonMetricResult
{
    internal DescriptiveComparisonMetricResult(
        string identifier,
        int version,
        ComparisonMetricStatus status,
        double? value,
        int expectedSupport,
        int realizedSupport,
        string numericalUnit,
        string? reasonCode,
        int? numerator = null,
        int? denominator = null,
        ImmutableArray<int> directionContingencyCounts = default,
        DirectionClassificationPolicy? directionPolicy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        if (version <= 0 || !Enum.IsDefined(status) || expectedSupport < 0 || realizedSupport < 0 || realizedSupport > expectedSupport
            || (value.HasValue && !double.IsFinite(value.Value))
            || (status == ComparisonMetricStatus.Defined) != value.HasValue
            || (status == ComparisonMetricStatus.MathematicallyUndefined) != (reasonCode is not null)
            || (status == ComparisonMetricStatus.CalculationFailure && string.IsNullOrWhiteSpace(reasonCode))
            || numerator is < 0 || denominator is < 0
            || (numerator.HasValue != denominator.HasValue)
            || (denominator.HasValue && (numerator > denominator
                || denominator > realizedSupport
                || (status != ComparisonMetricStatus.CalculationFailure && denominator != realizedSupport))))
        {
            throw new ArgumentException("Comparison metric state, value, support, and counts are inconsistent.");
        }

        if (!directionContingencyCounts.IsDefault && (directionContingencyCounts.Length != 9 || directionContingencyCounts.Any(count => count < 0)))
        {
            throw new ArgumentException("Direction contingency counts must contain the complete nonnegative 3-by-3 table.", nameof(directionContingencyCounts));
        }

        if (directionContingencyCounts.IsDefault != (directionPolicy is null))
        {
            throw new ArgumentException("Direction policy and contingency evidence must be supplied together.");
        }

        if (directionPolicy is not null
            && (identifier != DescriptiveExperimentComparisonEngine.DirectionAgreementMetric
                || !numerator.HasValue
                || !denominator.HasValue
                || directionContingencyCounts.Sum() != denominator.Value
                || directionContingencyCounts[0] + directionContingencyCounts[4] + directionContingencyCounts[8] != numerator.Value))
        {
            throw new ArgumentException("Direction agreement counts must reconcile to the complete contingency table.");
        }

        if (identifier == DescriptiveExperimentComparisonEngine.DirectionAgreementMetric && directionPolicy is null)
        {
            throw new ArgumentException("Direction agreement requires its frozen policy and contingency table.");
        }

        Identifier = identifier.Trim();
        Version = version;
        Status = status;
        Value = value;
        ExpectedSupport = expectedSupport;
        RealizedSupport = realizedSupport;
        NumericalUnit = DescriptiveExperimentSourceReference.RequireText(numericalUnit, nameof(numericalUnit));
        ReasonCode = reasonCode;
        Numerator = numerator;
        Denominator = denominator;
        DirectionContingencyCounts = directionContingencyCounts;
        DirectionPolicy = directionPolicy;
    }

    public string Identifier { get; }
    public int Version { get; }
    public ComparisonMetricStatus Status { get; }
    public double? Value { get; }
    public int ExpectedSupport { get; }
    public int RealizedSupport { get; }
    public string NumericalUnit { get; }
    public string? ReasonCode { get; }
    public int? Numerator { get; }
    public int? Denominator { get; }
    public ImmutableArray<int> DirectionContingencyCounts { get; }
    public DirectionClassificationPolicy? DirectionPolicy { get; }
}

public sealed class PairedComparisonResult
{
    internal PairedComparisonResult(
        DescriptiveComparisonPopulation population,
        int candidateOrdinal,
        DateOnly originSession,
        DateTimeOffset? informationCutoffUtc,
        string fittingSupportIdentity,
        string originExperimentIdentifier,
        string transformedExperimentIdentifier,
        IEnumerable<MatchedComparisonSupport> supports,
        IEnumerable<DescriptiveComparisonMetricResult> metrics)
    {
        if (!Enum.IsDefined(population)) throw new ArgumentOutOfRangeException(nameof(population));
        if (candidateOrdinal < 0 || originSession == default
            || (informationCutoffUtc.HasValue && informationCutoffUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentOutOfRangeException(nameof(candidateOrdinal));
        }

        ArgumentNullException.ThrowIfNull(supports);
        ArgumentNullException.ThrowIfNull(metrics);
        Population = population;
        CandidateOrdinal = candidateOrdinal;
        OriginSession = originSession;
        InformationCutoffUtc = informationCutoffUtc;
        FittingSupportIdentity = DescriptiveExperimentSourceReference.RequireVersionedIdentity(
            fittingSupportIdentity,
            DescriptiveExperimentSupportFingerprinter.FittingSupportSchemaIdentifier,
            nameof(fittingSupportIdentity));
        OriginExperimentIdentifier = DescriptiveExperimentSourceReference.RequireText(originExperimentIdentifier, nameof(originExperimentIdentifier));
        TransformedExperimentIdentifier = DescriptiveExperimentSourceReference.RequireText(transformedExperimentIdentifier, nameof(transformedExperimentIdentifier));
        Supports = [.. supports];
        Metrics = [.. metrics];
        if (OriginExperimentIdentifier != "E01"
            || TransformedExperimentIdentifier is not ("E02" or "E03" or "E04")
            || Supports.Length != 3
            || Supports.Select(support => support.Domain).Distinct().Count() != 3
            || Supports.SingleOrDefault(support => support.Domain == MatchedSupportDomain.Levels)?.ExpectedCount != 126
            || Supports.SingleOrDefault(support => support.Domain == MatchedSupportDomain.FirstDifferences)?.ExpectedCount != 125
            || Supports.SingleOrDefault(support => support.Domain == MatchedSupportDomain.SecondDifferences)?.ExpectedCount != 124
            || Metrics.Length != 4
            || Metrics.Select(metric => metric.Identifier).Distinct(StringComparer.Ordinal).Count() != Metrics.Length
            || !Metrics.Select(metric => metric.Identifier).ToHashSet(StringComparer.Ordinal).SetEquals(
                [
                    DescriptiveExperimentComparisonEngine.RoughnessRatioMetric,
                    DescriptiveExperimentComparisonEngine.RoughnessReductionMetric,
                    DescriptiveExperimentComparisonEngine.NetChangeDifferenceMetric,
                    DescriptiveExperimentComparisonEngine.DirectionAgreementMetric,
                ]))
        {
            throw new ArgumentException("Paired comparison must be a complete E01-to-E02/E03/E04 result with three domain supports and four metrics.");
        }
    }

    public DescriptiveComparisonPopulation Population { get; }
    public int CandidateOrdinal { get; }
    public DateOnly OriginSession { get; }
    public DateTimeOffset? InformationCutoffUtc { get; }
    public string FittingSupportIdentity { get; }
    public string OriginExperimentIdentifier { get; }
    public string TransformedExperimentIdentifier { get; }
    public ImmutableArray<MatchedComparisonSupport> Supports { get; }
    public ImmutableArray<DescriptiveComparisonMetricResult> Metrics { get; }
}

public sealed class DescriptiveMetricAggregate
{
    internal DescriptiveMetricAggregate(
        string populationIdentifier,
        string metricIdentifier,
        string numericalUnit,
        int expectedOriginCount,
        int eligibleOriginCount,
        int attemptedOriginCount,
        int successfulOriginCount,
        int preflightExcludedOriginCount,
        int eligibleNotAttemptedOriginCount,
        int attemptedFailedOriginCount,
        int definedMetricCount,
        int undefinedMetricCount,
        int successfulUnavailableMetricCount,
        AggregateSummaryStatus summaryStatus,
        string? summaryFailureCode,
        EffectiveDescriptiveNumericContext? numericContext,
        ImmutableArray<DescriptiveNumericalDiagnostic> numericalDiagnostics,
        double? mean,
        double? minimum,
        double? maximum)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(populationIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(metricIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(numericalUnit);
        if (!Enum.IsDefined(summaryStatus)
            || expectedOriginCount < 0 || eligibleOriginCount < 0 || attemptedOriginCount < 0 || successfulOriginCount < 0
            || preflightExcludedOriginCount < 0 || eligibleNotAttemptedOriginCount < 0 || attemptedFailedOriginCount < 0
            || definedMetricCount < 0 || undefinedMetricCount < 0 || successfulUnavailableMetricCount < 0
            || eligibleOriginCount > expectedOriginCount || attemptedOriginCount > eligibleOriginCount
            || successfulOriginCount > attemptedOriginCount
            || preflightExcludedOriginCount != expectedOriginCount - eligibleOriginCount
            || eligibleNotAttemptedOriginCount != eligibleOriginCount - attemptedOriginCount
            || attemptedFailedOriginCount != attemptedOriginCount - successfulOriginCount
            || checked(definedMetricCount + undefinedMetricCount + successfulUnavailableMetricCount) != successfulOriginCount
            || checked(preflightExcludedOriginCount + eligibleNotAttemptedOriginCount + attemptedFailedOriginCount + successfulOriginCount) != expectedOriginCount
            || numericalDiagnostics.IsDefault
            || numericalDiagnostics.Length > DescriptiveExperimentExecutionResourcePolicy.MaximumDiagnosticsPerAdapterInvocation
            || mean.HasValue != minimum.HasValue || mean.HasValue != maximum.HasValue
            || (summaryStatus == AggregateSummaryStatus.Available
                && (definedMetricCount == 0 || summaryFailureCode is not null || numericContext is null || !mean.HasValue || numericalDiagnostics.IsEmpty))
            || (summaryStatus == AggregateSummaryStatus.NoDefinedValues
                && (definedMetricCount != 0 || summaryFailureCode is not null || numericContext is not null || mean.HasValue || !numericalDiagnostics.IsEmpty))
            || (summaryStatus == AggregateSummaryStatus.CalculationFailure
                && (definedMetricCount == 0 || string.IsNullOrWhiteSpace(summaryFailureCode) || numericContext is null || mean.HasValue))
            || (mean.HasValue && (!double.IsFinite(mean.Value) || !double.IsFinite(minimum!.Value) || !double.IsFinite(maximum!.Value) || minimum.Value > mean.Value || mean.Value > maximum.Value)))
        {
            throw new ArgumentException("Metric aggregate counts and summaries are inconsistent.");
        }

        PopulationIdentifier = populationIdentifier.Trim();
        MetricIdentifier = metricIdentifier.Trim();
        NumericalUnit = numericalUnit.Trim();
        ExpectedOriginCount = expectedOriginCount;
        EligibleOriginCount = eligibleOriginCount;
        AttemptedOriginCount = attemptedOriginCount;
        SuccessfulOriginCount = successfulOriginCount;
        PreflightExcludedOriginCount = preflightExcludedOriginCount;
        EligibleNotAttemptedOriginCount = eligibleNotAttemptedOriginCount;
        AttemptedFailedOriginCount = attemptedFailedOriginCount;
        DefinedMetricCount = definedMetricCount;
        UndefinedMetricCount = undefinedMetricCount;
        SuccessfulUnavailableMetricCount = successfulUnavailableMetricCount;
        SummaryStatus = summaryStatus;
        SummaryFailureCode = string.IsNullOrWhiteSpace(summaryFailureCode) ? null : summaryFailureCode.Trim();
        NumericContext = numericContext;
        NumericalDiagnostics = numericalDiagnostics;
        CoverageNumerator = definedMetricCount;
        CoverageDenominator = expectedOriginCount;
        Mean = mean;
        Minimum = minimum;
        Maximum = maximum;
    }

    public string PopulationIdentifier { get; }
    public string MetricIdentifier { get; }
    public string NumericalUnit { get; }
    public int ExpectedOriginCount { get; }
    public int EligibleOriginCount { get; }
    public int AttemptedOriginCount { get; }
    public int SuccessfulOriginCount { get; }
    public int PreflightExcludedOriginCount { get; }
    public int EligibleNotAttemptedOriginCount { get; }
    public int AttemptedFailedOriginCount { get; }
    public int DefinedMetricCount { get; }
    public int UndefinedMetricCount { get; }
    public int SuccessfulUnavailableMetricCount { get; }
    public AggregateSummaryStatus SummaryStatus { get; }
    public string? SummaryFailureCode { get; }
    public EffectiveDescriptiveNumericContext? NumericContext { get; }
    public ImmutableArray<DescriptiveNumericalDiagnostic> NumericalDiagnostics { get; }
    public int CoverageNumerator { get; }
    public int CoverageDenominator { get; }
    public double? Mean { get; }
    public double? Minimum { get; }
    public double? Maximum { get; }
}

public sealed record ConfigurationExecutionCoverage
{
    public ConfigurationExecutionCoverage(
        string experimentIdentifier,
        int expectedOriginCount,
        int eligibleOriginCount,
        int attemptedOriginCount,
        int successfulOriginCount,
        int failedOriginCount,
        int preflightExcludedOriginCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(experimentIdentifier);
        if (expectedOriginCount < 0 || eligibleOriginCount < 0 || attemptedOriginCount < 0
            || successfulOriginCount < 0 || failedOriginCount < 0 || preflightExcludedOriginCount < 0
            || eligibleOriginCount > expectedOriginCount || attemptedOriginCount > eligibleOriginCount
            || successfulOriginCount > attemptedOriginCount || failedOriginCount > attemptedOriginCount
            || checked(successfulOriginCount + failedOriginCount) != attemptedOriginCount
            || preflightExcludedOriginCount != expectedOriginCount - eligibleOriginCount)
        {
            throw new ArgumentException("Configuration coverage counts do not reconcile.");
        }

        ExperimentIdentifier = experimentIdentifier.Trim();
        ExpectedOriginCount = expectedOriginCount;
        EligibleOriginCount = eligibleOriginCount;
        AttemptedOriginCount = attemptedOriginCount;
        SuccessfulOriginCount = successfulOriginCount;
        FailedOriginCount = failedOriginCount;
        PreflightExcludedOriginCount = preflightExcludedOriginCount;
    }

    public string ExperimentIdentifier { get; }
    public int ExpectedOriginCount { get; }
    public int EligibleOriginCount { get; }
    public int AttemptedOriginCount { get; }
    public int SuccessfulOriginCount { get; }
    public int FailedOriginCount { get; }
    public int PreflightExcludedOriginCount { get; }
}

public sealed class ExecutionCoverage
{
    internal ExecutionCoverage(
        int scheduledCandidateCount,
        int commonCohortEligibleCount,
        int primaryRealizedOriginCount,
        int attemptedConfigurationCount,
        IEnumerable<ConfigurationExecutionCoverage> configurations,
        int primaryComparisonCount,
        int supplementaryComparisonCount)
    {
        ArgumentNullException.ThrowIfNull(configurations);
        Configurations = [.. configurations];
        if (scheduledCandidateCount < 0 || commonCohortEligibleCount < 0 || primaryRealizedOriginCount < 0
            || commonCohortEligibleCount > scheduledCandidateCount || primaryRealizedOriginCount > commonCohortEligibleCount
            || attemptedConfigurationCount < 0 || primaryComparisonCount < 0 || supplementaryComparisonCount < 0
            || Configurations.Length != 4
            || !Configurations.Select(item => item.ExperimentIdentifier).SequenceEqual(
                DescriptiveExperimentConfiguration.FixedMatrix.Select(item => item.ExperimentIdentifier),
                StringComparer.Ordinal)
            || Configurations.Any(item => item.ExpectedOriginCount != scheduledCandidateCount)
            || checked(Configurations.Sum(item => item.AttemptedOriginCount)) != attemptedConfigurationCount
            || primaryComparisonCount > checked(primaryRealizedOriginCount * 3)
            || supplementaryComparisonCount > checked(scheduledCandidateCount * 3))
        {
            throw new ArgumentException("Execution coverage counts are inconsistent.");
        }

        ScheduledCandidateCount = scheduledCandidateCount;
        CommonCohortEligibleCount = commonCohortEligibleCount;
        PrimaryRealizedOriginCount = primaryRealizedOriginCount;
        AttemptedConfigurationCount = attemptedConfigurationCount;
        PrimaryComparisonCount = primaryComparisonCount;
        SupplementaryComparisonCount = supplementaryComparisonCount;
    }

    public int ScheduledCandidateCount { get; }
    public int CommonCohortEligibleCount { get; }
    public int PrimaryRealizedOriginCount { get; }
    public int AttemptedConfigurationCount { get; }
    public ImmutableArray<ConfigurationExecutionCoverage> Configurations { get; }
    public int PrimaryComparisonCount { get; }
    public int SupplementaryComparisonCount { get; }
}

public sealed record ExperimentExecutionPolicyIdentity
{
    internal ExperimentExecutionPolicyIdentity(string value) =>
        Value = DescriptiveExperimentSourceReference.RequireVersionedIdentity(value, "aetherion.a2.execution-policy.v1", nameof(value));
    public string Value { get; }
}

public sealed record NumericalResultIdentity
{
    internal NumericalResultIdentity(string value) =>
        Value = DescriptiveExperimentSourceReference.RequireVersionedIdentity(value, "aetherion.a2.numerical-result.v1", nameof(value));
    public string Value { get; }
}

public sealed record ResultContentIdentity
{
    internal ResultContentIdentity(string value) =>
        Value = DescriptiveExperimentSourceReference.RequireVersionedIdentity(value, "aetherion.a2.result-content.v1", nameof(value));
    public string Value { get; }
}

public sealed class DescriptiveExperimentExecutionResult
{
    internal DescriptiveExperimentExecutionResult(
        ExperimentExecutionLifecycleStatus status,
        DescriptiveExperimentCohort cohort,
        IEnumerable<DescriptiveExperimentCandidateExecution> candidates,
        IEnumerable<PairedComparisonResult> comparisons,
        IEnumerable<DescriptiveMetricAggregate> aggregates,
        ExecutionCoverage coverage,
        NumericalDependencyEvidence? dependencyEvidence,
        ExperimentExecutionPolicyIdentity? executionPolicyIdentity,
        NumericalResultIdentity? numericalResultIdentity,
        ResultContentIdentity? resultContentIdentity,
        IEnumerable<string> failureCodes,
        Guid operationalRunIdentity)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        Cohort = cohort ?? throw new ArgumentNullException(nameof(cohort));
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(comparisons);
        ArgumentNullException.ThrowIfNull(aggregates);
        Coverage = coverage ?? throw new ArgumentNullException(nameof(coverage));
        ArgumentNullException.ThrowIfNull(failureCodes);
        Candidates = [.. candidates];
        Comparisons = [.. comparisons];
        Aggregates = [.. aggregates];
        ImmutableArray<string>.Builder failureBuilder = ImmutableArray.CreateBuilder<string>();
        foreach (string code in failureCodes)
        {
            if (failureBuilder.Count >= DescriptiveExperimentExecutionResourcePolicy.HardMaximumExecutionFailureCodes)
            {
                throw new ArgumentException("Execution failure codes exceed the bounded result limit.", nameof(failureCodes));
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(code, nameof(failureCodes));
            if (!failureBuilder.Contains(code)) failureBuilder.Add(code);
        }

        FailureCodes = failureBuilder.ToImmutable();
        bool succeeded = status is ExperimentExecutionLifecycleStatus.Completed or ExperimentExecutionLifecycleStatus.CompletedWithFailures;
        if ((succeeded && (dependencyEvidence is null || executionPolicyIdentity is null || numericalResultIdentity is null || resultContentIdentity is null))
            || (!succeeded && (executionPolicyIdentity is not null || numericalResultIdentity is not null || resultContentIdentity is not null))
            || (status == ExperimentExecutionLifecycleStatus.Completed && FailureCodes.Length != 0)
            || (status == ExperimentExecutionLifecycleStatus.CompletedWithFailures && FailureCodes.IsEmpty)
            || (status == ExperimentExecutionLifecycleStatus.Failed && FailureCodes.IsEmpty)
            || operationalRunIdentity == Guid.Empty
            || Candidates.Length != Cohort.CandidateCount
            || Candidates.Where((candidate, index) => candidate.Preflight.CandidateOrdinal != index
                || !ReferenceEquals(candidate.Preflight, Cohort.CandidateOrigins[index])).Any())
        {
            throw new ArgumentException("Experiment execution lifecycle, evidence, identities, and retained results are inconsistent.");
        }

        if (Coverage.ScheduledCandidateCount != Cohort.CandidateCount
            || Coverage.CommonCohortEligibleCount != Cohort.CommonCohortEligibleCount
            || Coverage.Configurations.Length != DescriptiveExperimentConfiguration.FixedMatrix.Length
            || (succeeded && Aggregates.Length != DescriptiveExperimentExecutionResourcePolicy.HardMaximumRetainedAggregates))
        {
            throw new ArgumentException("Execution coverage and aggregate cardinality must match the authoritative cohort.");
        }

        if (succeeded)
        {
            HashSet<(string Population, string Metric)> aggregateKeys = [];
            foreach (DescriptiveMetricAggregate aggregate in Aggregates)
            {
                if (!aggregateKeys.Add((aggregate.PopulationIdentifier, aggregate.MetricIdentifier)))
                {
                    throw new ArgumentException("Aggregate population/metric identifiers must be unique.");
                }

                int expected;
                int eligible;
                if (aggregate.PopulationIdentifier.StartsWith("configuration.", StringComparison.Ordinal))
                {
                    string experimentIdentifier = aggregate.PopulationIdentifier["configuration.".Length..];
                    int configurationIndex = Array.FindIndex(
                        DescriptiveExperimentConfiguration.FixedMatrix.ToArray(),
                        item => item.ExperimentIdentifier == experimentIdentifier);
                    if (configurationIndex < 0)
                    {
                        throw new ArgumentException("Configuration aggregate identifies an unsupported experiment.");
                    }

                    expected = Cohort.CandidateCount;
                    eligible = Cohort.CandidateOrigins.Count(candidate =>
                        candidate.Configurations[configurationIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
                }
                else
                {
                    bool primary = aggregate.PopulationIdentifier.StartsWith("PrimaryRealizedCohort.", StringComparison.Ordinal);
                    bool supplementary = aggregate.PopulationIdentifier.StartsWith("SupplementaryPairwise.", StringComparison.Ordinal);
                    if (!primary && !supplementary)
                    {
                        throw new ArgumentException("Aggregate identifies an unsupported comparison population.");
                    }

                    string pair = aggregate.PopulationIdentifier[(aggregate.PopulationIdentifier.IndexOf('.') + 1)..];
                    string[] identifiers = pair.Split("-", StringSplitOptions.RemoveEmptyEntries);
                    if (identifiers.Length != 2)
                    {
                        throw new ArgumentException("Comparison aggregate identifies an unsupported experiment pair.");
                    }

                    int referenceIndex = Array.FindIndex(DescriptiveExperimentConfiguration.FixedMatrix.ToArray(), item => item.ExperimentIdentifier == identifiers[0]);
                    int transformedIndex = Array.FindIndex(DescriptiveExperimentConfiguration.FixedMatrix.ToArray(), item => item.ExperimentIdentifier == identifiers[1]);
                    if (referenceIndex != 0 || transformedIndex < 1)
                    {
                        throw new ArgumentException("Comparison aggregate identifies an unsupported experiment pair.");
                    }

                    expected = primary ? Cohort.CommonCohortEligibleCount : Cohort.CandidateCount;
                    eligible = primary
                        ? Cohort.CommonCohortEligibleCount
                        : Cohort.CandidateOrigins.Count(candidate =>
                            candidate.Configurations[referenceIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible
                            && candidate.Configurations[transformedIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
                }

                if (aggregate.ExpectedOriginCount != expected || aggregate.EligibleOriginCount != eligible)
                {
                    throw new ArgumentException("Aggregate coverage denominator or eligibility count conflicts with its population.");
                }
            }

            int primaryRealized = 0;
            int attemptedConfigurations = 0;
            for (int candidateIndex = 0; candidateIndex < Candidates.Length; candidateIndex++)
            {
                DescriptiveExperimentCandidateExecution candidate = Candidates[candidateIndex];
                if (candidate.Preflight.CommonCohortMember && candidate.Configurations.All(configuration => configuration.Succeeded))
                {
                    primaryRealized = checked(primaryRealized + 1);
                }

                foreach (DescriptiveExperimentConfigurationExecution configuration in Candidates[candidateIndex].Configurations)
                {
                    if (configuration.Status is ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed)
                    {
                        attemptedConfigurations = checked(attemptedConfigurations + 1);
                    }

                    if (configuration.Preflight.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded
                        ? configuration.Status != ConfigurationExecutionStatus.NotAttemptedPreflightExcluded
                        : configuration.Status is not (ConfigurationExecutionStatus.Succeeded or ConfigurationExecutionStatus.Failed))
                    {
                        throw new ArgumentException("Completed execution results must reach a terminal state for every eligible configuration.", nameof(candidates));
                    }
                }
            }

            if (Coverage.PrimaryRealizedOriginCount != primaryRealized
                || Coverage.AttemptedConfigurationCount != attemptedConfigurations
                || Coverage.PrimaryComparisonCount != Comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.PrimaryRealizedCohort)
                || Coverage.SupplementaryComparisonCount != Comparisons.Count(comparison => comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise)
                || Coverage.PrimaryComparisonCount != checked(primaryRealized * 3))
            {
                throw new ArgumentException("Execution coverage does not match retained configuration outcomes.");
            }

            int[] realizedByConfiguration = new int[DescriptiveExperimentConfiguration.FixedMatrix.Length];
            int[] failedByConfiguration = new int[DescriptiveExperimentConfiguration.FixedMatrix.Length];
            for (int candidateIndex = 0; candidateIndex < Candidates.Length; candidateIndex++)
            {
                DescriptiveExperimentCandidateExecution candidate = Candidates[candidateIndex];
                for (int configurationIndex = 0; configurationIndex < candidate.Configurations.Length; configurationIndex++)
                {
                    ConfigurationExecutionStatus configurationStatus = candidate.Configurations[configurationIndex].Status;
                    if (configurationStatus == ConfigurationExecutionStatus.Succeeded) realizedByConfiguration[configurationIndex]++;
                    if (configurationStatus == ConfigurationExecutionStatus.Failed) failedByConfiguration[configurationIndex]++;
                }
            }

            foreach (DescriptiveExperimentCandidateExecution candidate in Candidates)
            {
                for (int configurationIndex = 1; configurationIndex < candidate.Configurations.Length; configurationIndex++)
                {
                    bool pairSucceeded = candidate.Configurations[0].Succeeded && candidate.Configurations[configurationIndex].Succeeded;
                    int pairComparisonCount = Comparisons.Count(comparison =>
                        comparison.Population == DescriptiveComparisonPopulation.SupplementaryPairwise
                        && comparison.CandidateOrdinal == candidate.Preflight.CandidateOrdinal
                        && comparison.TransformedExperimentIdentifier == candidate.Configurations[configurationIndex].Preflight.ExperimentIdentifier);
                    if (pairComparisonCount != (pairSucceeded ? 1 : 0))
                    {
                        throw new ArgumentException("Supplementary comparisons must match all successful configuration pairs.");
                    }
                }
            }

            for (int configurationIndex = 0; configurationIndex < DescriptiveExperimentConfiguration.FixedMatrix.Length; configurationIndex++)
            {
                DescriptiveExperimentConfiguration configuration = DescriptiveExperimentConfiguration.FixedMatrix[configurationIndex];
                ConfigurationExecutionCoverage configurationCoverage = Coverage.Configurations[configurationIndex];
                int eligible = Cohort.CandidateOrigins.Count(candidate =>
                    candidate.Configurations[configurationIndex].EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible);
                int attempted = checked(realizedByConfiguration[configurationIndex] + failedByConfiguration[configurationIndex]);
                if (configurationCoverage.ExperimentIdentifier != configuration.ExperimentIdentifier
                    || configurationCoverage.EligibleOriginCount != eligible
                    || configurationCoverage.AttemptedOriginCount != attempted
                    || configurationCoverage.SuccessfulOriginCount != realizedByConfiguration[configurationIndex]
                    || configurationCoverage.FailedOriginCount != failedByConfiguration[configurationIndex]
                    || configurationCoverage.PreflightExcludedOriginCount != Cohort.CandidateCount - eligible)
                {
                    throw new ArgumentException("Per-configuration coverage does not match retained outcomes.");
                }
            }

            HashSet<(DescriptiveComparisonPopulation Population, int CandidateOrdinal, string Transformed)> comparisonKeys = [];
            foreach (PairedComparisonResult comparison in Comparisons)
            {
                if (comparison.CandidateOrdinal >= Candidates.Length
                    || !comparisonKeys.Add((comparison.Population, comparison.CandidateOrdinal, comparison.TransformedExperimentIdentifier)))
                {
                    throw new ArgumentException("Comparison membership must be unique and reference a retained candidate.");
                }

                DescriptiveExperimentCandidateExecution candidate = Candidates[comparison.CandidateOrdinal];
                int transformedIndex = Array.FindIndex(
                    DescriptiveExperimentConfiguration.FixedMatrix.ToArray(),
                    item => item.ExperimentIdentifier == comparison.TransformedExperimentIdentifier);
                bool pairSucceeded = transformedIndex >= 0
                    && candidate.Configurations[0].Succeeded
                    && candidate.Configurations[transformedIndex].Succeeded;
                bool populationValid = comparison.Population switch
                {
                    DescriptiveComparisonPopulation.PrimaryRealizedCohort => candidate.Preflight.CommonCohortMember
                        && candidate.Configurations.All(configuration => configuration.Succeeded),
                    DescriptiveComparisonPopulation.SupplementaryPairwise => pairSucceeded,
                    _ => false,
                };
                if (!populationValid
                    || comparison.OriginSession != candidate.Preflight.ScheduledOriginDate
                    || comparison.InformationCutoffUtc != candidate.Preflight.InformationCutoffUtc
                    || comparison.FittingSupportIdentity != candidate.Preflight.FittingSupportIdentity)
                {
                    throw new ArgumentException("Comparison population membership conflicts with retained execution evidence.");
                }
            }

            bool hasConfigurationFailure = Candidates.SelectMany(candidate => candidate.Configurations)
                .Any(configuration => configuration.Status == ConfigurationExecutionStatus.Failed);
            bool hasComparisonFailure = Comparisons.SelectMany(comparison => comparison.Metrics)
                .Any(metric => metric.Status == ComparisonMetricStatus.CalculationFailure);
            bool hasAggregateFailure = Aggregates.Any(aggregate => aggregate.SummaryStatus == AggregateSummaryStatus.CalculationFailure);
            if (status == ExperimentExecutionLifecycleStatus.Completed && (hasConfigurationFailure || hasComparisonFailure || hasAggregateFailure)
                || status == ExperimentExecutionLifecycleStatus.CompletedWithFailures && !hasConfigurationFailure && !hasComparisonFailure && !hasAggregateFailure)
            {
                throw new ArgumentException("Completed lifecycle status must agree with terminal execution and comparison failures.", nameof(status));
            }
        }

        Status = status;
        DependencyEvidence = dependencyEvidence;
        ExecutionPolicyIdentity = executionPolicyIdentity;
        NumericalResultIdentity = numericalResultIdentity;
        ResultContentIdentity = resultContentIdentity;
        OperationalRunIdentity = operationalRunIdentity;
    }

    public ExperimentExecutionLifecycleStatus Status { get; }
    public bool IsTerminal => Status != ExperimentExecutionLifecycleStatus.Incomplete;
    public DescriptiveExperimentCohort Cohort { get; }
    public ImmutableArray<DescriptiveExperimentCandidateExecution> Candidates { get; }
    public ImmutableArray<PairedComparisonResult> Comparisons { get; }
    public ImmutableArray<DescriptiveMetricAggregate> Aggregates { get; }
    public ExecutionCoverage Coverage { get; }
    public NumericalDependencyEvidence? DependencyEvidence { get; }
    public ExperimentExecutionPolicyIdentity? ExecutionPolicyIdentity { get; }
    public NumericalResultIdentity? NumericalResultIdentity { get; }
    public ResultContentIdentity? ResultContentIdentity { get; }
    public ImmutableArray<string> FailureCodes { get; }
    public Guid OperationalRunIdentity { get; }
}
