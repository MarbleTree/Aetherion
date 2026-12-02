using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

public enum WindowSensitivityEligibilityStatus
{
    Eligible = 0,
    Excluded = 1,
}

public enum WindowSensitivityPreflightLifecycleStatus
{
    Completed = 0,
    InvalidRequest = 1,
    ImportUnavailable = 2,
    ImportCorrupt = 3,
    SourceRejected = 4,
    UnsupportedCalendar = 5,
    SourceIdentityMismatch = 6,
    ResourceLimit = 7,
    SupportIntegrityFailure = 8,
}

public enum WindowExpectedSupportState
{
    Available = 0,
    DefinedEmpty = 1,
    Unavailable = 2,
}

public enum WindowSupportDomain
{
    Levels = 0,
    EndpointAlignedResiduals = 1,
    FirstDifferences = 2,
    SecondDifferences = 3,
}

public enum WindowExpectedSupportRole
{
    C01Pair = 0,
    C03Pair = 1,
    Complete16Matrix = 2,
}

public enum WindowRealizedSupportState
{
    NotEvaluated = 0,
}

public enum WindowPopulationRealizedState
{
    NotEvaluated = 0,
}

public sealed class WindowSensitivityFittingSupportSnapshot
{
    public WindowSensitivityFittingSupportSnapshot(
        WindowSensitivityWindowDefinition window,
        ObservationDomainSeries series,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(series);
        if (series.FittingValues.IsDefaultOrEmpty || series.FittingValues.Length != series.FittingMappings.Length
            || series.ProspectiveTargets.Length != 5)
        {
            throw new ArgumentException("A fitting snapshot requires nonempty, fully mapped values and five prospective targets.", nameof(series));
        }

        for (int index = 0; index < series.FittingMappings.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (series.FittingMappings[index].NumericalCoordinate != index)
            {
                throw new ArgumentException("Fitting coordinates must be complete, ordered, and zero based.", nameof(series));
            }
        }

        WindowIdentifier = window.Identifier;
        Policy = window.Policy;
        RequestedFittingCount = window.FittingCount;
        FittingSupportIdentity = WindowSensitivityIdentity.CalculateFittingSupportIdentity(window, series, cancellationToken);
        Metadata = series.Metadata;
        FittingValues = series.FittingValues;
        FittingMappings = series.FittingMappings;
        ProspectiveTargets = series.ProspectiveTargets;
    }

    public string WindowIdentifier { get; }
    public WindowSensitivityWindowPolicy Policy { get; }
    public int? RequestedFittingCount { get; }
    public int AdmittedFittingCount => FittingValues.Length;
    public string FittingSupportIdentity { get; }
    public ObservationDomainSeriesMetadata Metadata { get; }
    public ImmutableArray<decimal> FittingValues { get; }
    public ImmutableArray<ObservationCoordinateMapping> FittingMappings { get; }
    public ImmutableArray<ObservationDomainTarget> ProspectiveTargets { get; }
}

public sealed class WindowSensitivityWarmupSupport
{
    public WindowSensitivityWarmupSupport(
        string fittingSupportIdentity,
        ImmutableArray<decimal> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fittingSupportIdentity);
        if (values.IsDefault || mappings.IsDefault || values.Length != mappings.Length)
        {
            throw new ArgumentException("Warm-up values and mappings must be initialized and have equal lengths.");
        }

        for (int index = 0; index < mappings.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (mappings[index].NumericalCoordinate != index - mappings.Length)
            {
                throw new ArgumentException("Warm-up coordinates must be ordered immediately before fitting coordinate zero.", nameof(mappings));
            }
        }

        FittingSupportIdentity = fittingSupportIdentity;
        Values = values;
        Mappings = mappings;
        WarmupSupportIdentity = WindowSensitivityIdentity.CalculateWarmupSupportIdentity(fittingSupportIdentity, values, mappings, cancellationToken);
    }

    public string FittingSupportIdentity { get; }
    public string WarmupSupportIdentity { get; }
    public ImmutableArray<decimal> Values { get; }
    public ImmutableArray<ObservationCoordinateMapping> Mappings { get; }
}

public sealed class WindowSensitivityConfigurationPreflight
{
    public WindowSensitivityConfigurationPreflight(
        WindowSensitivityConfiguration configuration,
        WindowSensitivityEligibilityStatus eligibilityStatus,
        string preparationStatusCode,
        string? exclusionReasonCode,
        int? admittedFittingObservationCount,
        WindowSensitivityFittingSupportSnapshot? fittingSupport,
        WindowSensitivityWarmupSupport? warmupSupport,
        int expectedOutputLength,
        int expectedOmittedPrefix,
        IEnumerable<string> diagnosticCodes,
        bool diagnosticCodesTruncated = false,
        IEnumerable<string>? warningCodes = null,
        bool warningCodesTruncated = false)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (!Enum.IsDefined(eligibilityStatus)) throw new ArgumentOutOfRangeException(nameof(eligibilityStatus));
        ArgumentException.ThrowIfNullOrWhiteSpace(preparationStatusCode);
        if (admittedFittingObservationCount is <= 0 || expectedOutputLength < 0 || expectedOmittedPrefix < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(admittedFittingObservationCount));
        }

        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        ImmutableArray<string>.Builder diagnostics = ImmutableArray.CreateBuilder<string>();
        int consumed = 0;
        foreach (string code in diagnosticCodes)
        {
            if (consumed++ >= 64) throw new ArgumentException("A configuration can retain at most 64 diagnostic codes.", nameof(diagnosticCodes));
            string normalized = DescriptiveExperimentSourceReference.RequireText(code, nameof(diagnosticCodes));
            if (!diagnostics.Contains(normalized)) diagnostics.Add(normalized);
        }
        ImmutableArray<string>.Builder warnings = ImmutableArray.CreateBuilder<string>();
        if (warningCodes is not null)
        {
            int warningCount = 0;
            foreach (string code in warningCodes)
            {
                if (warningCount++ >= 64) throw new ArgumentException("A configuration can retain at most 64 warning codes.", nameof(warningCodes));
                string normalized = DescriptiveExperimentSourceReference.RequireText(code, nameof(warningCodes));
                if (!warnings.Contains(normalized)) warnings.Add(normalized);
            }
        }

        if (eligibilityStatus == WindowSensitivityEligibilityStatus.Eligible)
        {
            if (exclusionReasonCode is not null || fittingSupport is null || warmupSupport is null
                || admittedFittingObservationCount != fittingSupport.AdmittedFittingCount
                || warmupSupport.FittingSupportIdentity != fittingSupport.FittingSupportIdentity
                || expectedOutputLength != fittingSupport.AdmittedFittingCount - expectedOmittedPrefix)
            {
                throw new ArgumentException("Eligible cells require consistent fitting, warm-up, and output support.");
            }

            int requiredPrefix = configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
                ? configuration.ExpectedExpandingOmittedPrefix
                : 0;
            if (expectedOmittedPrefix != requiredPrefix
                || (configuration.Window.FittingCount.HasValue && fittingSupport.AdmittedFittingCount != configuration.Window.FittingCount.Value)
                || (configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory && fittingSupport.AdmittedFittingCount < 256))
            {
                throw new ArgumentException("Eligible output length or window gate contradicts the fixed experiment policy.");
            }
        }
        else if (exclusionReasonCode is null || fittingSupport is not null || warmupSupport is not null
            || expectedOutputLength != 0 || expectedOmittedPrefix != 0)
        {
            throw new ArgumentException("Excluded cells cannot retain prepared support.");
        }

        Configuration = configuration;
        EligibilityStatus = eligibilityStatus;
        PreparationStatusCode = DescriptiveExperimentSourceReference.RequireText(preparationStatusCode, nameof(preparationStatusCode));
        ExclusionReasonCode = exclusionReasonCode is null ? null : DescriptiveExperimentSourceReference.RequireText(exclusionReasonCode, nameof(exclusionReasonCode));
        AdmittedFittingObservationCount = admittedFittingObservationCount;
        FittingSupport = fittingSupport;
        WarmupSupport = warmupSupport;
        ExpectedOutputLength = expectedOutputLength;
        ExpectedOmittedPrefix = expectedOmittedPrefix;
        DiagnosticCodes = diagnostics.ToImmutable();
        WarningCodes = warnings.ToImmutable();
        DiagnosticCodesTruncated = diagnosticCodesTruncated;
        WarningCodesTruncated = warningCodesTruncated;
    }

    public WindowSensitivityConfiguration Configuration { get; }
    public string CombinedConfigurationIdentity => Configuration.CombinedConfigurationIdentity;
    public string TransformationIdentity => Configuration.TransformationIdentity;
    public WindowSensitivityEligibilityStatus EligibilityStatus { get; }
    public string PreparationStatusCode { get; }
    public string? ExclusionReasonCode { get; }
    public int? AdmittedFittingObservationCount { get; }
    public WindowSensitivityFittingSupportSnapshot? FittingSupport { get; }
    public WindowSensitivityWarmupSupport? WarmupSupport { get; }
    public int ExpectedOutputLength { get; }
    public int ExpectedOmittedPrefix { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    public ImmutableArray<string> WarningCodes { get; }
    public bool DiagnosticCodesTruncated { get; }
    public bool WarningCodesTruncated { get; }
}

