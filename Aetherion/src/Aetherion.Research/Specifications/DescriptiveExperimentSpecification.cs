using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Fingerprinting;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;

namespace Aetherion.Research.Specifications;

public enum DescriptiveExperimentAdmissionMode
{
    StrictPointInTime = 0,
    Retrospective = 1,
}

public sealed record DescriptiveExperimentSourceReference
{
    public DescriptiveExperimentSourceReference(
        string historicalImportId,
        string contentFingerprint,
        string sourceChecksumSha256,
        Instrument instrument,
        string sourceIdentifier,
        string datasetIdentifier,
        string priceBasisIdentifier,
        PriceAdjustmentPolicy priceAdjustmentPolicy,
        string? adjustmentMethodology,
        string availabilityPolicyIdentifier,
        bool historicalEvidenceIndependentlyVerified,
        string? sourceRevisionIdentifier = null,
        DateTimeOffset? sourceRetrievedAtUtc = null)
    {
        HistoricalImportId = RequireText(historicalImportId, nameof(historicalImportId));
        if (HistoricalImportId.Length != 39
            || !HistoricalImportId.StartsWith("import-", StringComparison.Ordinal)
            || HistoricalImportId.AsSpan(7).ToString().Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Historical import identifier must use the verified A1 import-id format.", nameof(historicalImportId));
        }

        ContentFingerprint = RequireText(contentFingerprint, nameof(contentFingerprint));
        const string fingerprintPrefix = "aetherion.a1.historical-import.v1:";
        if (!ContentFingerprint.StartsWith(fingerprintPrefix, StringComparison.Ordinal)
            || ContentFingerprint.Length != fingerprintPrefix.Length + 64
            || ContentFingerprint[fingerprintPrefix.Length..].Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Content fingerprint must use the existing A1 schema-v1 SHA-256 identity.", nameof(contentFingerprint));
        }

        SourceChecksumSha256 = RequireLowerSha256(sourceChecksumSha256, nameof(sourceChecksumSha256));
        ArgumentNullException.ThrowIfNull(instrument);
        Instrument = instrument;
        SourceIdentifier = RequireText(sourceIdentifier, nameof(sourceIdentifier));
        DatasetIdentifier = RequireText(datasetIdentifier, nameof(datasetIdentifier));
        PriceBasisIdentifier = RequireText(priceBasisIdentifier, nameof(priceBasisIdentifier));
        if (!Enum.IsDefined(priceAdjustmentPolicy) || priceAdjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(priceAdjustmentPolicy));
        }

        PriceAdjustmentPolicy = priceAdjustmentPolicy;
        AdjustmentMethodology = string.IsNullOrWhiteSpace(adjustmentMethodology) ? null : adjustmentMethodology.Trim();
        if (priceAdjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined && AdjustmentMethodology is null)
        {
            throw new ArgumentException("Provider-defined price adjustment requires its methodology.", nameof(adjustmentMethodology));
        }

        if (priceAdjustmentPolicy != PriceAdjustmentPolicy.ProviderDefined && AdjustmentMethodology is not null)
        {
            throw new ArgumentException("Adjustment methodology is valid only for provider-defined adjustment.", nameof(adjustmentMethodology));
        }

        AvailabilityPolicyIdentifier = RequireText(availabilityPolicyIdentifier, nameof(availabilityPolicyIdentifier));
        HistoricalEvidenceIndependentlyVerified = historicalEvidenceIndependentlyVerified;
        SourceRevisionIdentifier = string.IsNullOrWhiteSpace(sourceRevisionIdentifier) ? null : RequireText(sourceRevisionIdentifier, nameof(sourceRevisionIdentifier));
        if (sourceRetrievedAtUtc.HasValue
            && (sourceRetrievedAtUtc.Value == default || sourceRetrievedAtUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Source retrieval time must be a non-default UTC timestamp.", nameof(sourceRetrievedAtUtc));
        }

        SourceRetrievedAtUtc = sourceRetrievedAtUtc;
    }

    public string HistoricalImportId { get; }
    public string ContentFingerprint { get; }
    public string SourceChecksumSha256 { get; }
    public Instrument Instrument { get; }
    public string SourceIdentifier { get; }
    public string DatasetIdentifier { get; }
    public string PriceBasisIdentifier { get; }
    public PriceAdjustmentPolicy PriceAdjustmentPolicy { get; }
    public string? AdjustmentMethodology { get; }
    public string AvailabilityPolicyIdentifier { get; }
    public bool HistoricalEvidenceIndependentlyVerified { get; }
    public string? SourceRevisionIdentifier { get; }
    public DateTimeOffset? SourceRetrievedAtUtc { get; }

    internal static string RequireText(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 512 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must contain at most 512 non-control characters.", parameterName);
        }

