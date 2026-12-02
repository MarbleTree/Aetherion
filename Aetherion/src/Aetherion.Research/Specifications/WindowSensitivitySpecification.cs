using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Research.Specifications;

public enum WindowSensitivityWindowPolicy
{
    RollingObservationCount = 0,
    ExpandingHistory = 1,
}

public sealed record WindowSensitivityWindowDefinition
{
    private WindowSensitivityWindowDefinition(string identifier, WindowSensitivityWindowPolicy policy, int? fittingCount)
    {
        Identifier = identifier;
        Policy = policy;
        FittingCount = fittingCount;
    }

    public string Identifier { get; }
    public WindowSensitivityWindowPolicy Policy { get; }
    public int? FittingCount { get; }

    public static ImmutableArray<WindowSensitivityWindowDefinition> FixedPolicies { get; } =
    [
        new("W01", WindowSensitivityWindowPolicy.RollingObservationCount, 63),
        new("W02", WindowSensitivityWindowPolicy.RollingObservationCount, 126),
        new("W03", WindowSensitivityWindowPolicy.RollingObservationCount, 252),
        new("W04", WindowSensitivityWindowPolicy.ExpandingHistory, null),
    ];
}

public sealed record WindowSensitivityConfiguration
{
    private WindowSensitivityConfiguration(
        string windowIdentifier,
        string experimentIdentifier,
        WindowSensitivityWindowDefinition window,
        SignalTransformationConfiguration transformation)
    {
        WindowIdentifier = windowIdentifier;
        ExperimentIdentifier = experimentIdentifier;
        Window = window;
        Transformation = transformation;
        CombinedConfigurationIdentity = WindowSensitivityIdentity.CalculateCombinedConfigurationIdentity(this);
    }

    public string WindowIdentifier { get; }
    public string ExperimentIdentifier { get; }
    public WindowSensitivityWindowDefinition Window { get; }
    public SignalTransformationConfiguration Transformation { get; }
    public string CombinedConfigurationIdentity { get; }
    public string TransformationIdentity => Transformation.ConfigurationIdentity;
    public int RequiredRollingWarmup => Transformation.RequiredWarmupObservationCount(ObservationWindowPolicy.RollingObservationCount);
    public int ExpectedExpandingOmittedPrefix => Transformation.Method == SignalTransformationMethod.TrailingSimpleMovingAverage
        ? Transformation.WindowSize!.Value - 1
        : 0;

    public static ImmutableArray<WindowSensitivityConfiguration> FixedMatrix { get; } = CreateFixedMatrix();

    private static ImmutableArray<WindowSensitivityConfiguration> CreateFixedMatrix()
    {
        SignalTransformationConfiguration[] transformations =
        [
            SignalTransformationConfiguration.Identity,
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(2),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(3),
            SignalTransformationConfiguration.TrailingSimpleMovingAverage(5),
        ];
        ImmutableArray<WindowSensitivityConfiguration>.Builder matrix = ImmutableArray.CreateBuilder<WindowSensitivityConfiguration>(16);
        foreach (WindowSensitivityWindowDefinition window in WindowSensitivityWindowDefinition.FixedPolicies)
        {
            for (int index = 0; index < transformations.Length; index++)
            {
                matrix.Add(new WindowSensitivityConfiguration(window.Identifier, $"E{index + 1:D2}", window, transformations[index]));
            }
        }

        return matrix.ToImmutable();
    }
}

public sealed record WindowSensitivityOriginScheduleRequest
{
    public WindowSensitivityOriginScheduleRequest(
        DateOnly startDateInclusive,
        DateOnly endDateInclusive,
        int scheduledSessionStride,
        DateOnly sourceHistoryEndInclusive,
        bool includeTerminalScheduledOrigin)
    {
        if (startDateInclusive == default || endDateInclusive == default || endDateInclusive < startDateInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(endDateInclusive));
        }

        if (sourceHistoryEndInclusive == default || scheduledSessionStride <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceHistoryEndInclusive));
        }

        StartDateInclusive = startDateInclusive;
        EndDateInclusive = endDateInclusive;
        ScheduledSessionStride = scheduledSessionStride;
        SourceHistoryEndInclusive = sourceHistoryEndInclusive;
        IncludeTerminalScheduledOrigin = includeTerminalScheduledOrigin;
    }

    public DateOnly StartDateInclusive { get; }
    public DateOnly EndDateInclusive { get; }
    public int ScheduledSessionStride { get; }
    public DateOnly SourceHistoryEndInclusive { get; }
    public bool IncludeTerminalScheduledOrigin { get; }
}

