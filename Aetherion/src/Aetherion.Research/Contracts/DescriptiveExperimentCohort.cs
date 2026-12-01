using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Contracts;
using Aetherion.Domain.Entities;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Contracts;

public enum DescriptiveExperimentEligibilityStatus
{
    Eligible = 0,
    Excluded = 1,
}

public sealed class DescriptiveExperimentConfigurationPreflight
{
    private const int MaximumDiagnosticCodes = 64;

    public DescriptiveExperimentConfigurationPreflight(
        string experimentIdentifier,
        string transformationConfigurationIdentity,
        int requiredFittingObservationCount,
        int requiredWarmupObservationCount,
        DescriptiveExperimentEligibilityStatus eligibilityStatus,
        string? exclusionReasonCode,
        string preparationStatusCode,
        IEnumerable<string> diagnosticCodes,
        string? fittingSupportIdentity,
        string? warmupSupportIdentity,
        bool diagnosticCodesTruncated = false)
    {
        ExperimentIdentifier = DescriptiveExperimentSourceReference.RequireText(experimentIdentifier, nameof(experimentIdentifier));
        TransformationConfigurationIdentity = DescriptiveExperimentSourceReference.RequireText(transformationConfigurationIdentity, nameof(transformationConfigurationIdentity));
        if (requiredFittingObservationCount != DescriptiveExperimentSpecification.FittingObservationCount || requiredWarmupObservationCount is < 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredFittingObservationCount));
        }

        if (!Enum.IsDefined(eligibilityStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(eligibilityStatus));
        }

        PreparationStatusCode = DescriptiveExperimentSourceReference.RequireText(preparationStatusCode, nameof(preparationStatusCode));
        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        ImmutableArray<string>.Builder diagnostics = ImmutableArray.CreateBuilder<string>();
        int consumedDiagnosticCodes = 0;
        foreach (string diagnosticCode in diagnosticCodes)
        {
            if (consumedDiagnosticCodes++ >= MaximumDiagnosticCodes)
            {
                throw new ArgumentException("Configuration diagnostics exceed the bounded code limit.", nameof(diagnosticCodes));
            }

            string normalized = DescriptiveExperimentSourceReference.RequireText(diagnosticCode, nameof(diagnosticCodes));
            if (!diagnostics.Contains(normalized)) diagnostics.Add(normalized);
        }

        DiagnosticCodes = diagnostics.ToImmutable();
        DiagnosticCodesTruncated = diagnosticCodesTruncated;
        ExclusionReasonCode = exclusionReasonCode is null ? null : DescriptiveExperimentSourceReference.RequireText(exclusionReasonCode, nameof(exclusionReasonCode));
        FittingSupportIdentity = fittingSupportIdentity is null
            ? null
            : DescriptiveExperimentSourceReference.RequireVersionedIdentity(fittingSupportIdentity, DescriptiveExperimentSupportFingerprinter.FittingSupportSchemaIdentifier, nameof(fittingSupportIdentity));
        WarmupSupportIdentity = warmupSupportIdentity is null
            ? null
            : DescriptiveExperimentSourceReference.RequireVersionedIdentity(warmupSupportIdentity, DescriptiveExperimentSupportFingerprinter.WarmupSupportSchemaIdentifier, nameof(warmupSupportIdentity));
        if (eligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible
            ? ExclusionReasonCode is not null || FittingSupportIdentity is null || WarmupSupportIdentity is null || PreparationStatusCode != "Ready"
            : ExclusionReasonCode is null
                || WarmupSupportIdentity is not null
                || PreparationStatusCode is "Ready" or not ("OriginInvalid" or "OriginUnavailable" or "InsufficientHistory" or "InsufficientWarmup" or "MissingSessionsRejected"))
        {
            throw new ArgumentException("Eligibility, support identities, preparation status, and exclusion reason are inconsistent.");
        }

        RequiredFittingObservationCount = requiredFittingObservationCount;
        RequiredWarmupObservationCount = requiredWarmupObservationCount;
        EligibilityStatus = eligibilityStatus;
    }

    public string ExperimentIdentifier { get; }
    public string TransformationConfigurationIdentity { get; }
    public int RequiredFittingObservationCount { get; }
    public int RequiredWarmupObservationCount { get; }
    public DescriptiveExperimentEligibilityStatus EligibilityStatus { get; }
    public string? ExclusionReasonCode { get; }
    public string PreparationStatusCode { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    public bool DiagnosticCodesTruncated { get; }
    public string? FittingSupportIdentity { get; }
    public string? WarmupSupportIdentity { get; }
}