        return normalized;
    }

    internal static string RequireLowerSha256(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Length != 64 || value.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Value must be lowercase SHA-256 hexadecimal.", parameterName);
        }

        return value;
    }

    internal static string RequireVersionedIdentity(string value, string schemaIdentifier, string parameterName)
    {
        string normalized = RequireText(value, parameterName);
        string prefix = schemaIdentifier + ":";
        if (!normalized.StartsWith(prefix, StringComparison.Ordinal)
            || normalized.Length != prefix.Length + 64
            || normalized[prefix.Length..].Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Value must use the expected schema prefix and lowercase SHA-256 digest.", parameterName);
        }

        return normalized;
    }
}

public sealed record DescriptiveExperimentOriginSchedule
{
    public DescriptiveExperimentOriginSchedule(DateOnly startDateInclusive, DateOnly endDateInclusive, int scheduledSessionStride)
    {
        if (startDateInclusive == default || endDateInclusive == default || endDateInclusive < startDateInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(endDateInclusive), "The inclusive date range must be valid and ascending.");
        }

        if (scheduledSessionStride <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scheduledSessionStride));
        }

        StartDateInclusive = startDateInclusive;
        EndDateInclusive = endDateInclusive;
        ScheduledSessionStride = scheduledSessionStride;
    }

    public DateOnly StartDateInclusive { get; }
    public DateOnly EndDateInclusive { get; }
    public int ScheduledSessionStride { get; }
}

public sealed record DescriptiveExperimentResourcePolicy
{
    public const int HardMaximumCandidateOrigins = 2_000;
    public const int HardMaximumConfigurationPreflightRecords = 8_000;
    public const int HardMaximumExceptionalClosureEntries = 1_024;
    public const int HardMaximumScheduledSessions = 25_000;
    public const int HardMaximumCalendarDateTraversal = 36_600;
    public const int HardMaximumPreparedObservations = 100_000;
    public const int FixedConfigurationCount = 4;

    public DescriptiveExperimentResourcePolicy(
        int maximumCandidateOrigins = HardMaximumCandidateOrigins,
        int maximumConfigurationPreflightRecords = HardMaximumConfigurationPreflightRecords,
        int maximumExceptionalClosureEntries = HardMaximumExceptionalClosureEntries,
        int maximumScheduledSessions = HardMaximumScheduledSessions,
        int maximumCalendarDateTraversal = HardMaximumCalendarDateTraversal,
        int maximumPreparedObservations = HardMaximumPreparedObservations)
    {
        ValidateBound(maximumCandidateOrigins, 1, HardMaximumCandidateOrigins, nameof(maximumCandidateOrigins));
        ValidateBound(maximumConfigurationPreflightRecords, FixedConfigurationCount, HardMaximumConfigurationPreflightRecords, nameof(maximumConfigurationPreflightRecords));
        ValidateBound(maximumExceptionalClosureEntries, 0, HardMaximumExceptionalClosureEntries, nameof(maximumExceptionalClosureEntries));
        ValidateBound(maximumScheduledSessions, 1, HardMaximumScheduledSessions, nameof(maximumScheduledSessions));
        ValidateBound(maximumCalendarDateTraversal, 1, HardMaximumCalendarDateTraversal, nameof(maximumCalendarDateTraversal));
        ValidateBound(maximumPreparedObservations, 1, HardMaximumPreparedObservations, nameof(maximumPreparedObservations));
        MaximumCandidateOrigins = maximumCandidateOrigins;
        MaximumConfigurationPreflightRecords = maximumConfigurationPreflightRecords;
        MaximumExceptionalClosureEntries = maximumExceptionalClosureEntries;
        MaximumScheduledSessions = maximumScheduledSessions;
        MaximumCalendarDateTraversal = maximumCalendarDateTraversal;
        MaximumPreparedObservations = maximumPreparedObservations;
    }

    public static DescriptiveExperimentResourcePolicy Default { get; } = new();

    public int MaximumCandidateOrigins { get; }
    public int MaximumConfigurationPreflightRecords { get; }
    public int MaximumExceptionalClosureEntries { get; }
    public int MaximumScheduledSessions { get; }
    public int MaximumCalendarDateTraversal { get; }
    public int MaximumPreparedObservations { get; }

    public bool IsNoGreaterThan(DescriptiveExperimentResourcePolicy limit) =>
        MaximumCandidateOrigins <= limit.MaximumCandidateOrigins
        && MaximumConfigurationPreflightRecords <= limit.MaximumConfigurationPreflightRecords
        && MaximumExceptionalClosureEntries <= limit.MaximumExceptionalClosureEntries
        && MaximumScheduledSessions <= limit.MaximumScheduledSessions
        && MaximumCalendarDateTraversal <= limit.MaximumCalendarDateTraversal
        && MaximumPreparedObservations <= limit.MaximumPreparedObservations;

    private static void ValidateBound(int value, int minimum, int maximum, string parameterName)
    {
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"Value must be between {minimum.ToString(CultureInfo.InvariantCulture)} and {maximum.ToString(CultureInfo.InvariantCulture)}.");
        }
    }
}