public sealed record WindowPopulationEligibility
{
    public WindowPopulationEligibility(string populationKey, bool eligible, string populationIdentity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        PopulationIdentity = DescriptiveExperimentSourceReference.RequireVersionedIdentity(
            populationIdentity,
            WindowSensitivityIdentity.PopulationSchemaIdentifier,
            nameof(populationIdentity));
        PopulationKey = populationKey;
        Eligible = eligible;
        RealizedState = WindowPopulationRealizedState.NotEvaluated;
    }

    public string PopulationKey { get; }
    public string PopulationIdentity { get; }
    public bool Eligible { get; }
    public WindowPopulationRealizedState RealizedState { get; }
}

public sealed record WindowExpectedSupportOperand
{
    public WindowExpectedSupportOperand(
        int configurationIndex,
        int expectedResultSeriesLocalIndex,
        int transformedValueOperandLocalIndex,
        int fittingRelativeCoordinate,
        decimal expectedNumericalEvaluationCoordinate,
        int expectedAvailabilityCoordinate,
        ObservationCoordinateMapping sourceMapping)
    {
        if (configurationIndex is < 0 or >= 16 || expectedResultSeriesLocalIndex < 0 || transformedValueOperandLocalIndex < 0
            || fittingRelativeCoordinate < 0 || expectedAvailabilityCoordinate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(configurationIndex));
        }
        ArgumentNullException.ThrowIfNull(sourceMapping);
        ConfigurationIndex = configurationIndex;
        ExpectedResultSeriesLocalIndex = expectedResultSeriesLocalIndex;
        TransformedValueOperandLocalIndex = transformedValueOperandLocalIndex;
        FittingRelativeCoordinate = fittingRelativeCoordinate;
        ExpectedNumericalEvaluationCoordinate = expectedNumericalEvaluationCoordinate;
        ExpectedAvailabilityCoordinate = expectedAvailabilityCoordinate;
        SourceMapping = sourceMapping;
    }

    public int ConfigurationIndex { get; }
    public int ExpectedResultSeriesLocalIndex { get; }
    public int TransformedValueOperandLocalIndex { get; }
    public int FittingRelativeCoordinate { get; }
    public decimal ExpectedNumericalEvaluationCoordinate { get; }
    public int ExpectedAvailabilityCoordinate { get; }
    public ObservationCoordinateMapping SourceMapping { get; }
}

public sealed class WindowExpectedSupportPoint
{
    public WindowExpectedSupportPoint(string authoritativeKey, IEnumerable<WindowExpectedSupportOperand> orderedOperands)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authoritativeKey);
        ArgumentNullException.ThrowIfNull(orderedOperands);
        ImmutableArray<WindowExpectedSupportOperand>.Builder items = ImmutableArray.CreateBuilder<WindowExpectedSupportOperand>();
        foreach (WindowExpectedSupportOperand operand in orderedOperands)
        {
            if (items.Count >= 48) throw new ArgumentException("A support point exceeds its bounded operand inventory.", nameof(orderedOperands));
            ArgumentNullException.ThrowIfNull(operand);
            items.Add(operand);
        }
        if (items.Count == 0) throw new ArgumentException("A support point requires source operands.", nameof(orderedOperands));
        AuthoritativeKey = authoritativeKey;
        OrderedOperands = items.ToImmutable();
    }

    public string AuthoritativeKey { get; }
    public ImmutableArray<WindowExpectedSupportOperand> OrderedOperands { get; }
}

public sealed class WindowExpectedComparisonSupport
{
    public WindowExpectedComparisonSupport(
        string supportKey,
        WindowExpectedSupportRole role,
        WindowSupportDomain domain,
        IEnumerable<int> configurationIndexes,
        WindowExpectedSupportState expectedState,
        string? unavailableReasonCode,
        IEnumerable<WindowExpectedSupportPoint> orderedKeys,
        string expectedSupportIdentity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supportKey);
        if (!Enum.IsDefined(role) || !Enum.IsDefined(domain) || !Enum.IsDefined(expectedState)) throw new ArgumentOutOfRangeException(nameof(role));
        ArgumentNullException.ThrowIfNull(configurationIndexes);
        ArgumentNullException.ThrowIfNull(orderedKeys);
        ImmutableArray<int>.Builder indexes = ImmutableArray.CreateBuilder<int>();
        foreach (int index in configurationIndexes)
        {
            if (indexes.Count >= 16 || index is < 0 or >= 16 || indexes.Contains(index)) throw new ArgumentException("Support configuration inventory is invalid.", nameof(configurationIndexes));
            indexes.Add(index);
        }
        if (indexes.Count == 0) throw new ArgumentException("Support requires one or more configurations.", nameof(configurationIndexes));
        ImmutableArray<WindowExpectedSupportPoint>.Builder keys = ImmutableArray.CreateBuilder<WindowExpectedSupportPoint>();
        string? previousKey = null;
        foreach (WindowExpectedSupportPoint key in orderedKeys)
        {
            if (keys.Count >= WindowSensitivityResourcePolicy.HardMaximumExpandingFittingObservations)
            {
                throw new ArgumentException("Expected-support point collection exceeds its fixed structural bound.", nameof(orderedKeys));
            }
            ArgumentNullException.ThrowIfNull(key);
            if (previousKey is not null && StringComparer.Ordinal.Compare(previousKey, key.AuthoritativeKey) >= 0)
            {
                throw new ArgumentException("Expected support keys must be unique and in canonical order.", nameof(orderedKeys));
            }
            keys.Add(key);
            previousKey = key.AuthoritativeKey;
        }
        if (expectedState == WindowExpectedSupportState.Unavailable
            ? string.IsNullOrWhiteSpace(unavailableReasonCode) || keys.Count != 0
            : unavailableReasonCode is not null || ((expectedState == WindowExpectedSupportState.DefinedEmpty) != (keys.Count == 0)))
        {
            throw new ArgumentException("Expected-support state, reason, and key inventory disagree.");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSupportIdentity);
        ImmutableArray<int> immutableIndexes = indexes.ToImmutable();
        ImmutableArray<WindowExpectedSupportPoint> immutableKeys = keys.ToImmutable();
        string calculatedIdentity = WindowSensitivityIdentity.CalculateExpectedSupportIdentity(
            supportKey,
            role,
            domain,
            immutableIndexes,
            expectedState,
            unavailableReasonCode,
            immutableKeys);
        if (!StringComparer.Ordinal.Equals(expectedSupportIdentity, calculatedIdentity))
        {
            throw new ArgumentException("Expected-support identity does not match its immutable support contents.", nameof(expectedSupportIdentity));
        }