public sealed class DescriptiveExperimentCandidateOrigin
{
    private const int MaximumExclusionReasonCodes = 64;

    public DescriptiveExperimentCandidateOrigin(
        int candidateOrdinal,
        DateOnly scheduledOriginDate,
        DateTimeOffset? informationCutoffUtc,
        IEnumerable<DescriptiveExperimentConfigurationPreflight> configurations,
        bool commonCohortMember,
        IEnumerable<string> exclusionReasonCodes,
        DescriptiveExperimentFittingSupport? fittingSupport = null)
    {
        if (candidateOrdinal < 0 || scheduledOriginDate == default)
        {
            throw new ArgumentOutOfRangeException(nameof(candidateOrdinal));
        }

        if (informationCutoffUtc.HasValue && informationCutoffUtc.Value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Origin cutoff must be expressed in UTC.", nameof(informationCutoffUtc));
        }

        ArgumentNullException.ThrowIfNull(configurations);
        ImmutableArray<DescriptiveExperimentConfigurationPreflight>.Builder configurationBuilder = ImmutableArray.CreateBuilder<DescriptiveExperimentConfigurationPreflight>(4);
        foreach (DescriptiveExperimentConfigurationPreflight configuration in configurations)
        {
            if (configurationBuilder.Count >= DescriptiveExperimentResourcePolicy.FixedConfigurationCount)
            {
                throw new ArgumentException("Every candidate must have exactly four configuration records.", nameof(configurations));
            }

            ArgumentNullException.ThrowIfNull(configuration);
            configurationBuilder.Add(configuration);
        }

        if (configurationBuilder.Count != DescriptiveExperimentResourcePolicy.FixedConfigurationCount)
        {
            throw new ArgumentException("Every candidate must have exactly four configuration records.", nameof(configurations));
        }

        for (int index = 0; index < configurationBuilder.Count; index++)
        {
            DescriptiveExperimentConfiguration expected = DescriptiveExperimentConfiguration.FixedMatrix[index];
            DescriptiveExperimentConfigurationPreflight actual = configurationBuilder[index];
            if (actual.ExperimentIdentifier != expected.ExperimentIdentifier
                || actual.TransformationConfigurationIdentity != expected.Transformation.ConfigurationIdentity
                || actual.RequiredWarmupObservationCount != expected.RequiredWarmupObservationCount)
            {
                throw new ArgumentException("Configuration records must follow canonical E01-E04 order and requirements.", nameof(configurations));
            }
        }

        Configurations = configurationBuilder.ToImmutable();
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> eligible = Configurations
            .Where(item => item.EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible)
            .ToImmutableArray();
        bool allEligible = eligible.Length == DescriptiveExperimentResourcePolicy.FixedConfigurationCount;
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> knownSupports = Configurations
            .Where(item => item.FittingSupportIdentity is not null)
            .ToImmutableArray();
        bool commonSupport = knownSupports.Length > 0 && knownSupports.All(item => item.FittingSupportIdentity == knownSupports[0].FittingSupportIdentity);
        if (commonCohortMember != (allEligible && commonSupport))
        {
            throw new ArgumentException("Common-cohort membership requires all four eligible configurations with identical fitting support.", nameof(commonCohortMember));
        }

        ArgumentNullException.ThrowIfNull(exclusionReasonCodes);
        ImmutableArray<string>.Builder reasonBuilder = ImmutableArray.CreateBuilder<string>();
        int consumedExclusionReasons = 0;
        foreach (string reason in exclusionReasonCodes)
        {
            if (consumedExclusionReasons++ >= MaximumExclusionReasonCodes)
            {
                throw new ArgumentException("Candidate exclusion reasons exceed the bounded code limit.", nameof(exclusionReasonCodes));
            }

            string normalized = DescriptiveExperimentSourceReference.RequireText(reason, nameof(exclusionReasonCodes));
            if (!reasonBuilder.Contains(normalized)) reasonBuilder.Add(normalized);
        }

        if (commonCohortMember && reasonBuilder.Count != 0)
        {
            throw new ArgumentException("Common-cohort members cannot carry exclusion reasons.", nameof(exclusionReasonCodes));
        }

        if (!commonCohortMember && reasonBuilder.Count == 0)
        {
            throw new ArgumentException("Excluded candidates require explicit stable exclusion reasons.", nameof(exclusionReasonCodes));
        }

        ImmutableArray<string> expectedExclusionReasons = Configurations
            .Where(item => item.ExclusionReasonCode is not null)
            .Select(item => item.ExclusionReasonCode!)
            .Distinct(StringComparer.Ordinal)
            .ToImmutableArray();
        if (!reasonBuilder.SequenceEqual(expectedExclusionReasons, StringComparer.Ordinal))
        {
            throw new ArgumentException("Candidate exclusion reasons must match the ordered configuration exclusions.", nameof(exclusionReasonCodes));
        }

        CandidateOrdinal = candidateOrdinal;
        ScheduledOriginDate = scheduledOriginDate;
        InformationCutoffUtc = informationCutoffUtc;
        CommonCohortMember = commonCohortMember;
        ExclusionReasonCodes = reasonBuilder.ToImmutable();
        if (knownSupports.Length > 0 && !commonSupport)
        {
            throw new ArgumentException("Known configuration fitting-support identities must agree.", nameof(configurations));
        }

        FittingSupportIdentity = knownSupports.IsEmpty ? null : knownSupports[0].FittingSupportIdentity;
        if (fittingSupport is not null && fittingSupport.FittingSupportIdentity != FittingSupportIdentity)
        {
            throw new ArgumentException("Published fitting support must match the candidate's derived fitting-support identity.", nameof(fittingSupport));
        }

        if (knownSupports.Length > 0 && fittingSupport is null)
        {
            throw new ArgumentException("Known fitting support requires one retained immutable fitting-support snapshot.", nameof(fittingSupport));
        }

        if (fittingSupport is not null)
        {
            ValidateFittingSupportForCandidate(fittingSupport, scheduledOriginDate, informationCutoffUtc, eligible);
        }

        FittingSupport = fittingSupport;
    }