public sealed record DescriptiveExperimentNumericSettings
{
    public const string RejectMissingValuePolicyIdentifier = "tensorspace.core.data.missing-value-policy.reject-missing.v1";
    public const string AllowMissingValuePolicyIdentifier = "tensorspace.core.data.missing-value-policy.allow-missing.v1";
    public const string RejectInfiniteValuePolicyIdentifier = "tensorspace.core.data.infinite-value-policy.reject-infinity.v1";
    public const string AllowInfiniteValuePolicyIdentifier = "tensorspace.core.data.infinite-value-policy.allow-infinity.v1";
    public const long BytesPerMegabyte = 1_048_576;

    public DescriptiveExperimentNumericSettings(
        int? randomSeed,
        double absoluteTolerance,
        double relativeTolerance,
        string missingValuePolicyIdentifier,
        string infiniteValuePolicyIdentifier,
        long maximumWorkUnits,
        long maximumMemoryBytes,
        long maximumExecutionMilliseconds)
    {
        if (!double.IsFinite(absoluteTolerance) || absoluteTolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteTolerance));
        }

        if (!double.IsFinite(relativeTolerance) || relativeTolerance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeTolerance));
        }

        if (maximumWorkUnits is <= 0 or > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWorkUnits), "Work units must fit TensorSpace NumericBudget.MaxIterations.");
        }

        if (maximumMemoryBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes));
        }

        long memoryMegabytes = maximumMemoryBytes / BytesPerMegabyte;
        if (memoryMegabytes is < 1 or > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMemoryBytes), "Memory must convert to at least one and at most Int32.MaxValue whole MiB.");
        }

        long maximumRepresentableMilliseconds = TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond;
        if (maximumExecutionMilliseconds is <= 0 || maximumExecutionMilliseconds > maximumRepresentableMilliseconds)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumExecutionMilliseconds), "Execution time must fit a positive TimeSpan value in whole milliseconds.");
        }

        RandomSeed = randomSeed;
        AbsoluteTolerance = absoluteTolerance;
        RelativeTolerance = relativeTolerance;
        MissingValuePolicyIdentifier = ValidateMissingValuePolicy(missingValuePolicyIdentifier);
        InfiniteValuePolicyIdentifier = ValidateInfiniteValuePolicy(infiniteValuePolicyIdentifier);
        MaximumWorkUnits = maximumWorkUnits;
        MaximumMemoryBytes = maximumMemoryBytes;
        MaximumExecutionMilliseconds = maximumExecutionMilliseconds;
        TensorSpaceMaximumIterations = (int)maximumWorkUnits;
        TensorSpaceMaximumMemoryMegabytes = (int)memoryMegabytes;
        EffectiveMaximumMemoryBytes = checked(memoryMegabytes * BytesPerMegabyte);
        TensorSpaceMaximumWallClockTime = TimeSpan.FromTicks(checked(maximumExecutionMilliseconds * TimeSpan.TicksPerMillisecond));
    }

    public int? RandomSeed { get; }
    public double AbsoluteTolerance { get; }
    public double RelativeTolerance { get; }
    public string MissingValuePolicyIdentifier { get; }
    public string InfiniteValuePolicyIdentifier { get; }
    public long MaximumWorkUnits { get; }
    public long MaximumMemoryBytes { get; }
    public long MaximumExecutionMilliseconds { get; }
    public int TensorSpaceMaximumIterations { get; }
    public int TensorSpaceMaximumMemoryMegabytes { get; }
    public long EffectiveMaximumMemoryBytes { get; }
    public TimeSpan TensorSpaceMaximumWallClockTime { get; }

    public NumericContext CreateNumericContext(CancellationToken cancellationToken = default) => new(
        seed: RandomSeed,
        relativeTolerance: RelativeTolerance,
        absoluteTolerance: AbsoluteTolerance,
        budget: new NumericBudget(
            TensorSpaceMaximumIterations,
            TensorSpaceMaximumMemoryMegabytes,
            TensorSpaceMaximumWallClockTime),
        missingValuePolicy: MissingValuePolicyIdentifier switch
        {
            RejectMissingValuePolicyIdentifier => MissingValuePolicy.RejectMissing,
            AllowMissingValuePolicyIdentifier => MissingValuePolicy.AllowMissing,
            _ => throw new InvalidOperationException("The validated missing-value policy is unsupported."),
        },
        infiniteValuePolicy: InfiniteValuePolicyIdentifier switch
        {
            RejectInfiniteValuePolicyIdentifier => InfiniteValuePolicy.RejectInfinity,
            AllowInfiniteValuePolicyIdentifier => InfiniteValuePolicy.AllowInfinity,
            _ => throw new InvalidOperationException("The validated infinite-value policy is unsupported."),
        },
        cancellationToken: cancellationToken);

    private static string ValidateMissingValuePolicy(string value)
    {
        string normalized = DescriptiveExperimentSourceReference.RequireText(value, nameof(value));
        return normalized is RejectMissingValuePolicyIdentifier or AllowMissingValuePolicyIdentifier
            ? normalized
            : throw new ArgumentException("Unsupported TensorSpace T5 missing-value policy identifier.", nameof(value));
    }

    private static string ValidateInfiniteValuePolicy(string value)
    {
        string normalized = DescriptiveExperimentSourceReference.RequireText(value, nameof(value));
        return normalized is RejectInfiniteValuePolicyIdentifier or AllowInfiniteValuePolicyIdentifier
            ? normalized
            : throw new ArgumentException("Unsupported TensorSpace T5 infinite-value policy identifier.", nameof(value));
    }
}