        SupportKey = supportKey;
        Role = role;
        Domain = domain;
        ConfigurationIndexes = immutableIndexes;
        ExpectedState = expectedState;
        UnavailableReasonCode = unavailableReasonCode;
        OrderedKeys = immutableKeys;
        ExpectedSupportIdentity = expectedSupportIdentity;
        RealizedState = WindowRealizedSupportState.NotEvaluated;
    }

    public string SupportKey { get; }
    public WindowExpectedSupportRole Role { get; }
    public WindowSupportDomain Domain { get; }
    public ImmutableArray<int> ConfigurationIndexes { get; }
    public WindowExpectedSupportState ExpectedState { get; }
    public string? UnavailableReasonCode { get; }
    public ImmutableArray<WindowExpectedSupportPoint> OrderedKeys { get; }
    public string ExpectedSupportIdentity { get; }
    public WindowRealizedSupportState RealizedState { get; }
}

public sealed class WindowSensitivityCandidatePreflight
{
    public WindowSensitivityCandidatePreflight(
        WindowSensitivitySpecification specification,
        WindowSensitivityScheduledOrigin origin,
        DateTimeOffset? informationCutoffUtc,
        IEnumerable<WindowSensitivityConfigurationPreflight> configurations,
        IEnumerable<WindowPopulationEligibility> populations,
        IEnumerable<WindowExpectedComparisonSupport> expectedSupports,
        IEnumerable<string> exclusionReasonCodes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(origin);
        if (informationCutoffUtc.HasValue && (informationCutoffUtc.Value == default || informationCutoffUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Information cutoff must be UTC.", nameof(informationCutoffUtc));
        }
        ArgumentNullException.ThrowIfNull(configurations);
        Configurations = Materialize(configurations, 16, nameof(configurations));
        if (Configurations.Length != 16) throw new ArgumentException("Every candidate must have exactly 16 cell records.", nameof(configurations));
        for (int index = 0; index < 16; index++)
        {
            if (Configurations[index].Configuration.CombinedConfigurationIdentity != WindowSensitivityConfiguration.FixedMatrix[index].CombinedConfigurationIdentity)
            {
                throw new ArgumentException("Cell records must match the canonical window-major configuration ordering.", nameof(configurations));
            }
        }
        ValidateSharedSnapshots(Configurations);
        Populations = Materialize(populations, 57, nameof(populations));
        if (Populations.Length != 57 || !Populations.Select(population => population.PopulationKey).SequenceEqual(WindowSensitivityPopulationKeys.FixedKeys, StringComparer.Ordinal))
        {
            throw new ArgumentException("Every candidate must contain the 57 distinct population keys in canonical order.", nameof(populations));
        }
        ExpectedSupports = Materialize(expectedSupports, 88, nameof(expectedSupports));
        if (ExpectedSupports.Length != 88 || !ExpectedSupports.Select(support => support.SupportKey).SequenceEqual(WindowExpectedSupportKeys.ForCandidate, StringComparer.Ordinal))
        {
            throw new ArgumentException("Every candidate must contain the fixed 88 C01, C03 and complete-matrix support records.", nameof(expectedSupports));
        }
        ExclusionReasonCodes = MaterializeBoundedCodes(exclusionReasonCodes, nameof(exclusionReasonCodes));
        if (origin.ScheduleOrdinal >= specification.CandidateSchedule.Length
            || specification.CandidateSchedule[origin.ScheduleOrdinal] != origin)
        {
            throw new ArgumentException("Candidate origin must be an authoritative member of the resolved specification schedule.", nameof(origin));
        }
        WindowSensitivityPreflightSemanticValidator.Validate(
            specification,
            origin,
            informationCutoffUtc,
            Configurations,
            Populations,
            ExpectedSupports,
            ExclusionReasonCodes,
            cancellationToken);
        Origin = origin;
        InformationCutoffUtc = informationCutoffUtc;
    }

    public WindowSensitivityScheduledOrigin Origin { get; }
    public DateTimeOffset? InformationCutoffUtc { get; }
    public ImmutableArray<WindowSensitivityConfigurationPreflight> Configurations { get; }
    public ImmutableArray<WindowPopulationEligibility> Populations { get; }
    public ImmutableArray<WindowExpectedComparisonSupport> ExpectedSupports { get; }
    public ImmutableArray<string> ExclusionReasonCodes { get; }

    private static void ValidateSharedSnapshots(ImmutableArray<WindowSensitivityConfigurationPreflight> configurations)
    {
        for (int windowIndex = 0; windowIndex < 4; windowIndex++)
        {
            WindowSensitivityFittingSupportSnapshot? shared = null;
            for (int transformationIndex = 0; transformationIndex < 4; transformationIndex++)
            {
                WindowSensitivityConfigurationPreflight cell = configurations[(windowIndex * 4) + transformationIndex];
                if (cell.FittingSupport is null) continue;
                if (shared is null) shared = cell.FittingSupport;
                else if (!ReferenceEquals(shared, cell.FittingSupport)) throw new ArgumentException("Eligible cells in one window must share one fitting snapshot.", nameof(configurations));
            }
        }
    }

    private static ImmutableArray<T> Materialize<T>(IEnumerable<T> values, int maximumCount, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values);
        ImmutableArray<T>.Builder items = ImmutableArray.CreateBuilder<T>();
        foreach (T value in values)
        {
            if (items.Count >= maximumCount) throw new ArgumentException("Collection exceeds its fixed inventory.", parameterName);
            ArgumentNullException.ThrowIfNull(value);
            items.Add(value);
        }
        return items.ToImmutable();
    }

    private static ImmutableArray<string> MaterializeBoundedCodes(IEnumerable<string> values, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values);
        ImmutableArray<string>.Builder items = ImmutableArray.CreateBuilder<string>();
        int consumed = 0;
        foreach (string value in values)
        {
            if (consumed++ >= 64) throw new ArgumentException("Candidate diagnostics exceed 64 consumed codes.", parameterName);
            if (items.Count >= 64) throw new ArgumentException("Candidate diagnostics exceed 64 codes.", parameterName);
            string normalized = DescriptiveExperimentSourceReference.RequireText(value, parameterName);
            if (!items.Contains(normalized)) items.Add(normalized);
        }
        return items.ToImmutable();
    }
}

public sealed record WindowSensitivityPreflightRetentionCounts(
    long CandidateRecords,
    long ConfigurationRecords,
    long FittingSnapshots,
    long FittingMappingValueEntries,
    long WarmupMappingValueEntries,
    long OriginPopulationRecords,
    long ExpectedSupportStates,
    long FittingSnapshotReferences,
    long FittingDecimalValueEntries,
    long FittingSourceMappingReferences,
    long WarmupDecimalValueEntries,
    long WarmupSourceMappingReferences,
    long ProspectiveTargetMappingReferences,
    long ExpectedSupportPointObjects,
    long ExpectedSupportKeyReferences,
    long ExpectedSupportOperandOccurrences,
    long ExpectedSupportSourceMappingReferences,
    long ExpectedSupportConfigurationIndexReferences,
    long DiagnosticReferenceOccurrences,
    long WarningReferenceOccurrences,
    long TemporaryPreparationMappingValueEntries,
    long TemporaryPreparationDecimalValueEntries,
    long TemporaryPreparationSourceMappingReferences,
    long TemporarySupportIndexOperandOccurrences)
{
    public long PeakTemporarySupportIndexOperandEntries { get; init; }
}

public static class WindowSensitivitySupportAccounting
{
    public const long AcceptedCombinedSupportOperandLimit = 12_609_536;

    public static long RetainedExpectedSupportOperandOccurrences(int expandingFittingCount)
    {
        ValidateExpandingFittingCount(expandingFittingCount);
        return checked((24L * expandingFittingCount) + 34_856);
    }

    public static long CumulativeTemporarySupportIndexOperandOccurrences(int expandingFittingCount)
    {
        ValidateExpandingFittingCount(expandingFittingCount);
        return checked((80L * expandingFittingCount) + 41_842);
    }