public sealed class WindowSensitivityResourcePolicy
{
    public const int HardMaximumCandidateOrigins = 256;
    public const int HardMaximumExpandingFittingObservations = 600;
    public const int HardMaximumConfigurationRecords = 4_096;
    public const int HardMaximumFittingSnapshots = 1_024;
    public const long HardMaximumFittingMappingValueEntries = 266_496;
    public const long HardMaximumWarmupMappingValueEntries = 5_376;
    public const int HardMaximumOriginPopulationRecords = 14_592;
    public const int HardMaximumExpectedSupportStates = 22_528;
    public const long HardMaximumExpectedSupportKeyEntries = 12_609_536;
    public const long HardMaximumDiagnosticReferenceOccurrences = 100_000;
    public const long HardMaximumWarningReferenceOccurrences = 1_000_000;
    public const long HardMaximumTemporaryPreparationMappingValueEntries = 1_071_360;
    public const int HardMaximumScheduledSessions = 25_000;
    public const int HardMaximumCalendarDateTraversal = 36_600;
    public const int HardMaximumPreparedObservations = 100_000;

    public WindowSensitivityResourcePolicy(
        int maximumCandidateOrigins = HardMaximumCandidateOrigins,
        int maximumExpandingFittingObservations = HardMaximumExpandingFittingObservations,
        int maximumConfigurationRecords = HardMaximumConfigurationRecords,
        int maximumFittingSnapshots = HardMaximumFittingSnapshots,
        long maximumFittingMappingValueEntries = HardMaximumFittingMappingValueEntries,
        long maximumWarmupMappingValueEntries = HardMaximumWarmupMappingValueEntries,
        int maximumOriginPopulationRecords = HardMaximumOriginPopulationRecords,
        int maximumExpectedSupportStates = HardMaximumExpectedSupportStates,
        long maximumExpectedSupportKeyEntries = HardMaximumExpectedSupportKeyEntries,
        long maximumDiagnosticReferenceOccurrences = HardMaximumDiagnosticReferenceOccurrences,
        long maximumWarningReferenceOccurrences = HardMaximumWarningReferenceOccurrences,
        int maximumScheduledSessions = HardMaximumScheduledSessions,
        int maximumCalendarDateTraversal = HardMaximumCalendarDateTraversal,
        int maximumPreparedObservations = HardMaximumPreparedObservations,
        long maximumTemporaryPreparationMappingValueEntries = HardMaximumTemporaryPreparationMappingValueEntries)
    {
        Validate(maximumCandidateOrigins, 1, HardMaximumCandidateOrigins, nameof(maximumCandidateOrigins));
        Validate(maximumExpandingFittingObservations, 256, HardMaximumExpandingFittingObservations, nameof(maximumExpandingFittingObservations));
        Validate(maximumConfigurationRecords, 16, HardMaximumConfigurationRecords, nameof(maximumConfigurationRecords));
        Validate(maximumFittingSnapshots, 1, HardMaximumFittingSnapshots, nameof(maximumFittingSnapshots));
        Validate(maximumOriginPopulationRecords, 57, HardMaximumOriginPopulationRecords, nameof(maximumOriginPopulationRecords));
        Validate(maximumExpectedSupportStates, 1, HardMaximumExpectedSupportStates, nameof(maximumExpectedSupportStates));
        Validate(maximumScheduledSessions, 1, HardMaximumScheduledSessions, nameof(maximumScheduledSessions));
        Validate(maximumCalendarDateTraversal, 1, HardMaximumCalendarDateTraversal, nameof(maximumCalendarDateTraversal));
        Validate(maximumPreparedObservations, 1, HardMaximumPreparedObservations, nameof(maximumPreparedObservations));
        Validate(maximumTemporaryPreparationMappingValueEntries, HardMaximumTemporaryPreparationMappingValueEntries, nameof(maximumTemporaryPreparationMappingValueEntries));
        Validate(maximumFittingMappingValueEntries, HardMaximumFittingMappingValueEntries, nameof(maximumFittingMappingValueEntries));
        Validate(maximumWarmupMappingValueEntries, HardMaximumWarmupMappingValueEntries, nameof(maximumWarmupMappingValueEntries));
        Validate(maximumExpectedSupportKeyEntries, HardMaximumExpectedSupportKeyEntries, nameof(maximumExpectedSupportKeyEntries));
        Validate(maximumDiagnosticReferenceOccurrences, HardMaximumDiagnosticReferenceOccurrences, nameof(maximumDiagnosticReferenceOccurrences));
        Validate(maximumWarningReferenceOccurrences, HardMaximumWarningReferenceOccurrences, nameof(maximumWarningReferenceOccurrences));
        MaximumCandidateOrigins = maximumCandidateOrigins;
        MaximumExpandingFittingObservations = maximumExpandingFittingObservations;
        MaximumConfigurationRecords = maximumConfigurationRecords;
        MaximumFittingSnapshots = maximumFittingSnapshots;
        MaximumFittingMappingValueEntries = maximumFittingMappingValueEntries;
        MaximumWarmupMappingValueEntries = maximumWarmupMappingValueEntries;
        MaximumOriginPopulationRecords = maximumOriginPopulationRecords;
        MaximumExpectedSupportStates = maximumExpectedSupportStates;
        MaximumExpectedSupportKeyEntries = maximumExpectedSupportKeyEntries;
        MaximumDiagnosticReferenceOccurrences = maximumDiagnosticReferenceOccurrences;
        MaximumWarningReferenceOccurrences = maximumWarningReferenceOccurrences;
        MaximumScheduledSessions = maximumScheduledSessions;
        MaximumCalendarDateTraversal = maximumCalendarDateTraversal;
        MaximumPreparedObservations = maximumPreparedObservations;
        MaximumTemporaryPreparationMappingValueEntries = maximumTemporaryPreparationMappingValueEntries;
    }

