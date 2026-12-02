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
    public WindowExpectedSupportOperand(int configurationIndex, int localNumericalIndex, int fittingRelativeCoordinate, ObservationCoordinateMapping sourceMapping)
    {
        if (configurationIndex is < 0 or >= 16 || localNumericalIndex < 0 || fittingRelativeCoordinate < 0) throw new ArgumentOutOfRangeException(nameof(configurationIndex));
        ArgumentNullException.ThrowIfNull(sourceMapping);
        ConfigurationIndex = configurationIndex;
        LocalNumericalIndex = localNumericalIndex;
        FittingRelativeCoordinate = fittingRelativeCoordinate;
        SourceMapping = sourceMapping;
    }

    public int ConfigurationIndex { get; }
    public int LocalNumericalIndex { get; }
    public int FittingRelativeCoordinate { get; }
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
        WindowSensitivityScheduledOrigin origin,
        DateTimeOffset? informationCutoffUtc,
        IEnumerable<WindowSensitivityConfigurationPreflight> configurations,
        IEnumerable<WindowPopulationEligibility> populations,
        IEnumerable<WindowExpectedComparisonSupport> expectedSupports,
        IEnumerable<string> exclusionReasonCodes)
    {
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
        if (Configurations.All(configuration => configuration.EligibilityStatus == WindowSensitivityEligibilityStatus.Eligible) != (ExclusionReasonCodes.Length == 0))
        {
            throw new ArgumentException("Candidate exclusion reasons must reflect its configuration eligibility.", nameof(exclusionReasonCodes));
        }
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
        foreach (string value in values)
        {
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
    long ExpectedSupportKeyEntries,
    long DiagnosticReferenceOccurrences,
    long WarningReferenceOccurrences,
    long TemporaryPreparationMappingValueEntries);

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
}