    public static long CombinedSupportOperandOccurrences(int expandingFittingCount) => checked(
        RetainedExpectedSupportOperandOccurrences(expandingFittingCount)
        + CumulativeTemporarySupportIndexOperandOccurrences(expandingFittingCount));

    public static long CombinedOccurrencesForOriginsEndingAt600(int fullyEligibleOriginCount)
    {
        if (fullyEligibleOriginCount < 0 || fullyEligibleOriginCount > 345)
            throw new ArgumentOutOfRangeException(nameof(fullyEligibleOriginCount));
        long count = fullyEligibleOriginCount;
        long sumFittingCounts = checked(count * (1_201L - count) / 2);
        return checked((104L * sumFittingCounts) + (76_698L * count));
    }

    private static void ValidateExpandingFittingCount(int expandingFittingCount)
    {
        if (expandingFittingCount < 256 || expandingFittingCount > 600)
            throw new ArgumentOutOfRangeException(nameof(expandingFittingCount));
    }
}

public sealed class WindowSensitivityPreflightResult
{
    internal WindowSensitivityPreflightResult(
        WindowSensitivityPreflightLifecycleStatus status,
        WindowSensitivitySpecification? specification,
        IEnumerable<WindowSensitivityCandidatePreflight>? candidates,
        IEnumerable<string> diagnosticCodes,
        WindowSensitivityPreflightRetentionCounts? expectedRetentionCounts,
        WindowSensitivityPreflightRetentionCounts? actualRetentionCounts,
        string? preflightIdentity)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        ImmutableArray<string>.Builder diagnostics = ImmutableArray.CreateBuilder<string>();
        int consumed = 0;
        foreach (string code in diagnosticCodes)
        {
            if (consumed++ >= 64) throw new ArgumentException("Preflight retains at most 64 diagnostic codes.", nameof(diagnosticCodes));
            string normalized = DescriptiveExperimentSourceReference.RequireText(code, nameof(diagnosticCodes));
            if (!diagnostics.Contains(normalized)) diagnostics.Add(normalized);
        }
        ImmutableArray<WindowSensitivityCandidatePreflight> records = candidates is null
            ? []
            : Materialize(candidates, specification?.ResourcePolicy.MaximumCandidateOrigins ?? 0, nameof(candidates));
        if (status == WindowSensitivityPreflightLifecycleStatus.Completed
            ? specification is null || records.Length != specification.CandidateSchedule.Length || expectedRetentionCounts is null || actualRetentionCounts is null || string.IsNullOrWhiteSpace(preflightIdentity) || diagnostics.Count != 0
            : records.Length != 0 || expectedRetentionCounts is not null || actualRetentionCounts is not null || preflightIdentity is not null || diagnostics.Count == 0)
        {
            throw new ArgumentException("Only a fully completed preflight may publish candidate evidence and an identity.", nameof(candidates));
        }
        if (status == WindowSensitivityPreflightLifecycleStatus.Completed && specification is not null)
        {
            for (int index = 0; index < records.Length; index++)
            {
                if (records[index].Origin != specification.CandidateSchedule[index]) throw new ArgumentException("Candidate evidence differs from the resolved schedule.", nameof(candidates));
            }

            WindowSensitivityPreflightRetentionCounts expectedCounts = expectedRetentionCounts!;
            WindowSensitivityPreflightRetentionCounts actualCounts = actualRetentionCounts!;
            ValidateRetentionCounts(specification, records, expectedCounts, actualCounts);
            string calculatedIdentity = WindowSensitivityIdentity.CalculatePreflightIdentity(specification, records, expectedCounts, actualCounts);
            if (!StringComparer.Ordinal.Equals(preflightIdentity, calculatedIdentity))
            {
                throw new ArgumentException("Completed preflight identity does not match its immutable evidence.", nameof(preflightIdentity));
            }
        }
        Status = status;
        Specification = specification;
        Candidates = records;
        DiagnosticCodes = diagnostics.ToImmutable();
        ExpectedRetentionCounts = expectedRetentionCounts;
        ActualRetentionCounts = actualRetentionCounts;
        PreflightIdentity = preflightIdentity;
    }

    public WindowSensitivityPreflightLifecycleStatus Status { get; }
    public bool Succeeded => Status == WindowSensitivityPreflightLifecycleStatus.Completed;
    public WindowSensitivitySpecification? Specification { get; }
    public ImmutableArray<WindowSensitivityCandidatePreflight> Candidates { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    public WindowSensitivityPreflightRetentionCounts? ExpectedRetentionCounts { get; }
    public WindowSensitivityPreflightRetentionCounts? ActualRetentionCounts { get; }
    public string? PreflightIdentity { get; }

    internal static WindowSensitivityPreflightResult Completed(WindowSensitivitySpecification specification, IEnumerable<WindowSensitivityCandidatePreflight> candidates, WindowSensitivityPreflightRetentionCounts expectedCounts, WindowSensitivityPreflightRetentionCounts actualCounts, string identity) =>
        new(WindowSensitivityPreflightLifecycleStatus.Completed, specification, candidates, [], expectedCounts, actualCounts, identity);

    internal static WindowSensitivityPreflightResult Failure(WindowSensitivityPreflightLifecycleStatus status, WindowSensitivitySpecification? specification, string diagnosticCode) =>
        new(status, specification, null, [diagnosticCode], null, null, null);

    private static ImmutableArray<WindowSensitivityCandidatePreflight> Materialize(IEnumerable<WindowSensitivityCandidatePreflight> values, int maximumCount, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values);
        ImmutableArray<WindowSensitivityCandidatePreflight>.Builder items = ImmutableArray.CreateBuilder<WindowSensitivityCandidatePreflight>();
        foreach (WindowSensitivityCandidatePreflight value in values)
        {
            if (items.Count >= maximumCount) throw new ArgumentException("Candidate records exceed the effective limit.", parameterName);
            ArgumentNullException.ThrowIfNull(value);
            items.Add(value);
        }
        return items.ToImmutable();
    }

    private static void ValidateRetentionCounts(
        WindowSensitivitySpecification specification,
        ImmutableArray<WindowSensitivityCandidatePreflight> candidates,
        WindowSensitivityPreflightRetentionCounts expected,
        WindowSensitivityPreflightRetentionCounts actual)
    {
        if (RetentionValues(expected).Any(value => value < 0) || RetentionValues(actual).Any(value => value < 0))
        {
            throw new ArgumentException("Retention counts cannot be negative.");
        }

        long configurationRecords = checked((long)candidates.Length * 16);
        long fittingSnapshots = 0;
        long fittingEntries = 0;
        long fittingReferences = 0;
        long snapshotReferences = 0;
        long targetReferences = 0;
        long warmupEntries = 0;
        long populationRecords = 0;
        long supportStates = 0;
        long supportPoints = 0;
        long supportOperands = 0;
        long peakTemporarySupportIndexEntries = 0;
        long diagnosticReferences = 0;
        long warningReferences = 0;
        foreach (WindowSensitivityCandidatePreflight candidate in candidates)
        {
            HashSet<WindowSensitivityFittingSupportSnapshot> snapshots = new(ReferenceEqualityComparer.Instance);
            foreach (WindowSensitivityConfigurationPreflight cell in candidate.Configurations)
            {
                if (cell.FittingSupport is not null)
                {
                    snapshotReferences++;
                    snapshots.Add(cell.FittingSupport);
                }
                if (cell.WarmupSupport is not null) warmupEntries = checked(warmupEntries + cell.WarmupSupport.Values.Length);
                diagnosticReferences = checked(diagnosticReferences + cell.DiagnosticCodes.Length + cell.WarningCodes.Length);
                warningReferences = checked(warningReferences + cell.WarningCodes.Length);
            }
            fittingSnapshots = checked(fittingSnapshots + snapshots.Count);
            foreach (WindowSensitivityFittingSupportSnapshot snapshot in snapshots)
            {
                fittingEntries = checked(fittingEntries + snapshot.AdmittedFittingCount);
                fittingReferences = checked(fittingReferences + snapshot.FittingMappings.Length);
                targetReferences = checked(targetReferences + snapshot.ProspectiveTargets.Length);
            }
            populationRecords = checked(populationRecords + candidate.Populations.Length);
            supportStates = checked(supportStates + candidate.ExpectedSupports.Length);
            foreach (WindowExpectedComparisonSupport support in candidate.ExpectedSupports)
            {
                supportPoints = checked(supportPoints + support.OrderedKeys.Length);
                foreach (WindowExpectedSupportPoint point in support.OrderedKeys)
                {
                    supportOperands = checked(supportOperands + point.OrderedOperands.Length);
                }
                if (support.ConfigurationIndexes.All(index => candidate.Configurations[index].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible))
                {
                    int stencilWidth = support.Domain switch
                    {
                        WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
                        WindowSupportDomain.FirstDifferences => 2,
                        WindowSupportDomain.SecondDifferences => 3,
                        _ => throw new ArgumentOutOfRangeException(nameof(support)),
                    };
                    long currentIndexEntries = checked(support.ConfigurationIndexes.Sum(index =>
                        (long)Math.Max(0, candidate.Configurations[index].ExpectedOutputLength - stencilWidth + 1) * stencilWidth));
                    peakTemporarySupportIndexEntries = Math.Max(peakTemporarySupportIndexEntries, currentIndexEntries);
                }
            }
            diagnosticReferences = checked(diagnosticReferences + candidate.ExclusionReasonCodes.Length);
        }

        if (expected.CandidateRecords != candidates.Length
            || expected.ConfigurationRecords != configurationRecords
            || expected.OriginPopulationRecords != checked((long)candidates.Length * 57)
            || expected.ExpectedSupportStates != checked((long)candidates.Length * 88)
            || expected.FittingSnapshots < fittingSnapshots
            || expected.FittingMappingValueEntries < fittingEntries
            || expected.WarmupMappingValueEntries < warmupEntries
            || expected.FittingSnapshotReferences < snapshotReferences
            || expected.FittingDecimalValueEntries < fittingEntries
            || expected.FittingSourceMappingReferences < fittingReferences
            || expected.WarmupDecimalValueEntries < warmupEntries
            || expected.WarmupSourceMappingReferences < warmupEntries
            || expected.ProspectiveTargetMappingReferences < targetReferences
            || expected.ExpectedSupportPointObjects < supportPoints
            || expected.ExpectedSupportKeyReferences < supportPoints
            || expected.ExpectedSupportOperandOccurrences < supportOperands
            || expected.ExpectedSupportSourceMappingReferences < supportOperands
            || expected.ExpectedSupportConfigurationIndexReferences < supportOperands
            || expected.DiagnosticReferenceOccurrences < diagnosticReferences
            || expected.WarningReferenceOccurrences < warningReferences
            || expected.TemporaryPreparationMappingValueEntries < actual.TemporaryPreparationMappingValueEntries
            || expected.TemporaryPreparationDecimalValueEntries < actual.TemporaryPreparationDecimalValueEntries
            || expected.TemporaryPreparationSourceMappingReferences < actual.TemporaryPreparationSourceMappingReferences
            || expected.TemporarySupportIndexOperandOccurrences < actual.TemporarySupportIndexOperandOccurrences)
        {
            throw new ArgumentException("Expected retention bounds do not cover the retained evidence.", nameof(expected));
        }

        if (actual.CandidateRecords != candidates.Length
            || actual.ConfigurationRecords != configurationRecords
            || actual.FittingSnapshots != fittingSnapshots
            || actual.FittingMappingValueEntries != fittingEntries
            || actual.WarmupMappingValueEntries != warmupEntries
            || actual.OriginPopulationRecords != populationRecords
            || actual.ExpectedSupportStates != supportStates
            || actual.FittingSnapshotReferences != snapshotReferences
            || actual.FittingDecimalValueEntries != fittingEntries
            || actual.FittingSourceMappingReferences != fittingReferences
            || actual.WarmupDecimalValueEntries != warmupEntries
            || actual.WarmupSourceMappingReferences != warmupEntries
            || actual.ProspectiveTargetMappingReferences != targetReferences
            || actual.ExpectedSupportPointObjects != supportPoints
            || actual.ExpectedSupportKeyReferences != supportPoints
            || actual.ExpectedSupportOperandOccurrences != supportOperands
            || actual.ExpectedSupportSourceMappingReferences != supportOperands
            || actual.ExpectedSupportConfigurationIndexReferences != supportOperands
            || actual.DiagnosticReferenceOccurrences != diagnosticReferences
            || actual.WarningReferenceOccurrences != warningReferences
            || actual.TemporaryPreparationMappingValueEntries != actual.TemporaryPreparationDecimalValueEntries
            || actual.TemporaryPreparationMappingValueEntries != actual.TemporaryPreparationSourceMappingReferences
            || actual.PeakTemporarySupportIndexOperandEntries != peakTemporarySupportIndexEntries
            || actual.PeakTemporarySupportIndexOperandEntries > actual.TemporarySupportIndexOperandOccurrences
            || actual.TemporaryPreparationMappingValueEntries > specification.ResourcePolicy.MaximumTemporaryPreparationMappingValueEntries
            || actual.TemporarySupportIndexOperandOccurrences > specification.ResourcePolicy.MaximumExpectedSupportOperandOccurrences
            || actual.ExpectedSupportOperandOccurrences > specification.ResourcePolicy.MaximumExpectedSupportOperandOccurrences - actual.TemporarySupportIndexOperandOccurrences)
        {
            throw new ArgumentException("Actual retention counts contradict the retained evidence or effective resource policy.", nameof(actual));
        }

    }

    private static long[] RetentionValues(WindowSensitivityPreflightRetentionCounts counts) =>
    [
        counts.CandidateRecords, counts.ConfigurationRecords, counts.FittingSnapshots, counts.FittingMappingValueEntries,
        counts.WarmupMappingValueEntries, counts.OriginPopulationRecords, counts.ExpectedSupportStates,
        counts.FittingSnapshotReferences, counts.FittingDecimalValueEntries, counts.FittingSourceMappingReferences,
        counts.WarmupDecimalValueEntries, counts.WarmupSourceMappingReferences, counts.ProspectiveTargetMappingReferences,
        counts.ExpectedSupportPointObjects, counts.ExpectedSupportKeyReferences, counts.ExpectedSupportOperandOccurrences,
        counts.ExpectedSupportSourceMappingReferences, counts.ExpectedSupportConfigurationIndexReferences,
        counts.DiagnosticReferenceOccurrences, counts.WarningReferenceOccurrences,
        counts.TemporaryPreparationMappingValueEntries, counts.TemporaryPreparationDecimalValueEntries,
        counts.TemporaryPreparationSourceMappingReferences, counts.TemporarySupportIndexOperandOccurrences,
        counts.PeakTemporarySupportIndexOperandEntries,
    ];
}