public sealed record DescriptiveExperimentConfiguration
{
    public DescriptiveExperimentConfiguration(string experimentIdentifier, SignalTransformationConfiguration transformation)
    {
        ExperimentIdentifier = DescriptiveExperimentSourceReference.RequireText(experimentIdentifier, nameof(experimentIdentifier));
        ArgumentNullException.ThrowIfNull(transformation);
        Transformation = transformation;
        RequiredWarmupObservationCount = transformation.RequiredWarmupObservationCount(ObservationWindowPolicy.RollingObservationCount);
    }

    public string ExperimentIdentifier { get; }
    public SignalTransformationConfiguration Transformation { get; }
    public int RequiredWarmupObservationCount { get; }

    public static ImmutableArray<DescriptiveExperimentConfiguration> FixedMatrix { get; } =
    [
        new("E01", SignalTransformationConfiguration.Identity),
        new("E02", SignalTransformationConfiguration.TrailingSimpleMovingAverage(2)),
        new("E03", SignalTransformationConfiguration.TrailingSimpleMovingAverage(3)),
        new("E04", SignalTransformationConfiguration.TrailingSimpleMovingAverage(5)),
    ];
}

public sealed record NumericalDependencyBaseline
{
    public const string AcceptedTensorSpaceT5SourceCommit = "499e2dff34637386bdea82663d0871fe08fe6392";
    public const string AcceptedBuildTimeSourceEvidenceProvenance = "aetherion.tensorspace.accepted-build-baseline.inherited.v1";
    public const bool AcceptedBuildTimeSourceWorkingTreeClean = true;

    public NumericalDependencyBaseline(
        string sourceCommit,
        string corePackageArchiveSha256,
        string signalProcessingPackageArchiveSha256)
    {
        SourceCommit = DescriptiveExperimentSourceReference.RequireText(sourceCommit, nameof(sourceCommit));
        if (SourceCommit.Length != 40 || SourceCommit.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Source commit must be a lowercase Git SHA-1 identity.", nameof(sourceCommit));
        }

        CorePackageArchiveSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(corePackageArchiveSha256, nameof(corePackageArchiveSha256));
        SignalProcessingPackageArchiveSha256 = DescriptiveExperimentSourceReference.RequireLowerSha256(signalProcessingPackageArchiveSha256, nameof(signalProcessingPackageArchiveSha256));
    }

    public string SourceCommit { get; }
    public string CorePackageIdentity => "TensorSpace.Core/1.0.0";
    public string SignalProcessingPackageIdentity => "TensorSpace.SignalProcessing/1.0.0";
    public string CorePackageArchiveSha256 { get; }
    public string SignalProcessingPackageArchiveSha256 { get; }
    public string CoreAssemblySha256 => "d8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525";
    public string SignalProcessingAssemblySha256 => "3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7";

    public static NumericalDependencyBaseline AcceptedTensorSpaceT5 { get; } = new(
        AcceptedTensorSpaceT5SourceCommit,
        "b6ec08f72388552a85ae23bc85ae2c05e2f86142417ff421ae5927d5760fe74f",
        "a486d219c990be2a7fd2b562dc003b6ac326ce5608558b1782abc059f739e642");
}

public sealed record DirectionClassificationPolicy
{
    public const string InitialIdentifier = "aetherion.a2.direction-classification.numeric-deadband.v1";
    public const int InitialVersion = 1;
    public const double InitialAbsoluteTolerance = 0d;
    public const double InitialRelativeTolerance = 1e-10;

    public DirectionClassificationPolicy(
        string identifier = InitialIdentifier,
        int version = InitialVersion,
        double absoluteTolerance = InitialAbsoluteTolerance,
        double relativeTolerance = InitialRelativeTolerance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        if (!string.Equals(identifier.Trim(), InitialIdentifier, StringComparison.Ordinal))
        {
            throw new ArgumentException("Unsupported direction-classification policy identifier.", nameof(identifier));
        }

        if (version != InitialVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Unsupported direction-classification policy version.");
        }

        if (!double.IsFinite(absoluteTolerance) || absoluteTolerance < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteTolerance));
        }

        if (!double.IsFinite(relativeTolerance) || relativeTolerance < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeTolerance));
        }

        if (absoluteTolerance != InitialAbsoluteTolerance || relativeTolerance != InitialRelativeTolerance)
        {
            throw new ArgumentException("Direction-classification tolerances are frozen for policy version 1.");
        }

        Identifier = InitialIdentifier;
        Version = InitialVersion;
        AbsoluteTolerance = InitialAbsoluteTolerance;
        RelativeTolerance = InitialRelativeTolerance;
    }

    public static DirectionClassificationPolicy Initial { get; } = new();

    public string Identifier { get; }

    public int Version { get; }

    public double AbsoluteTolerance { get; }

    public double RelativeTolerance { get; }
}