    public int CandidateOrdinal { get; }
    public DateOnly ScheduledOriginDate { get; }
    public DateTimeOffset? InformationCutoffUtc { get; }
    public ImmutableArray<DescriptiveExperimentConfigurationPreflight> Configurations { get; }
    public bool CommonCohortMember { get; }
    public ImmutableArray<string> ExclusionReasonCodes { get; }
    public string? FittingSupportIdentity { get; }
    public DescriptiveExperimentFittingSupport? FittingSupport { get; }

    private static void ValidateFittingSupportForCandidate(
        DescriptiveExperimentFittingSupport fittingSupport,
        DateOnly scheduledOriginDate,
        DateTimeOffset? informationCutoffUtc,
        ImmutableArray<DescriptiveExperimentConfigurationPreflight> eligibleConfigurations)
    {
        ObservationDomainSeriesMetadata metadata = fittingSupport.Metadata;
        ObservationDomainAdmissionMode expectedAdmissionMode = informationCutoffUtc.HasValue
            ? ObservationDomainAdmissionMode.StrictPointInTime
            : ObservationDomainAdmissionMode.Retrospective;
        if (metadata.OriginSession != scheduledOriginDate
            || metadata.InformationCutoffUtc != informationCutoffUtc
            || metadata.AdmissionMode != expectedAdmissionMode
            || metadata.EffectiveFittingObservationCount != DescriptiveExperimentSpecification.FittingObservationCount
            || metadata.WindowPolicy != ObservationWindowPolicy.RollingObservationCount
            || metadata.RequestedFittingObservationCount != DescriptiveExperimentSpecification.FittingObservationCount
            || fittingSupport.OriginalCoordinateMappings.Length != DescriptiveExperimentSpecification.FittingObservationCount
            || fittingSupport.OriginalCoordinateMappings[0].NumericalCoordinate != 0
            || fittingSupport.OriginalCoordinateMappings[^1].NumericalCoordinate != DescriptiveExperimentSpecification.FittingObservationCount - 1
            || fittingSupport.OriginalCoordinateMappings[0].OriginalSessionDate != metadata.FittingStartSession
            || fittingSupport.OriginalCoordinateMappings[^1].OriginalSessionDate != scheduledOriginDate
            || !eligibleConfigurations.Any(configuration => configuration.RequiredWarmupObservationCount == metadata.RequestedWarmupObservationCount))
        {
            throw new ArgumentException("Retained fitting support does not match the candidate origin, cutoff, admission mode, fit coordinates or eligible configuration context.", nameof(fittingSupport));
        }
    }
}