    public int MaximumCandidateOrigins { get; }
    public int MaximumExpandingFittingObservations { get; }
    public int MaximumConfigurationRecords { get; }
    public int MaximumFittingSnapshots { get; }
    public long MaximumFittingMappingValueEntries { get; }
    public long MaximumWarmupMappingValueEntries { get; }
    public int MaximumOriginPopulationRecords { get; }
    public int MaximumExpectedSupportStates { get; }
    public long MaximumExpectedSupportKeyEntries { get; }
    public long MaximumDiagnosticReferenceOccurrences { get; }
    public long MaximumWarningReferenceOccurrences { get; }
    public int MaximumScheduledSessions { get; }
    public int MaximumCalendarDateTraversal { get; }
    public int MaximumPreparedObservations { get; }
    public long MaximumTemporaryPreparationMappingValueEntries { get; }

    public bool IsNoGreaterThan(WindowSensitivityResourcePolicy other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return MaximumCandidateOrigins <= other.MaximumCandidateOrigins
            && MaximumExpandingFittingObservations <= other.MaximumExpandingFittingObservations
            && MaximumConfigurationRecords <= other.MaximumConfigurationRecords
            && MaximumFittingSnapshots <= other.MaximumFittingSnapshots
            && MaximumFittingMappingValueEntries <= other.MaximumFittingMappingValueEntries
            && MaximumWarmupMappingValueEntries <= other.MaximumWarmupMappingValueEntries
            && MaximumOriginPopulationRecords <= other.MaximumOriginPopulationRecords
            && MaximumExpectedSupportStates <= other.MaximumExpectedSupportStates
            && MaximumExpectedSupportKeyEntries <= other.MaximumExpectedSupportKeyEntries
            && MaximumDiagnosticReferenceOccurrences <= other.MaximumDiagnosticReferenceOccurrences
            && MaximumWarningReferenceOccurrences <= other.MaximumWarningReferenceOccurrences
            && MaximumScheduledSessions <= other.MaximumScheduledSessions
            && MaximumCalendarDateTraversal <= other.MaximumCalendarDateTraversal
            && MaximumPreparedObservations <= other.MaximumPreparedObservations
            && MaximumTemporaryPreparationMappingValueEntries <= other.MaximumTemporaryPreparationMappingValueEntries;
    }

    private static void Validate(int value, int minimum, int maximum, string name)
    {
        if (value < minimum || value > maximum) throw new ArgumentOutOfRangeException(name);
    }