public static class WindowSensitivityPopulationKeys
{
    public static ImmutableArray<string> FixedKeys { get; } = Create();

    private static ImmutableArray<string> Create()
    {
        ImmutableArray<string>.Builder keys = ImmutableArray.CreateBuilder<string>(57);
        foreach (WindowSensitivityWindowDefinition window in WindowSensitivityWindowDefinition.FixedPolicies)
        foreach (string transformation in new[] { "E01", "E02", "E03", "E04" })
            keys.Add($"P-IND-{window.Identifier}-{transformation}");
        foreach (WindowSensitivityWindowDefinition window in WindowSensitivityWindowDefinition.FixedPolicies)
            keys.Add($"P-C01-{window.Identifier}-FOURWAY");
        foreach (WindowSensitivityWindowDefinition window in WindowSensitivityWindowDefinition.FixedPolicies)
        foreach (string transformation in new[] { "E02", "E03", "E04" })
            keys.Add($"P-C01-{window.Identifier}-E01-{transformation}");
        foreach (string window in new[] { "W01", "W03", "W04" })
        foreach (string transformation in new[] { "E01", "E02", "E03", "E04" })
            keys.Add($"P-C02-{window}-W02-{transformation}");
        foreach (string window in new[] { "W01", "W03", "W04" })
        foreach (string transformation in new[] { "E01", "E02", "E03", "E04" })
            keys.Add($"P-C03-{window}-W02-{transformation}");
        keys.Add("P-MATRIX16-REALIZED");
        return keys.ToImmutable();
    }
}