public sealed class DescriptiveExperimentSpecification
{
    public const string LegacySchemaIdentifier = "aetherion.a2.descriptive-experiment-specification.v1";
    public const int LegacySchemaVersion = 1;
    public const string CurrentSchemaIdentifier = "aetherion.a2.descriptive-experiment-specification.v2";
    public const int CurrentSchemaVersion = 2;
    public const string ExperimentFamilyIdentifier = "aetherion.a2.descriptive-transformation-comparison.v1";
    public const string ResearchQuestionIdentifier = "Q1";
    public const string ExperimentPurposeIdentifier = "descriptive";
    public const int FittingObservationCount = 126;
    public const string FixedPriceBasisIdentifier = "NormalizedAdjustedClose";
    public const string CommonCohortPolicyIdentifier = "aetherion.a2.common-four-configuration-cohort.v1";
    public const string DefaultDeterministicResultPolicyIdentifier = "aetherion.a2.deterministic-results.v1";
    public const string StrictOriginCutoffPolicyIdentifier = "aetherion.a2.strict-origin-availability-cutoff.v1";
    public const string RetrospectiveNullCutoffPolicyIdentifier = "aetherion.a2.retrospective-null-cutoff.v1";

    private static readonly ImmutableArray<(string Identifier, int Version)> MetricInventory =
    [
        ("aetherion.descriptive.signal.observation-count.v1", 1),
        ("aetherion.descriptive.signal.minimum.v1", 1),
        ("aetherion.descriptive.signal.maximum.v1", 1),
        ("aetherion.descriptive.signal.mean.v1", 1),
        ("aetherion.descriptive.signal.standard-deviation.population.v1", 1),
        ("aetherion.descriptive.signal.net-change.v1", 1),
        ("aetherion.descriptive.signal.first-difference.v1", 1),
        ("aetherion.descriptive.signal.second-difference.v1", 1),
        ("aetherion.descriptive.signal.mean-absolute-first-difference.v1", 1),
        ("aetherion.descriptive.signal.mean-absolute-second-difference.v1", 1),
        ("aetherion.descriptive.signal.rms-first-difference.v1", 1),
        ("aetherion.descriptive.signal.rms-second-difference.v1", 1),
        ("aetherion.descriptive.residual.mean.v1", 1),
        ("aetherion.descriptive.residual.mean-absolute.v1", 1),
        ("aetherion.descriptive.residual.rms.v1", 1),
        ("aetherion.descriptive.residual.maximum-absolute.v1", 1),
        ("aetherion.descriptive.comparison.roughness-ratio.v1", 1),
        ("aetherion.descriptive.comparison.roughness-reduction.v1", 1),
        ("aetherion.descriptive.comparison.net-change-difference.v1", 1),
        ("aetherion.descriptive.comparison.first-difference-direction-agreement.v1", 1),
    ];

    public DescriptiveExperimentSpecification(
        DescriptiveExperimentSourceReference source,
        DescriptiveExperimentAdmissionMode admissionMode,
        string originCutoffPolicyIdentifier,
        string calendarIdentifier,
        string calendarVersion,
        IEnumerable<DateOnly> exceptionalCalendarClosures,
        ObservationGapPolicy missingSessionPolicy,
        bool acceptQualityWarnings,
        DescriptiveExperimentOriginSchedule originSchedule,
        DescriptiveExperimentResourcePolicy resourcePolicy,
        DescriptiveExperimentNumericSettings numericSettings,
        IEnumerable<DescriptiveExperimentConfiguration>? configurations = null,
        NumericalDependencyBaseline? numericalDependency = null,
        string cohortPolicyIdentifier = CommonCohortPolicyIdentifier,
        int cohortPolicyVersion = 1,
        string deterministicResultPolicyIdentifier = DefaultDeterministicResultPolicyIdentifier,
        int deterministicResultPolicyVersion = 1,
        DirectionClassificationPolicy? directionClassificationPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!Enum.IsDefined(admissionMode) || !Enum.IsDefined(missingSessionPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(admissionMode));
        }