    private static void Validate(long value, long maximum, string name)
    {
        if (value < 0 || value > maximum) throw new ArgumentOutOfRangeException(name);
    }
}

public sealed class WindowSensitivitySpecificationRequest
{
    public WindowSensitivitySpecificationRequest(
        DescriptiveExperimentSourceReference source,
        DescriptiveExperimentAdmissionMode admissionMode,
        string originCutoffPolicyIdentifier,
        string calendarIdentifier,
        string calendarVersion,
        IEnumerable<DateOnly> exceptionalCalendarClosures,
        ObservationGapPolicy missingSessionPolicy,
        bool acceptQualityWarnings,
        WindowSensitivityOriginScheduleRequest originSchedule,
        WindowSensitivityResourcePolicy resourcePolicy,
        DescriptiveExperimentNumericSettings numericSettings,
        NumericalDependencyBaseline? numericalDependency = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!Enum.IsDefined(admissionMode) || !Enum.IsDefined(missingSessionPolicy)) throw new ArgumentOutOfRangeException(nameof(admissionMode));
        Source = source;
        AdmissionMode = admissionMode;
        OriginCutoffPolicyIdentifier = DescriptiveExperimentSourceReference.RequireText(originCutoffPolicyIdentifier, nameof(originCutoffPolicyIdentifier));
        string expectedCutoff = admissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
            ? DescriptiveExperimentSpecification.StrictOriginCutoffPolicyIdentifier
            : DescriptiveExperimentSpecification.RetrospectiveNullCutoffPolicyIdentifier;
        if (OriginCutoffPolicyIdentifier != expectedCutoff) throw new ArgumentException("Unsupported cutoff policy.", nameof(originCutoffPolicyIdentifier));
        CalendarIdentifier = DescriptiveExperimentSourceReference.RequireText(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = DescriptiveExperimentSourceReference.RequireText(calendarVersion, nameof(calendarVersion));
        ArgumentNullException.ThrowIfNull(exceptionalCalendarClosures);
        ImmutableArray<DateOnly>.Builder closures = ImmutableArray.CreateBuilder<DateOnly>();
        foreach (DateOnly closure in exceptionalCalendarClosures)
        {
            if (closures.Count >= WindowSensitivityResourcePolicy.HardMaximumCalendarDateTraversal) throw new ArgumentException("Exceptional closures exceed the structural cap.", nameof(exceptionalCalendarClosures));
            if (closure == default || closures.Contains(closure)) throw new ArgumentException("Exceptional closures must be valid and unique.", nameof(exceptionalCalendarClosures));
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
        NumericalDependency = numericalDependency ?? NumericalDependencyBaseline.AcceptedTensorSpaceT5;
        if (NumericalDependency.SourceCommit != NumericalDependencyBaseline.AcceptedTensorSpaceT5SourceCommit) throw new ArgumentException("Only the accepted TensorSpace T5 dependency is supported.", nameof(numericalDependency));
    }

    public DescriptiveExperimentSourceReference Source { get; }
    public DescriptiveExperimentAdmissionMode AdmissionMode { get; }
    public string OriginCutoffPolicyIdentifier { get; }
    public string CalendarIdentifier { get; }
    public string CalendarVersion { get; }
    public ImmutableArray<DateOnly> ExceptionalCalendarClosures { get; }
    public ObservationGapPolicy MissingSessionPolicy { get; }
    public bool AcceptQualityWarnings { get; }
    public WindowSensitivityOriginScheduleRequest OriginSchedule { get; }
    public WindowSensitivityResourcePolicy ResourcePolicy { get; }
    public DescriptiveExperimentNumericSettings NumericSettings { get; }
    public NumericalDependencyBaseline NumericalDependency { get; }
}

public sealed record WindowSensitivityScheduledOrigin
{
    public WindowSensitivityScheduledOrigin(int scheduleOrdinal, DateOnly sessionDate)
    {
        if (scheduleOrdinal < 0 || sessionDate == default) throw new ArgumentOutOfRangeException(nameof(scheduleOrdinal));
        ScheduleOrdinal = scheduleOrdinal;
        SessionDate = sessionDate;
    }