public static class WindowExpectedSupportKeys
{
    public static ImmutableArray<string> ForCandidate { get; } = Create();

    public static WindowExpectedSupportDefinition GetDefinition(string supportKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supportKey);
        foreach (string domainIdentifier in new[] { "second-differences", "first-differences", "residuals", "levels" })
        {
            string suffix = "-" + domainIdentifier;
            if (!supportKey.EndsWith(suffix, StringComparison.Ordinal)) continue;
            string prefix = supportKey[..^suffix.Length];
            WindowSupportDomain domain = domainIdentifier switch
            {
                "levels" => WindowSupportDomain.Levels,
                "residuals" => WindowSupportDomain.EndpointAlignedResiduals,
                "first-differences" => WindowSupportDomain.FirstDifferences,
                "second-differences" => WindowSupportDomain.SecondDifferences,
                _ => throw new ArgumentOutOfRangeException(nameof(supportKey)),
            };
            string[] parts = prefix.Split('-');
            if (parts.Length == 1 && parts[0] == "ALL16")
            {
                return new WindowExpectedSupportDefinition(supportKey, WindowExpectedSupportRole.Complete16Matrix, domain, Enumerable.Range(0, 16).ToImmutableArray());
            }
            if (parts.Length == 4 && parts[0] == "C01")
            {
                int window = FixedWindowIndex(parts[1]);
                int transformation = FixedTransformationIndex(parts[3]);
                return new WindowExpectedSupportDefinition(supportKey, WindowExpectedSupportRole.C01Pair, domain, [window * 4, window * 4 + transformation]);
            }
            if (parts.Length == 4 && parts[0] == "C03" && parts[2] == "W02")
            {
                int window = FixedWindowIndex(parts[1]);
                int transformation = FixedTransformationIndex(parts[3]);
                if (window == 1) throw new ArgumentException("C03 support cannot compare W02 with itself.", nameof(supportKey));
                return new WindowExpectedSupportDefinition(supportKey, WindowExpectedSupportRole.C03Pair, domain, [window * 4 + transformation, 4 + transformation]);
            }
        }
        throw new ArgumentException("Support key is not part of the fixed comparison inventory.", nameof(supportKey));
    }

    private static ImmutableArray<string> Create()
    {
        ImmutableArray<string>.Builder keys = ImmutableArray.CreateBuilder<string>(88);
        foreach (string window in new[] { "W01", "W02", "W03", "W04" })
        foreach (string transformation in new[] { "E02", "E03", "E04" })
        foreach (string domain in new[] { "levels", "residuals", "first-differences" })
            keys.Add($"C01-{window}-E01-{transformation}-{domain}");
        foreach (string window in new[] { "W01", "W03", "W04" })
        foreach (string transformation in new[] { "E01", "E02", "E03", "E04" })
        foreach (string domain in new[] { "levels", "residuals", "first-differences", "second-differences" })
            keys.Add($"C03-{window}-W02-{transformation}-{domain}");
        foreach (string domain in new[] { "levels", "residuals", "first-differences", "second-differences" })
            keys.Add($"ALL16-{domain}");
        return keys.ToImmutable();
    }

    private static int FixedWindowIndex(string identifier) => identifier switch
    {
        "W01" => 0,
        "W02" => 1,
        "W03" => 2,
        "W04" => 3,
        _ => throw new ArgumentException("Unknown fixed window identifier.", nameof(identifier)),
    };

    private static int FixedTransformationIndex(string identifier) => identifier switch
    {
        "E01" => 0,
        "E02" => 1,
        "E03" => 2,
        "E04" => 3,
        _ => throw new ArgumentException("Unknown fixed transformation identifier.", nameof(identifier)),
    };
}

public sealed record WindowExpectedSupportDefinition(
    string SupportKey,
    WindowExpectedSupportRole Role,
    WindowSupportDomain Domain,
    ImmutableArray<int> ConfigurationIndexes);

internal static class WindowSensitivityPreflightSemanticValidator
{
    public static void Validate(
        WindowSensitivitySpecification specification,
        WindowSensitivityScheduledOrigin origin,
        DateTimeOffset? informationCutoffUtc,
        ImmutableArray<WindowSensitivityConfigurationPreflight> configurations,
        ImmutableArray<WindowPopulationEligibility> populations,
        ImmutableArray<WindowExpectedComparisonSupport> supports,
        ImmutableArray<string> exclusionReasonCodes,
        CancellationToken cancellationToken)
    {
        bool anyEligible = configurations.Any(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible);
        if (specification.AdmissionMode == DescriptiveExperimentAdmissionMode.Retrospective && informationCutoffUtc.HasValue
            || informationCutoffUtc.HasValue && (informationCutoffUtc.Value == default || informationCutoffUtc.Value.Offset != TimeSpan.Zero)
            || anyEligible && !informationCutoffUtc.HasValue && specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime)
        {
            throw new ArgumentException("Candidate cutoff evidence is inconsistent with its admission mode.", nameof(informationCutoffUtc));
        }

        ImmutableArray<string>.Builder expectedExclusions = ImmutableArray.CreateBuilder<string>();
        for (int index = 0; index < configurations.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowSensitivityConfigurationPreflight cell = configurations[index];
            ValidateCell(specification, origin, informationCutoffUtc, cell, index);
            if (cell.ExclusionReasonCode is not null && !expectedExclusions.Contains(cell.ExclusionReasonCode))
            {
                expectedExclusions.Add(cell.ExclusionReasonCode);
            }
        }
        if (!expectedExclusions.ToImmutable().SequenceEqual(exclusionReasonCodes, StringComparer.Ordinal))
        {
            throw new ArgumentException("Candidate exclusion reasons must exactly reflect the ordered cell evidence.", nameof(exclusionReasonCodes));
        }

        ValidatePopulations(specification, origin, configurations, populations);
        ValidateSupports(configurations, supports, cancellationToken);
    }