        Source = source;
        AdmissionMode = admissionMode;
        OriginCutoffPolicyIdentifier = DescriptiveExperimentSourceReference.RequireText(originCutoffPolicyIdentifier, nameof(originCutoffPolicyIdentifier));
        string expectedCutoffPolicy = admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
            ? StrictOriginCutoffPolicyIdentifier
            : RetrospectiveNullCutoffPolicyIdentifier;
        if (OriginCutoffPolicyIdentifier != expectedCutoffPolicy)
        {
            throw new ArgumentException("The cutoff policy must preserve the accepted strict or retrospective A2.1.0 convention.", nameof(originCutoffPolicyIdentifier));
        }
        CalendarIdentifier = DescriptiveExperimentSourceReference.RequireText(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = DescriptiveExperimentSourceReference.RequireText(calendarVersion, nameof(calendarVersion));
        ArgumentNullException.ThrowIfNull(exceptionalCalendarClosures);
        ImmutableArray<DateOnly>.Builder closures = ImmutableArray.CreateBuilder<DateOnly>();
        foreach (DateOnly closure in exceptionalCalendarClosures)
        {
            if (closures.Count >= DescriptiveExperimentResourcePolicy.HardMaximumExceptionalClosureEntries)
            {
                throw new ArgumentException("Exceptional closure entries exceed the hard limit.", nameof(exceptionalCalendarClosures));
            }

            if (closure == default || closures.Contains(closure))
            {
                throw new ArgumentException("Exceptional closures must be valid and unique.", nameof(exceptionalCalendarClosures));
            }

            closures.Add(closure);
        }

        ExceptionalCalendarClosures = closures.Order().ToImmutableArray();
        MissingSessionPolicy = missingSessionPolicy;
        AcceptQualityWarnings = acceptQualityWarnings;
        ArgumentNullException.ThrowIfNull(originSchedule);
        OriginSchedule = originSchedule;
        ArgumentNullException.ThrowIfNull(resourcePolicy);
        ResourcePolicy = resourcePolicy;
        ArgumentNullException.ThrowIfNull(numericSettings);
        NumericSettings = numericSettings;
        Configurations = ValidateConfigurations(configurations);
        NumericalDependency = numericalDependency ?? NumericalDependencyBaseline.AcceptedTensorSpaceT5;
        if (NumericalDependency.SourceCommit != NumericalDependencyBaseline.AcceptedTensorSpaceT5SourceCommit)
        {
            throw new ArgumentException("Numerical execution requires the accepted TensorSpace T5 source implementation.", nameof(numericalDependency));
        }

        CohortPolicyIdentifier = DescriptiveExperimentSourceReference.RequireText(cohortPolicyIdentifier, nameof(cohortPolicyIdentifier));
        if (CohortPolicyIdentifier != CommonCohortPolicyIdentifier || cohortPolicyVersion != 1)
        {
            throw new ArgumentException("Unsupported common-cohort policy identifier or version.", nameof(cohortPolicyIdentifier));
        }

        CohortPolicyVersion = cohortPolicyVersion;
        DeterministicResultPolicyIdentifier = DescriptiveExperimentSourceReference.RequireText(deterministicResultPolicyIdentifier, nameof(deterministicResultPolicyIdentifier));
        if (DeterministicResultPolicyIdentifier != DefaultDeterministicResultPolicyIdentifier || deterministicResultPolicyVersion != 1)
        {
            throw new ArgumentException("Unsupported deterministic-result policy identifier or version.", nameof(deterministicResultPolicyIdentifier));
        }

        DeterministicResultPolicyVersion = deterministicResultPolicyVersion;
        DirectionClassificationPolicy = directionClassificationPolicy
            ?? global::Aetherion.Research.Specifications.DirectionClassificationPolicy.Initial;
        if (Source.PriceBasisIdentifier != FixedPriceBasisIdentifier)
        {
            throw new ArgumentException("The initial experiment requires the normalized adjusted-close price basis.", nameof(source));
        }

        if (ExceptionalCalendarClosures.Length > ResourcePolicy.MaximumExceptionalClosureEntries)
        {
            throw new ArgumentException("Exceptional closures exceed the declared resource policy.", nameof(exceptionalCalendarClosures));
        }

        SpecificationIdentity = CalculateIdentity();
    }

    public string SchemaIdentifier => CurrentSchemaIdentifier;
    public int SchemaVersion => CurrentSchemaVersion;
    public DescriptiveExperimentSourceReference Source { get; }
    public DescriptiveExperimentAdmissionMode AdmissionMode { get; }
    public string OriginCutoffPolicyIdentifier { get; }
    public string CalendarIdentifier { get; }
    public string CalendarVersion { get; }
    public ImmutableArray<DateOnly> ExceptionalCalendarClosures { get; }
    public ObservationGapPolicy MissingSessionPolicy { get; }
    public bool AcceptQualityWarnings { get; }
    public DescriptiveExperimentOriginSchedule OriginSchedule { get; }
    public DescriptiveExperimentResourcePolicy ResourcePolicy { get; }
    public DescriptiveExperimentNumericSettings NumericSettings { get; }
    public ImmutableArray<DescriptiveExperimentConfiguration> Configurations { get; }
    public NumericalDependencyBaseline NumericalDependency { get; }
    public string CohortPolicyIdentifier { get; }
    public int CohortPolicyVersion { get; }
    public string DeterministicResultPolicyIdentifier { get; }
    public int DeterministicResultPolicyVersion { get; }
    public DirectionClassificationPolicy DirectionClassificationPolicy { get; }
    public ImmutableArray<(string Identifier, int Version)> RequiredMetricIdentities => MetricInventory;
    public string SpecificationIdentity { get; }