    public int ScheduleOrdinal { get; }
    public DateOnly SessionDate { get; }
}

public sealed class WindowSensitivitySpecification
{
    internal WindowSensitivitySpecification(
        WindowSensitivitySpecificationRequest request,
        IEnumerable<WindowSensitivityScheduledOrigin> authoritativeSchedule,
        WindowSensitivityResourcePolicy? effectiveResourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authoritativeSchedule);
        effectiveResourcePolicy ??= request.ResourcePolicy;
        if (!effectiveResourcePolicy.IsNoGreaterThan(request.ResourcePolicy))
        {
            throw new ArgumentException("Resolved resource policy may only lower request limits.", nameof(effectiveResourcePolicy));
        }
        ImmutableArray<WindowSensitivityScheduledOrigin>.Builder schedule = ImmutableArray.CreateBuilder<WindowSensitivityScheduledOrigin>();
        DateOnly? previous = null;
        foreach (WindowSensitivityScheduledOrigin origin in authoritativeSchedule)
        {
            if (schedule.Count >= effectiveResourcePolicy.MaximumCandidateOrigins) throw new ArgumentException("Candidate schedule exceeds the effective limit.", nameof(authoritativeSchedule));
            ArgumentNullException.ThrowIfNull(origin);
            if (origin.ScheduleOrdinal != schedule.Count || (previous.HasValue && origin.SessionDate <= previous.Value)
                || origin.SessionDate < request.OriginSchedule.StartDateInclusive
                || origin.SessionDate > request.OriginSchedule.EndDateInclusive
                || origin.SessionDate > request.OriginSchedule.SourceHistoryEndInclusive)
            {
                throw new ArgumentException("Resolved candidates must be unique, ordered, contiguous-ordinal sessions within the declared history and range.", nameof(authoritativeSchedule));
            }
            schedule.Add(origin);
            previous = origin.SessionDate;
        }

        if ((long)schedule.Count * WindowSensitivityConfiguration.FixedMatrix.Length > effectiveResourcePolicy.MaximumConfigurationRecords
            || schedule.Count > effectiveResourcePolicy.MaximumCandidateOrigins)
        {
            throw new ArgumentException("Resolved schedule exceeds the effective preflight inventory.", nameof(authoritativeSchedule));
        }

        Source = request.Source;
        AdmissionMode = request.AdmissionMode;
        OriginCutoffPolicyIdentifier = request.OriginCutoffPolicyIdentifier;
        CalendarIdentifier = request.CalendarIdentifier;
        CalendarVersion = request.CalendarVersion;
        ExceptionalCalendarClosures = request.ExceptionalCalendarClosures;
        MissingSessionPolicy = request.MissingSessionPolicy;
        AcceptQualityWarnings = request.AcceptQualityWarnings;
        OriginSchedule = request.OriginSchedule;
        ResourcePolicy = effectiveResourcePolicy;
        NumericSettings = request.NumericSettings;
        NumericalDependency = request.NumericalDependency;
        CandidateSchedule = schedule.ToImmutable();
        SpecificationIdentity = WindowSensitivityIdentity.CalculateSpecificationIdentity(this);
    }

    public const string SchemaIdentifier = "aetherion.a2.window-sensitivity-specification.v1";
    public int SchemaVersion => 1;
    public DescriptiveExperimentSourceReference Source { get; }
    public DescriptiveExperimentAdmissionMode AdmissionMode { get; }
    public string OriginCutoffPolicyIdentifier { get; }
    public string CalendarIdentifier { get; }
    public string CalendarVersion { get; }
    public ImmutableArray<DateOnly> ExceptionalCalendarClosures { get; }
    public ObservationGapPolicy MissingSessionPolicy { get; }
    public bool AcceptQualityWarnings { get; }
    public WindowSensitivityOriginScheduleRequest OriginSchedule { get; }
    public WindowSensitivityResourcePolicy ResourcePolicy { get; }
    public DescriptiveExperimentNumericSettings NumericSettings { get; }
    public NumericalDependencyBaseline NumericalDependency { get; }
    public ImmutableArray<WindowSensitivityScheduledOrigin> CandidateSchedule { get; }
    public ImmutableArray<WindowSensitivityConfiguration> Configurations => WindowSensitivityConfiguration.FixedMatrix;
    public int ExpandingExperimentalMinimum => 256;
    public string SpecificationIdentity { get; }
}