    private static void ValidateCell(
        WindowSensitivitySpecification specification,
        WindowSensitivityScheduledOrigin origin,
        DateTimeOffset? cutoff,
        WindowSensitivityConfigurationPreflight cell,
        int configurationIndex)
    {
        WindowSensitivityConfiguration configuration = WindowSensitivityConfiguration.FixedMatrix[configurationIndex];
        if (cell.Configuration.CombinedConfigurationIdentity != configuration.CombinedConfigurationIdentity)
        {
            throw new ArgumentException("Cell configuration identity differs from its fixed matrix position.", nameof(cell));
        }
        if (cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Excluded)
        {
            if (!ExclusionMatchesStatus(cell, configuration))
            {
                throw new ArgumentException("Cell exclusion reason and preparation status contradict each other.", nameof(cell));
            }
            return;
        }

        WindowSensitivityFittingSupportSnapshot snapshot = cell.FittingSupport!;
        WindowSensitivityWarmupSupport warmup = cell.WarmupSupport!;
        ObservationDomainSeriesMetadata metadata = snapshot.Metadata;
        DescriptiveExperimentSourceReference source = specification.Source;
        int expectedFittingCount = configuration.Window.FittingCount ?? cell.AdmittedFittingObservationCount!.Value;
        int expectedWarmup = configuration.Window.Policy == WindowSensitivityWindowPolicy.RollingObservationCount
            ? configuration.RequiredRollingWarmup
            : 0;
        int expectedPrefix = configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
            ? configuration.ExpectedExpandingOmittedPrefix
            : 0;
        List<string> mismatches = [];
        if (cell.PreparationStatusCode != "Ready") mismatches.Add("preparationStatus");
        if (snapshot.WindowIdentifier != configuration.WindowIdentifier || snapshot.Policy != configuration.Window.Policy
            || snapshot.RequestedFittingCount != configuration.Window.FittingCount) mismatches.Add("window");
        if (cell.AdmittedFittingObservationCount != expectedFittingCount || snapshot.AdmittedFittingCount != expectedFittingCount
            || metadata.EffectiveFittingObservationCount != expectedFittingCount
            || metadata.RequestedFittingObservationCount != configuration.Window.FittingCount) mismatches.Add("fittingCount");
        if (warmup.Values.Length != expectedWarmup || warmup.Mappings.Length != expectedWarmup) mismatches.Add("warmupCount");
        if (cell.ExpectedOmittedPrefix != expectedPrefix || cell.ExpectedOutputLength != expectedFittingCount - expectedPrefix) mismatches.Add("outputCoordinates");
        if (metadata.HistoricalImportId != source.HistoricalImportId
            || metadata.HistoricalImportFingerprint != source.ContentFingerprint
            || metadata.SourceSha256 != source.SourceChecksumSha256
            || metadata.SourceIdentifier != source.SourceIdentifier
            || metadata.DatasetIdentifier != source.DatasetIdentifier) mismatches.Add("sourceIdentity");
        if (metadata.Instrument.InstrumentId != source.Instrument.InstrumentId
            || metadata.Instrument.Symbol != source.Instrument.Symbol
            || metadata.Instrument.Exchange != source.Instrument.Exchange
            || metadata.Instrument.Currency != source.Instrument.Currency
            || metadata.Instrument.AssetType != source.Instrument.AssetType) mismatches.Add("instrument");
        if (metadata.PriceBasis != source.PriceBasisIdentifier || metadata.PriceAdjustmentPolicy != source.PriceAdjustmentPolicy
            || metadata.ProviderAdjustmentMethodology != source.AdjustmentMethodology) mismatches.Add("priceBasis");
        if (metadata.AvailabilityPolicyIdentifier != source.AvailabilityPolicyIdentifier) mismatches.Add("availabilityPolicy");
        if (metadata.ProviderRevisionIdentifier != source.SourceRevisionIdentifier) mismatches.Add("sourceRevision");
        if (metadata.SourceRetrievedAtUtc != source.SourceRetrievedAtUtc) mismatches.Add("sourceRetrievedAt");
        if (metadata.HistoricalEvidenceIndependentlyVerified != source.HistoricalEvidenceIndependentlyVerified) mismatches.Add("evidenceVerification");
        if (metadata.CalendarIdentifier != specification.CalendarIdentifier
            || metadata.CalendarVersion != specification.CalendarVersion
            || !metadata.ExceptionalCalendarClosures.SequenceEqual(specification.ExceptionalCalendarClosures)) mismatches.Add("calendar");
        if (metadata.AdmissionMode.ToString() != specification.AdmissionMode.ToString()
            || metadata.GapPolicy != specification.MissingSessionPolicy) mismatches.Add("admission");
        if (metadata.OriginSession != origin.SessionDate || metadata.InformationCutoffUtc != cutoff) mismatches.Add("originCutoff");
        if (warmup.FittingSupportIdentity != snapshot.FittingSupportIdentity) mismatches.Add("warmupSnapshot");
        if (configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
            && snapshot.AdmittedFittingCount > specification.ResourcePolicy.MaximumExpandingFittingObservations) mismatches.Add("expandingResourceLimit");
        if ((long)snapshot.AdmittedFittingCount + warmup.Values.Length > specification.ResourcePolicy.MaximumPreparedObservations) mismatches.Add("preparedResourceLimit");
        if (mismatches.Count > 0)
        {
            throw new ArgumentException($"Eligible cell support contradicts the specification: {string.Join(",", mismatches)}.", nameof(cell));
        }

        for (int index = 0; index < snapshot.FittingMappings.Length; index++)
        {
            ObservationCoordinateMapping mapping = snapshot.FittingMappings[index];
            if (mapping.NumericalCoordinate != index
                || mapping.OriginalSessionDate > origin.SessionDate
                || index > 0 && mapping.OriginalSessionDate <= snapshot.FittingMappings[index - 1].OriginalSessionDate
                || specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
                    && (!mapping.DataAvailableAtUtc.HasValue
                        || mapping.DataAvailableAtUtc.Value > cutoff!.Value
                        || mapping.AvailabilityEvidence != ObservationAvailabilityEvidence.AvailableByCutoff))
            {
                throw new ArgumentException("Fitting support contains a mapping outside its authoritative coordinate or availability domain.", nameof(cell));
            }
        }
        if (snapshot.FittingMappings[0].OriginalSessionDate != metadata.FittingStartSession
            || snapshot.FittingMappings[^1].OriginalSessionDate != origin.SessionDate)
        {
            throw new ArgumentException("Fitting boundary metadata differs from the retained coordinate mappings.", nameof(cell));
        }
        for (int index = 0; index < snapshot.ProspectiveTargets.Length; index++)
        {
            ObservationDomainTarget target = snapshot.ProspectiveTargets[index];
            if (target.Horizon != index + 1 || target.NumericalCoordinate != snapshot.AdmittedFittingCount - 1 + target.Horizon
                || target.TargetSession <= origin.SessionDate || index > 0 && target.TargetSession <= snapshot.ProspectiveTargets[index - 1].TargetSession)
            {
                throw new ArgumentException("Prospective target mapping is inconsistent with the fitting coordinate domain.", nameof(cell));
            }
        }
    }

    private static bool ExclusionMatchesStatus(WindowSensitivityConfigurationPreflight cell, WindowSensitivityConfiguration configuration)
    {
        string reason = cell.ExclusionReasonCode!;
        if (reason is "aetherion.a2.window_preflight.candidate_observation_missing"
            or "aetherion.a2.window_preflight.origin_cutoff_evidence_missing")
        {
            return cell.PreparationStatusCode == "OriginUnavailable" && cell.AdmittedFittingObservationCount is null;
        }
        if (reason == "aetherion.a2.window_preflight.expanding_minimum_not_met")
        {
            return configuration.Window.Policy == WindowSensitivityWindowPolicy.ExpandingHistory
                && cell.PreparationStatusCode == "ExpandingMinimumNotMet"
                && cell.AdmittedFittingObservationCount is >= 1 and < 256;
        }
        string expectedStatus = reason switch
        {
            "aetherion.a2.window_preflight.origin_invalid" => "OriginInvalid",
            "aetherion.a2.window_preflight.origin_unavailable_at_cutoff" => "OriginUnavailable",
            "aetherion.a2.window_preflight.insufficient_fitting_history" => "InsufficientHistory",
            "aetherion.a2.window_preflight.insufficient_warmup_history" => "InsufficientWarmup",
            "aetherion.a2.window_preflight.gap_policy_exclusion" => "MissingSessionsRejected",
            _ => string.Empty,
        };
        return expectedStatus.Length > 0 && cell.PreparationStatusCode == expectedStatus;
    }