    private static ImmutableArray<DescriptiveExperimentConfiguration> ValidateConfigurations(
        IEnumerable<DescriptiveExperimentConfiguration>? supplied)
    {
        if (supplied is null)
        {
            return DescriptiveExperimentConfiguration.FixedMatrix;
        }

        ImmutableArray<DescriptiveExperimentConfiguration>.Builder items = ImmutableArray.CreateBuilder<DescriptiveExperimentConfiguration>(4);
        foreach (DescriptiveExperimentConfiguration configuration in supplied)
        {
            if (items.Count >= 4)
            {
                throw new ArgumentException("The controlled experiment matrix contains exactly four configurations.", nameof(supplied));
            }

            ArgumentNullException.ThrowIfNull(configuration);
            items.Add(configuration);
        }

        if (items.Count != 4)
        {
            throw new ArgumentException("The controlled experiment matrix contains exactly four configurations.", nameof(supplied));
        }

        for (int index = 0; index < items.Count; index++)
        {
            DescriptiveExperimentConfiguration expected = DescriptiveExperimentConfiguration.FixedMatrix[index];
            DescriptiveExperimentConfiguration actual = items[index];
            if (actual.ExperimentIdentifier != expected.ExperimentIdentifier
                || actual.Transformation.ConfigurationIdentity != expected.Transformation.ConfigurationIdentity
                || actual.RequiredWarmupObservationCount != expected.RequiredWarmupObservationCount)
            {
                throw new ArgumentException("The supplied matrix must match the canonical E01-E04 order and transformations.", nameof(supplied));
            }
        }

        return items.ToImmutable();
    }