public sealed record DescriptiveExperimentConfigurationEligibilityCount(string ExperimentIdentifier, int EligibleCount, int ExcludedCount);

public sealed class DescriptiveExperimentFittingSupport
{
    public DescriptiveExperimentFittingSupport(ObservationDomainSeries series, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (series.FittingValues.Length != DescriptiveExperimentSpecification.FittingObservationCount
            || series.FittingMappings.Length != DescriptiveExperimentSpecification.FittingObservationCount
            || series.ProspectiveTargets.Length != 5
            || series.Metadata.EffectiveFittingObservationCount != DescriptiveExperimentSpecification.FittingObservationCount)
        {
            throw new ArgumentException("Published fitting support must contain exactly 126 mapped observations and five prospective targets.", nameof(series));
        }

        for (int index = 0; index < series.FittingMappings.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (series.FittingMappings[index].NumericalCoordinate != index)
            {
                throw new ArgumentException("Fitting coordinates must be complete, ordered, and zero-based.", nameof(series));
            }
        }

        FittingSupportIdentity = DescriptiveExperimentSupportFingerprinter.CalculateFittingSupportIdentity(series, cancellationToken);
        DescriptiveExperimentSourceReference.RequireVersionedIdentity(
            FittingSupportIdentity,
            DescriptiveExperimentSupportFingerprinter.FittingSupportSchemaIdentifier,
            nameof(series));
        Metadata = series.Metadata;
        OriginalAdjustedCloseValues = series.FittingValues;
        OriginalCoordinateMappings = series.FittingMappings;
        ProspectiveTargets = series.ProspectiveTargets;
    }

    public string FittingSupportIdentity { get; }
    public ObservationDomainSeriesMetadata Metadata { get; }
    public ImmutableArray<decimal> OriginalAdjustedCloseValues { get; }
    public ImmutableArray<ObservationCoordinateMapping> OriginalCoordinateMappings { get; }
    public ImmutableArray<ObservationDomainTarget> ProspectiveTargets { get; }
}

public sealed class DescriptiveExperimentCohort
{
    public const int CurrentSchemaVersion = 1;

    public static DescriptiveExperimentCohort Create(
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentResourcePolicy effectiveResourcePolicy,
        IReadOnlyList<DateOnly> authoritativeScheduledCandidateDates,
        IEnumerable<DescriptiveExperimentCandidateOrigin> orderedCandidates,
        CancellationToken cancellationToken = default) =>
        new(specification, effectiveResourcePolicy, authoritativeScheduledCandidateDates, orderedCandidates, cancellationToken);