    private static void ValidatePopulations(
        WindowSensitivitySpecification specification,
        WindowSensitivityScheduledOrigin origin,
        ImmutableArray<WindowSensitivityConfigurationPreflight> configurations,
        ImmutableArray<WindowPopulationEligibility> populations)
    {
        bool Eligible(int window, int transformation) =>
            configurations[(window * 4) + transformation].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible;
        ImmutableArray<(string Key, bool Eligible)>.Builder expected = ImmutableArray.CreateBuilder<(string, bool)>(57);
        for (int index = 0; index < 16; index++)
        {
            expected.Add((WindowSensitivityPopulationKeys.FixedKeys[index], configurations[index].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible));
        }
        for (int window = 0; window < 4; window++)
        {
            expected.Add((WindowSensitivityPopulationKeys.FixedKeys[16 + window], Enumerable.Range(0, 4).All(transformation => Eligible(window, transformation))));
        }
        int populationIndex = 20;
        for (int window = 0; window < 4; window++)
        for (int transformation = 1; transformation < 4; transformation++)
        {
            expected.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(window, 0) && Eligible(window, transformation)));
        }
        foreach (int window in new[] { 0, 2, 3 })
        for (int transformation = 0; transformation < 4; transformation++)
        {
            expected.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(window, transformation) && Eligible(1, transformation)));
        }
        foreach (int window in new[] { 0, 2, 3 })
        for (int transformation = 0; transformation < 4; transformation++)
        {
            expected.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex++], Eligible(window, transformation) && Eligible(1, transformation)));
        }
        expected.Add((WindowSensitivityPopulationKeys.FixedKeys[populationIndex], configurations.All(cell => cell.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible)));
        for (int index = 0; index < expected.Count; index++)
        {
            (string key, bool eligible) = expected[index];
            WindowPopulationEligibility population = populations[index];
            string identity = WindowSensitivityIdentity.CalculatePopulationIdentity(
                specification.SpecificationIdentity,
                origin.ScheduleOrdinal,
                origin.SessionDate,
                key,
                eligible);
            if (population.PopulationKey != key || population.Eligible != eligible || population.PopulationIdentity != identity)
            {
                throw new ArgumentException("Population membership or identity is inconsistent with the exact cell inventory.", nameof(populations));
            }
        }
    }

    private static void ValidateSupports(
        ImmutableArray<WindowSensitivityConfigurationPreflight> configurations,
        ImmutableArray<WindowExpectedComparisonSupport> supports,
        CancellationToken cancellationToken)
    {
        for (int supportIndex = 0; supportIndex < supports.Length; supportIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WindowExpectedComparisonSupport support = supports[supportIndex];
            WindowExpectedSupportDefinition definition = WindowExpectedSupportKeys.GetDefinition(WindowExpectedSupportKeys.ForCandidate[supportIndex]);
            if (support.SupportKey != definition.SupportKey || support.Role != definition.Role || support.Domain != definition.Domain
                || !support.ConfigurationIndexes.SequenceEqual(definition.ConfigurationIndexes))
            {
                throw new ArgumentException("Expected support key, role, domain, and configuration inventory must match its fixed definition.", nameof(supports));
            }
            bool allEligible = definition.ConfigurationIndexes.All(index => configurations[index].EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible);
            if (!allEligible)
            {
                if (support.ExpectedState != WindowExpectedSupportState.Unavailable
                    || support.UnavailableReasonCode != "required_configuration_ineligible"
                    || !support.OrderedKeys.IsEmpty)
                {
                    throw new ArgumentException("Expected support availability contradicts required configuration eligibility.", nameof(supports));
                }
                continue;
            }

            Dictionary<string, ImmutableArray<WindowExpectedSupportOperand>>[] indexed = definition.ConfigurationIndexes
                .Select(index => BuildSupportPointIndex(configurations[index], index, definition.Domain, cancellationToken))
                .ToArray();
            ImmutableArray<WindowExpectedSupportPoint>.Builder expectedPoints = ImmutableArray.CreateBuilder<WindowExpectedSupportPoint>();
            foreach (KeyValuePair<string, ImmutableArray<WindowExpectedSupportOperand>> entry in indexed[0].OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!indexed.Skip(1).All(map => map.ContainsKey(entry.Key))) continue;
                ImmutableArray<WindowExpectedSupportOperand>.Builder operands = ImmutableArray.CreateBuilder<WindowExpectedSupportOperand>();
                foreach (Dictionary<string, ImmutableArray<WindowExpectedSupportOperand>> map in indexed)
                {
                    operands.AddRange(map[entry.Key]);
                }
                expectedPoints.Add(new WindowExpectedSupportPoint(entry.Key, operands));
            }
            ImmutableArray<WindowExpectedSupportPoint> expected = expectedPoints.ToImmutable();
            WindowExpectedSupportState expectedState = expected.IsEmpty ? WindowExpectedSupportState.DefinedEmpty : WindowExpectedSupportState.Available;
            if (support.ExpectedState != expectedState || support.UnavailableReasonCode is not null || support.OrderedKeys.Length != expected.Length)
            {
                throw new ArgumentException("Expected support state or membership does not match reconstructed source-coordinate support.", nameof(supports));
            }
            for (int pointIndex = 0; pointIndex < expected.Length; pointIndex++)
            {
                WindowExpectedSupportPoint actualPoint = support.OrderedKeys[pointIndex];
                WindowExpectedSupportPoint expectedPoint = expected[pointIndex];
                if (actualPoint.AuthoritativeKey != expectedPoint.AuthoritativeKey
                    || actualPoint.OrderedOperands.Length != expectedPoint.OrderedOperands.Length)
                {
                    throw new ArgumentException("Expected support contains a missing, fabricated, or reordered point.", nameof(supports));
                }
                for (int operandIndex = 0; operandIndex < expectedPoint.OrderedOperands.Length; operandIndex++)
                {
                    if (actualPoint.OrderedOperands[operandIndex] != expectedPoint.OrderedOperands[operandIndex])
                    {
                        throw new ArgumentException("Expected support operands differ from the referenced fitting snapshot mappings.", nameof(supports));
                    }
                }
            }
        }
    }

    private static Dictionary<string, ImmutableArray<WindowExpectedSupportOperand>> BuildSupportPointIndex(
        WindowSensitivityConfigurationPreflight cell,
        int configurationIndex,
        WindowSupportDomain domain,
        CancellationToken cancellationToken)
    {
        WindowSensitivityFittingSupportSnapshot snapshot = cell.FittingSupport!;
        int stencilWidth = domain switch
        {
            WindowSupportDomain.Levels or WindowSupportDomain.EndpointAlignedResiduals => 1,
            WindowSupportDomain.FirstDifferences => 2,
            WindowSupportDomain.SecondDifferences => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(domain)),
        };
        Dictionary<string, ImmutableArray<WindowExpectedSupportOperand>> points = new(StringComparer.Ordinal);
        int pointCount = Math.Max(0, cell.ExpectedOutputLength - stencilWidth + 1);
        for (int resultIndex = 0; resultIndex < pointCount; resultIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int endpointCoordinate = checked(cell.ExpectedOmittedPrefix + resultIndex + stencilWidth - 1);
            decimal evaluationCoordinate = endpointCoordinate - (domain switch
            {
                WindowSupportDomain.FirstDifferences => 0.5m,
                WindowSupportDomain.SecondDifferences => 1m,
                _ => 0m,
            });
            ImmutableArray<string>.Builder endpointIdentities = ImmutableArray.CreateBuilder<string>(stencilWidth);
            ImmutableArray<WindowExpectedSupportOperand>.Builder operands = ImmutableArray.CreateBuilder<WindowExpectedSupportOperand>(stencilWidth);
            for (int stencilIndex = 0; stencilIndex < stencilWidth; stencilIndex++)
            {
                int operandLocalIndex = checked(resultIndex + stencilIndex);
                int fittingCoordinate = checked(cell.ExpectedOmittedPrefix + operandLocalIndex);
                ObservationCoordinateMapping mapping = snapshot.FittingMappings[fittingCoordinate];
                endpointIdentities.Add(WindowSensitivityIdentity.CalculateSourceEndpointIdentity(snapshot.Metadata, mapping));
                operands.Add(new WindowExpectedSupportOperand(
                    configurationIndex,
                    resultIndex,
                    operandLocalIndex,
                    fittingCoordinate,
                    evaluationCoordinate,
                    endpointCoordinate,
                    mapping));
            }
            string key = WindowSensitivityIdentity.CalculateSourceStencilIdentity(domain, endpointIdentities.ToImmutable());
            if (!points.TryAdd(key, operands.ToImmutable()))
            {
                throw new ArgumentException("Referenced fitting support contains duplicate source stencils.", nameof(cell));
            }
        }
        return points;
    }
}