    private string CalculateIdentity()
    {
        StringBuilder builder = new();
        builder.Append("{\"canonicalization\":\"a2-json-v1\",\"family\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, ExperimentFamilyIdentifier);
        builder.Append(",\"researchQuestion\":\"Q1\",\"purpose\":\"descriptive\",\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, SchemaIdentifier);
         builder.Append(",\"version\":2,\"source\":{");
        AppendString(builder, "importId", Source.HistoricalImportId, comma: false);
        AppendString(builder, "contentFingerprint", Source.ContentFingerprint);
        AppendString(builder, "sourceChecksum", Source.SourceChecksumSha256);
        AppendString(builder, "instrumentId", Source.Instrument.InstrumentId);
        AppendString(builder, "symbol", Source.Instrument.Symbol);
        AppendString(builder, "exchange", Source.Instrument.Exchange);
        AppendString(builder, "currency", Source.Instrument.Currency);
        AppendString(builder, "assetType", Source.Instrument.AssetType.ToString());
        AppendString(builder, "sourceIdentifier", Source.SourceIdentifier);
        AppendString(builder, "datasetIdentifier", Source.DatasetIdentifier);
        AppendString(builder, "priceBasis", Source.PriceBasisIdentifier);
        AppendString(builder, "priceAdjustmentPolicy", Source.PriceAdjustmentPolicy.ToString());
        AppendNullableString(builder, "adjustmentMethodology", Source.AdjustmentMethodology);
        AppendString(builder, "availabilityPolicy", Source.AvailabilityPolicyIdentifier);
        AppendBoolean(builder, "independentlyVerified", Source.HistoricalEvidenceIndependentlyVerified);
        AppendNullableString(builder, "sourceRevisionIdentifier", Source.SourceRevisionIdentifier);
        AppendNullableString(builder, "sourceRetrievedAtUtc", Source.SourceRetrievedAtUtc.HasValue
            ? CanonicalJsonEncoding.FormatUtcTimestamp(Source.SourceRetrievedAtUtc.Value)
            : null);
        builder.Append("},\"admission\":{");
        AppendString(builder, "mode", AdmissionMode.ToString(), comma: false);
        AppendString(builder, "cutoffPolicy", OriginCutoffPolicyIdentifier);
        AppendString(builder, "gapPolicy", MissingSessionPolicy.ToString());
        AppendBoolean(builder, "acceptQualityWarnings", AcceptQualityWarnings);
        AppendString(builder, "calendarIdentifier", CalendarIdentifier);
        AppendString(builder, "calendarVersion", CalendarVersion);
        builder.Append(",\"exceptionalClosures\":[");
        for (int index = 0; index < ExceptionalCalendarClosures.Length; index++)
        {
            if (index > 0) builder.Append(',');
            CanonicalJsonEncoding.AppendStringLiteral(builder, ExceptionalCalendarClosures[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        builder.Append("]},\"schedule\":{");
        AppendString(builder, "start", OriginSchedule.StartDateInclusive.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), comma: false);
        AppendString(builder, "end", OriginSchedule.EndDateInclusive.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AppendNumber(builder, "stride", OriginSchedule.ScheduledSessionStride);
        builder.Append("},\"controls\":{\"fittingCount\":126,\"configurations\":[");
        for (int index = 0; index < Configurations.Length; index++)
        {
            if (index > 0) builder.Append(',');
            DescriptiveExperimentConfiguration configuration = Configurations[index];
            builder.Append('{');
            AppendString(builder, "id", configuration.ExperimentIdentifier, comma: false);
            AppendString(builder, "configurationIdentity", configuration.Transformation.ConfigurationIdentity);
            AppendNumber(builder, "warmup", configuration.RequiredWarmupObservationCount);
            builder.Append('}');
        }

        builder.Append("],\"metrics\":[");
        for (int index = 0; index < MetricInventory.Length; index++)
        {
            if (index > 0) builder.Append(',');
            builder.Append('{');
            AppendString(builder, "id", MetricInventory[index].Identifier, comma: false);
            AppendNumber(builder, "version", MetricInventory[index].Version);
            builder.Append('}');
        }

        builder.Append("]},\"numeric\":{");
        AppendNullableNumber(builder, "seed", NumericSettings.RandomSeed, comma: false);
        AppendRawNumber(builder, "absoluteTolerance", NumericSettings.AbsoluteTolerance.ToString("R", CultureInfo.InvariantCulture));
        AppendRawNumber(builder, "relativeTolerance", NumericSettings.RelativeTolerance.ToString("R", CultureInfo.InvariantCulture));
        AppendString(builder, "missingPolicy", NumericSettings.MissingValuePolicyIdentifier);
        AppendString(builder, "infinitePolicy", NumericSettings.InfiniteValuePolicyIdentifier);
        AppendNumber(builder, "maximumWorkUnits", NumericSettings.MaximumWorkUnits);
        AppendNumber(builder, "maximumMemoryBytes", NumericSettings.MaximumMemoryBytes);
        AppendNumber(builder, "maximumExecutionMilliseconds", NumericSettings.MaximumExecutionMilliseconds);
        builder.Append("},\"resources\":{");
        AppendNumber(builder, "maximumCandidateOrigins", ResourcePolicy.MaximumCandidateOrigins, comma: false);
        AppendNumber(builder, "maximumConfigurationPreflightRecords", ResourcePolicy.MaximumConfigurationPreflightRecords);
        AppendNumber(builder, "maximumExceptionalClosureEntries", ResourcePolicy.MaximumExceptionalClosureEntries);
        AppendNumber(builder, "maximumScheduledSessions", ResourcePolicy.MaximumScheduledSessions);
        AppendNumber(builder, "maximumCalendarDateTraversal", ResourcePolicy.MaximumCalendarDateTraversal);
        AppendNumber(builder, "maximumPreparedObservations", ResourcePolicy.MaximumPreparedObservations);
        builder.Append("},\"policies\":{");
        AppendString(builder, "cohortIdentifier", CohortPolicyIdentifier, comma: false);
        AppendNumber(builder, "cohortVersion", CohortPolicyVersion);
        AppendString(builder, "deterministicResultIdentifier", DeterministicResultPolicyIdentifier);
        AppendNumber(builder, "deterministicResultVersion", DeterministicResultPolicyVersion);
        builder.Append("},\"directionClassification\":{");
        AppendString(builder, "identifier", DirectionClassificationPolicy.Identifier, comma: false);
        AppendNumber(builder, "version", DirectionClassificationPolicy.Version);
        AppendRawNumber(builder, "absoluteTolerance", DirectionClassificationPolicy.AbsoluteTolerance.ToString("R", CultureInfo.InvariantCulture));
        AppendRawNumber(builder, "relativeTolerance", DirectionClassificationPolicy.RelativeTolerance.ToString("R", CultureInfo.InvariantCulture));
        builder.Append("},\"numericalDependency\":{");
        AppendString(builder, "sourceCommit", NumericalDependency.SourceCommit, comma: false);
        AppendString(builder, "corePackageIdentity", NumericalDependency.CorePackageIdentity);
        AppendString(builder, "signalProcessingPackageIdentity", NumericalDependency.SignalProcessingPackageIdentity);
        builder.Append("}}");
        string digest = Convert.ToHexStringLower(SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(builder.ToString())));
        return CurrentSchemaIdentifier + ":" + digest;
    }

    private static void AppendString(StringBuilder builder, string name, string value, bool comma = true)
    {
        if (comma) builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':');
        CanonicalJsonEncoding.AppendStringLiteral(builder, value);
    }

    private static void AppendNullableString(StringBuilder builder, string name, string? value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':');
        if (value is null) builder.Append("null"); else CanonicalJsonEncoding.AppendStringLiteral(builder, value);
    }

    private static void AppendBoolean(StringBuilder builder, string name, bool value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(value ? ":true" : ":false");
    }

    private static void AppendNumber(StringBuilder builder, string name, long value, bool comma = true) =>
        AppendRawNumber(builder, name, value.ToString(CultureInfo.InvariantCulture), comma);

    private static void AppendRawNumber(StringBuilder builder, string name, string value, bool comma = true)
    {
        if (comma) builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':').Append(value);
    }

    private static void AppendNullableNumber(StringBuilder builder, string name, int? value, bool comma = true)
    {
        if (comma) builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':');
        if (value.HasValue) builder.Append(value.Value.ToString(CultureInfo.InvariantCulture)); else builder.Append("null");
    }
}