    private DescriptiveExperimentCohort(
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentResourcePolicy effectiveResourcePolicy,
        IReadOnlyList<DateOnly> authoritativeScheduledCandidateDates,
        IEnumerable<DescriptiveExperimentCandidateOrigin> orderedCandidates,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(effectiveResourcePolicy);
        ArgumentNullException.ThrowIfNull(authoritativeScheduledCandidateDates);
        ArgumentNullException.ThrowIfNull(orderedCandidates);
        if (!effectiveResourcePolicy.IsNoGreaterThan(specification.ResourcePolicy)
            || authoritativeScheduledCandidateDates.Count > effectiveResourcePolicy.MaximumCandidateOrigins
            || (long)authoritativeScheduledCandidateDates.Count * DescriptiveExperimentResourcePolicy.FixedConfigurationCount
                > effectiveResourcePolicy.MaximumConfigurationPreflightRecords)
        {
            throw new ArgumentException("Effective resource policy or authoritative schedule exceeds specification limits.", nameof(effectiveResourcePolicy));
        }

        ImmutableArray<DescriptiveExperimentCandidateOrigin>.Builder candidateBuilder = ImmutableArray.CreateBuilder<DescriptiveExperimentCandidateOrigin>();
        DateOnly? previousDate = null;
        int expectedOrdinal = 0;
        foreach (DescriptiveExperimentCandidateOrigin candidate in orderedCandidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (candidateBuilder.Count >= effectiveResourcePolicy.MaximumCandidateOrigins)
            {
                throw new ArgumentException("Candidate origins exceed the effective resource policy.", nameof(orderedCandidates));
            }

            ArgumentNullException.ThrowIfNull(candidate);
            if (candidate.CandidateOrdinal != expectedOrdinal
                || (previousDate.HasValue && candidate.ScheduledOriginDate <= previousDate.Value)
                || expectedOrdinal >= authoritativeScheduledCandidateDates.Count
                || candidate.ScheduledOriginDate != authoritativeScheduledCandidateDates[expectedOrdinal]
                || candidate.ScheduledOriginDate < specification.OriginSchedule.StartDateInclusive
                || candidate.ScheduledOriginDate > specification.OriginSchedule.EndDateInclusive)
            {
                throw new ArgumentException("Candidate records must exactly match the authoritative ordered schedule and declared range.", nameof(orderedCandidates));
            }

            ValidateCandidateAgainstSpecification(specification, candidate);
            candidateBuilder.Add(candidate);
            previousDate = candidate.ScheduledOriginDate;
            expectedOrdinal = checked(expectedOrdinal + 1);
        }

        if (candidateBuilder.Count != authoritativeScheduledCandidateDates.Count)
        {
            throw new ArgumentException("Every authoritative scheduled candidate must have exactly one preflight record.", nameof(orderedCandidates));
        }

        long configurationRecordCount = checked((long)candidateBuilder.Count * DescriptiveExperimentResourcePolicy.FixedConfigurationCount);
        if (configurationRecordCount > effectiveResourcePolicy.MaximumConfigurationPreflightRecords)
        {
            throw new ArgumentException("Configuration preflight records exceed the effective resource policy.", nameof(orderedCandidates));
        }

        Specification = specification;
        EffectiveResourcePolicy = effectiveResourcePolicy;
        CandidateOrigins = candidateBuilder.ToImmutable();
        EligibleOrigins = CandidateOrigins.Where(candidate => candidate.CommonCohortMember).ToImmutableArray();
        ExcludedOrigins = CandidateOrigins.Where(candidate => !candidate.CommonCohortMember).ToImmutableArray();
        ConfigurationEligibilityCounts = DescriptiveExperimentConfiguration.FixedMatrix
            .Select(configuration => new DescriptiveExperimentConfigurationEligibilityCount(
                configuration.ExperimentIdentifier,
                CandidateOrigins.Count(candidate => candidate.Configurations.Single(record => record.ExperimentIdentifier == configuration.ExperimentIdentifier).EligibilityStatus == DescriptiveExperimentEligibilityStatus.Eligible),
                CandidateOrigins.Count(candidate => candidate.Configurations.Single(record => record.ExperimentIdentifier == configuration.ExperimentIdentifier).EligibilityStatus == DescriptiveExperimentEligibilityStatus.Excluded)))
            .ToImmutableArray();
        CohortIdentity = CalculateIdentity(cancellationToken);
    }

    public int SchemaVersion => CurrentSchemaVersion;
    public DescriptiveExperimentSpecification Specification { get; }
    public string SpecificationIdentity => Specification.SpecificationIdentity;
    public DescriptiveExperimentResourcePolicy EffectiveResourcePolicy { get; }
    public ImmutableArray<DescriptiveExperimentCandidateOrigin> CandidateOrigins { get; }
    public ImmutableArray<DescriptiveExperimentCandidateOrigin> EligibleOrigins { get; }
    public ImmutableArray<DescriptiveExperimentCandidateOrigin> ExcludedOrigins { get; }
    public ImmutableArray<DescriptiveExperimentConfigurationEligibilityCount> ConfigurationEligibilityCounts { get; }
    public int CandidateCount => CandidateOrigins.Length;
    public int CommonCohortEligibleCount => EligibleOrigins.Length;
    public int CommonCohortExcludedCount => ExcludedOrigins.Length;
    public string CohortIdentity { get; }

    private string CalculateIdentity(CancellationToken cancellationToken)
    {
        StringBuilder builder = new();
        builder.Append("{\"canonicalization\":\"a2-json-v1\",\"schema\":\"aetherion.a2.descriptive-preflight-cohort.v1\",\"schemaVersion\":1,\"specificationIdentity\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, SpecificationIdentity);
        builder.Append(",\"effectiveResources\":{");
        AppendNumber(builder, "maximumCandidateOrigins", EffectiveResourcePolicy.MaximumCandidateOrigins, comma: false);
        AppendNumber(builder, "maximumConfigurationPreflightRecords", EffectiveResourcePolicy.MaximumConfigurationPreflightRecords);
        AppendNumber(builder, "maximumExceptionalClosureEntries", EffectiveResourcePolicy.MaximumExceptionalClosureEntries);
        AppendNumber(builder, "maximumScheduledSessions", EffectiveResourcePolicy.MaximumScheduledSessions);
        AppendNumber(builder, "maximumCalendarDateTraversal", EffectiveResourcePolicy.MaximumCalendarDateTraversal);
        AppendNumber(builder, "maximumPreparedObservations", EffectiveResourcePolicy.MaximumPreparedObservations);
        builder.Append("},\"candidates\":[");
        for (int index = 0; index < CandidateOrigins.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) builder.Append(',');
            DescriptiveExperimentCandidateOrigin candidate = CandidateOrigins[index];
            builder.Append('{');
            AppendNumber(builder, "ordinal", candidate.CandidateOrdinal, comma: false);
            AppendString(builder, "date", candidate.ScheduledOriginDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            AppendNullableString(builder, "cutoffUtc", candidate.InformationCutoffUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(candidate.InformationCutoffUtc.Value) : null);
            AppendBoolean(builder, "commonCohortMember", candidate.CommonCohortMember);
            AppendNullableString(builder, "fittingSupportIdentity", candidate.FittingSupportIdentity);
            builder.Append(",\"exclusionReasons\":[");
            AppendStringArray(builder, candidate.ExclusionReasonCodes);
            builder.Append("],\"configurations\":[");
            for (int configurationIndex = 0; configurationIndex < candidate.Configurations.Length; configurationIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (configurationIndex > 0) builder.Append(',');
                DescriptiveExperimentConfigurationPreflight configuration = candidate.Configurations[configurationIndex];
                builder.Append('{');
                AppendString(builder, "experimentIdentifier", configuration.ExperimentIdentifier, comma: false);
                AppendString(builder, "configurationIdentity", configuration.TransformationConfigurationIdentity);
                AppendString(builder, "eligibility", configuration.EligibilityStatus.ToString());
                AppendString(builder, "preparationStatus", configuration.PreparationStatusCode);
                AppendNullableString(builder, "exclusionReason", configuration.ExclusionReasonCode);
                AppendNumber(builder, "requiredFittingCount", configuration.RequiredFittingObservationCount);
                AppendNumber(builder, "requiredWarmupCount", configuration.RequiredWarmupObservationCount);
                AppendNullableString(builder, "fittingSupportIdentity", configuration.FittingSupportIdentity);
                AppendNullableString(builder, "warmupSupportIdentity", configuration.WarmupSupportIdentity);
                builder.Append(",\"diagnostics\":[");
                AppendStringArray(builder, configuration.DiagnosticCodes);
                builder.Append("],\"diagnosticsTruncated\":").Append(configuration.DiagnosticCodesTruncated ? "true" : "false").Append('}');
            }

            builder.Append("]}");
        cancellationToken.ThrowIfCancellationRequested();
        }

        builder.Append("]}");
        string digest = Convert.ToHexStringLower(SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(builder.ToString())));
        return "aetherion.a2.descriptive-preflight-cohort.v1:" + digest;
    }

    private static void ValidateCandidateAgainstSpecification(
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentCandidateOrigin candidate)
    {
        bool strictAdmission = specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime;
        bool missingStrictCutoffAllowed = strictAdmission
            && !candidate.InformationCutoffUtc.HasValue
            && candidate.Configurations.All(configuration => configuration.PreparationStatusCode == "OriginUnavailable");
        if (candidate.InformationCutoffUtc.HasValue != strictAdmission && !missingStrictCutoffAllowed)
        {
            throw new ArgumentException("Candidate cutoff presence contradicts the declared admission mode.", nameof(candidate));
        }

        DescriptiveExperimentFittingSupport? fittingSupport = candidate.FittingSupport;
        if (fittingSupport is null)
        {
            return;
        }

        ObservationDomainSeriesMetadata metadata = fittingSupport.Metadata;
        DescriptiveExperimentSourceReference source = specification.Source;
        Instrument expectedInstrument = source.Instrument;
        Instrument actualInstrument = metadata.Instrument;
        ObservationDomainAdmissionMode expectedAdmissionMode = specification.AdmissionMode == DescriptiveExperimentAdmissionMode.StrictPointInTime
            ? ObservationDomainAdmissionMode.StrictPointInTime
            : ObservationDomainAdmissionMode.Retrospective;
        if (metadata.HistoricalImportId != source.HistoricalImportId
            || metadata.HistoricalImportFingerprint != source.ContentFingerprint
            || metadata.SourceSha256 != source.SourceChecksumSha256
            || actualInstrument.InstrumentId != expectedInstrument.InstrumentId
            || actualInstrument.Symbol != expectedInstrument.Symbol
            || actualInstrument.Exchange != expectedInstrument.Exchange
            || actualInstrument.Currency != expectedInstrument.Currency
            || actualInstrument.AssetType != expectedInstrument.AssetType
            || metadata.Currency != expectedInstrument.Currency
            || metadata.SourceIdentifier != source.SourceIdentifier
            || metadata.DatasetIdentifier != source.DatasetIdentifier
            || metadata.ProviderRevisionIdentifier != source.SourceRevisionIdentifier
            || metadata.SourceRetrievedAtUtc != source.SourceRetrievedAtUtc
            || metadata.AvailabilityPolicyIdentifier != source.AvailabilityPolicyIdentifier
            || metadata.PriceBasis != source.PriceBasisIdentifier
            || metadata.PriceAdjustmentPolicy != source.PriceAdjustmentPolicy
            || metadata.ProviderAdjustmentMethodology != source.AdjustmentMethodology
            || metadata.HistoricalEvidenceIndependentlyVerified != source.HistoricalEvidenceIndependentlyVerified
            || metadata.AdmissionMode != expectedAdmissionMode
            || metadata.OriginSession != candidate.ScheduledOriginDate
            || metadata.InformationCutoffUtc != candidate.InformationCutoffUtc
            || metadata.CalendarIdentifier != specification.CalendarIdentifier
            || metadata.CalendarVersion != specification.CalendarVersion
            || !metadata.ExceptionalCalendarClosures.SequenceEqual(specification.ExceptionalCalendarClosures)
            || metadata.GapPolicy != specification.MissingSessionPolicy)
        {
            throw new ArgumentException("Retained fitting-support metadata does not match the experiment specification and candidate.", nameof(candidate));
        }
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

    private static void AppendNumber(StringBuilder builder, string name, int value, bool comma = true)
    {
        if (comma) builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void AppendStringArray(StringBuilder builder, ImmutableArray<string> values)
    {
        for (int index = 0; index < values.Length; index++)
        {
            if (index > 0) builder.Append(',');
            CanonicalJsonEncoding.AppendStringLiteral(builder, values[index]);
        }
    }
}