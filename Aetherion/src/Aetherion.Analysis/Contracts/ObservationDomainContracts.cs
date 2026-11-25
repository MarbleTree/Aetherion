using System.Collections.Immutable;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;

namespace Aetherion.Analysis.Contracts;

public enum ObservationDomainAdmissionMode
{
    StrictPointInTime = 0,
    Retrospective = 1,
}

public enum ObservationWindowPolicy
{
    ExpandingHistory = 0,
    RollingObservationCount = 1,
}

public enum ObservationGapPolicy
{
    Reject = 0,
    CompressEligibleObservations = 1,
}

public enum ObservationAvailabilityEvidence
{
    AvailableByCutoff = 0,
    RetrospectiveAvailabilityKnown = 1,
    RetrospectiveAvailabilityUnknown = 2,
}

public enum ObservationDomainDiagnosticSeverity
{
    Information = 0,
    Warning = 1,
    Error = 2,
}

public static class ObservationDomainResourcePolicy
{
    public const int MaximumPreparedObservationCount = 100_000;
}

internal static class ObservationDomainContractMaterializer
{
    public static ImmutableArray<T> Materialize<T>(IEnumerable<T> values, int maximumCount, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(values, parameterName);
        ImmutableArray<T>.Builder result = ImmutableArray.CreateBuilder<T>(Math.Min(maximumCount, 256));
        foreach (T value in values)
        {
            if (result.Count == maximumCount)
            {
                throw new ArgumentException($"Collection exceeds the maximum supported count of {maximumCount}.", parameterName);
            }

            if (value is null)
            {
                throw new ArgumentException("Collection must not contain null entries.", parameterName);
            }

            result.Add(value);
        }

        return result.ToImmutable();
    }
}

public sealed record ObservationCoordinateMapping
{
    public ObservationCoordinateMapping(
        int numericalCoordinate,
        int sourceRowNumber,
        DateOnly originalSessionDate,
        DateTimeOffset? dataAvailableAtUtc,
        string? providerRevisionIdentifier,
        ObservationAvailabilityEvidence availabilityEvidence)
    {
        if (sourceRowNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceRowNumber));
        }

        if (originalSessionDate == default)
        {
            throw new ArgumentOutOfRangeException(nameof(originalSessionDate));
        }

        if (dataAvailableAtUtc.HasValue
            && (dataAvailableAtUtc.Value == default || dataAvailableAtUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Availability timestamps must be non-default UTC values.", nameof(dataAvailableAtUtc));
        }

        if (!Enum.IsDefined(availabilityEvidence))
        {
            throw new ArgumentOutOfRangeException(nameof(availabilityEvidence));
        }

        bool availabilityTimestampRequired = availabilityEvidence is ObservationAvailabilityEvidence.AvailableByCutoff
            or ObservationAvailabilityEvidence.RetrospectiveAvailabilityKnown;
        if (availabilityTimestampRequired != dataAvailableAtUtc.HasValue)
        {
            throw new ArgumentException(
                "Availability evidence must agree with whether an availability timestamp is present.",
                nameof(dataAvailableAtUtc));
        }

        NumericalCoordinate = numericalCoordinate;
        SourceRowNumber = sourceRowNumber;
        OriginalSessionDate = originalSessionDate;
        DataAvailableAtUtc = dataAvailableAtUtc;
        ProviderRevisionIdentifier = NormalizeOptional(providerRevisionIdentifier, nameof(providerRevisionIdentifier));
        AvailabilityEvidence = availabilityEvidence;
    }

    public int NumericalCoordinate { get; }

    public int SourceRowNumber { get; }

    public DateOnly OriginalSessionDate { get; }

    public DateTimeOffset? DataAvailableAtUtc { get; }

    public string? ProviderRevisionIdentifier { get; }

    public ObservationAvailabilityEvidence AvailabilityEvidence { get; }

    private static string? NormalizeOptional(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        string normalized = value.Trim();
        if (normalized.Length == 0 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must be nonempty and contain no control characters.", parameterName);
        }

        return normalized;
    }
}

public sealed record ObservationDomainDiagnostic
{
    public const int MaximumMessageLength = 512;

    public ObservationDomainDiagnostic(
        string code,
        string message,
        ObservationDomainDiagnosticSeverity severity,
        DateOnly? sessionDate = null,
        int? sourceRowNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity));
        }

        if (sessionDate.HasValue && sessionDate.Value == default)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionDate));
        }

        if (sourceRowNumber is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceRowNumber));
        }

        Code = code.Trim();
        Message = SanitizeMessage(message);
        Severity = severity;
        SessionDate = sessionDate;
        SourceRowNumber = sourceRowNumber;
    }

    public string Code { get; }

    public string Message { get; }

    public ObservationDomainDiagnosticSeverity Severity { get; }

    public DateOnly? SessionDate { get; }

    public int? SourceRowNumber { get; }

    private static string SanitizeMessage(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        StringBuilder sanitized = new(Math.Min(message.Length, MaximumMessageLength));
        foreach (char character in message)
        {
            sanitized.Append(char.IsControl(character) ? ' ' : character);
            if (sanitized.Length == MaximumMessageLength)
            {
                break;
            }
        }

        string value = sanitized.ToString().Trim();
        if (value.Length > MaximumMessageLength - 3)
        {
            int length = MaximumMessageLength - 3;
            if (char.IsHighSurrogate(value[length - 1]))
            {
                length--;
            }

            value = string.Concat(value.AsSpan(0, length), "...");
        }

        return value.Length == 0 ? "Diagnostic details contained no printable text." : value;
    }
}

public sealed record ObservationDomainSeriesMetadata
{
    public ObservationDomainSeriesMetadata(
        Instrument instrument,
        string historicalImportId,
        string historicalImportFingerprint,
        string sourceSha256,
        string sourceIdentifier,
        string? datasetIdentifier,
        string? providerRevisionIdentifier,
        DateTimeOffset? sourceRetrievedAtUtc,
        string? declaredMarket,
        string? declaredTimeZoneId,
        string availabilityPolicyIdentifier,
        string calendarIdentifier,
        string calendarVersion,
        IEnumerable<DateOnly> exceptionalCalendarClosures,
        PriceAdjustmentPolicy priceAdjustmentPolicy,
        string? providerAdjustmentMethodology,
        bool historicalEvidenceIndependentlyVerified,
        ObservationDomainAdmissionMode admissionMode,
        DateOnly originSession,
        DateTimeOffset? informationCutoffUtc,
        ObservationWindowPolicy windowPolicy,
        int? requestedFittingObservationCount,
        int effectiveFittingObservationCount,
        DateOnly fittingStartSession,
        int requestedWarmupObservationCount,
        DateOnly? warmupStartSession,
        DateOnly? warmupEndSession,
        ObservationGapPolicy gapPolicy)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(exceptionalCalendarClosures);
        Instrument = instrument;
        HistoricalImportId = NormalizeRequired(historicalImportId, nameof(historicalImportId));
        HistoricalImportFingerprint = ValidateImportFingerprint(historicalImportFingerprint);
        SourceSha256 = ValidateSha256(sourceSha256, nameof(sourceSha256));
        SourceIdentifier = NormalizeRequired(sourceIdentifier, nameof(sourceIdentifier));
        DatasetIdentifier = NormalizeOptional(datasetIdentifier, nameof(datasetIdentifier));
        ProviderRevisionIdentifier = NormalizeOptional(providerRevisionIdentifier, nameof(providerRevisionIdentifier));
        if (sourceRetrievedAtUtc.HasValue
            && (sourceRetrievedAtUtc.Value == default || sourceRetrievedAtUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Source retrieval time must be a non-default UTC value.", nameof(sourceRetrievedAtUtc));
        }

        SourceRetrievedAtUtc = sourceRetrievedAtUtc;
        DeclaredMarket = NormalizeOptional(declaredMarket, nameof(declaredMarket));
        DeclaredTimeZoneId = NormalizeOptional(declaredTimeZoneId, nameof(declaredTimeZoneId));
        AvailabilityPolicyIdentifier = NormalizeRequired(availabilityPolicyIdentifier, nameof(availabilityPolicyIdentifier));
        CalendarIdentifier = NormalizeRequired(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = NormalizeRequired(calendarVersion, nameof(calendarVersion));
        ExceptionalCalendarClosures = ObservationDomainContractMaterializer
            .Materialize(exceptionalCalendarClosures, ObservationDomainResourcePolicy.MaximumPreparedObservationCount, nameof(exceptionalCalendarClosures))
            .Order()
            .ToImmutableArray();
        if (ExceptionalCalendarClosures.Any(date => date == default)
            || ExceptionalCalendarClosures.Distinct().Count() != ExceptionalCalendarClosures.Length)
        {
            throw new ArgumentException("Exceptional calendar closures must be valid and unique.", nameof(exceptionalCalendarClosures));
        }

        if (!Enum.IsDefined(priceAdjustmentPolicy) || priceAdjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(priceAdjustmentPolicy));
        }

        PriceAdjustmentPolicy = priceAdjustmentPolicy;
        ProviderAdjustmentMethodology = NormalizeOptional(providerAdjustmentMethodology, nameof(providerAdjustmentMethodology));
        if (!Enum.IsDefined(admissionMode))
        {
            throw new ArgumentOutOfRangeException(nameof(admissionMode));
        }

        if (originSession == default || fittingStartSession == default || fittingStartSession > originSession)
        {
            throw new ArgumentException("Fitting boundaries and origin must form a valid ordered range.");
        }

        if (admissionMode == ObservationDomainAdmissionMode.StrictPointInTime
            ? !informationCutoffUtc.HasValue
                || informationCutoffUtc.Value == default
                || informationCutoffUtc.Value.Offset != TimeSpan.Zero
            : informationCutoffUtc.HasValue)
        {
            throw new ArgumentException("Strict mode requires a UTC information cutoff; retrospective mode must not supply one.", nameof(informationCutoffUtc));
        }

        if (!Enum.IsDefined(windowPolicy) || !Enum.IsDefined(gapPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(windowPolicy));
        }

        if (windowPolicy == ObservationWindowPolicy.ExpandingHistory
            ? requestedFittingObservationCount.HasValue
            : !requestedFittingObservationCount.HasValue || requestedFittingObservationCount.Value <= 0)
        {
            throw new ArgumentException("Expanding history has no requested count; rolling windows require a positive observation count.", nameof(requestedFittingObservationCount));
        }

        if (effectiveFittingObservationCount <= 0
            || (requestedFittingObservationCount.HasValue && effectiveFittingObservationCount != requestedFittingObservationCount.Value)
            || requestedWarmupObservationCount < 0
            || (long)effectiveFittingObservationCount + requestedWarmupObservationCount > ObservationDomainResourcePolicy.MaximumPreparedObservationCount)
        {
            throw new ArgumentOutOfRangeException(nameof(effectiveFittingObservationCount));
        }

        if (requestedWarmupObservationCount == 0
            ? warmupStartSession.HasValue || warmupEndSession.HasValue
            : !warmupStartSession.HasValue
                || !warmupEndSession.HasValue
                || warmupStartSession.Value == default
                || warmupEndSession.Value == default
                || warmupStartSession.Value > warmupEndSession.Value
                || warmupEndSession.Value >= fittingStartSession)
        {
            throw new ArgumentException("Warm-up date boundaries must be both absent or form a valid range before fitting.", nameof(warmupStartSession));
        }

        HistoricalEvidenceIndependentlyVerified = historicalEvidenceIndependentlyVerified;
        AdmissionMode = admissionMode;
        OriginSession = originSession;
        InformationCutoffUtc = informationCutoffUtc;
        WindowPolicy = windowPolicy;
        RequestedFittingObservationCount = requestedFittingObservationCount;
        EffectiveFittingObservationCount = effectiveFittingObservationCount;
        FittingStartSession = fittingStartSession;
        RequestedWarmupObservationCount = requestedWarmupObservationCount;
        WarmupStartSession = warmupStartSession;
        WarmupEndSession = warmupEndSession;
        GapPolicy = gapPolicy;
    }

    public const string SignalDomainIdentifier = "aetherion.market.normalized-adjusted-close.v1";

    public const string PriceBasisIdentifier = "NormalizedAdjustedClose";

    public Instrument Instrument { get; }

    public string Currency => Instrument.Currency;

    public string NumericalUnit => $"{Currency}/normalized-adjusted-close";

    public string HistoricalImportId { get; }

    public string SignalDomain => SignalDomainIdentifier;

    public string PriceBasis => PriceBasisIdentifier;

    public string HistoricalImportFingerprint { get; }

    public string SourceSha256 { get; }

    public string SourceIdentifier { get; }

    public string? DatasetIdentifier { get; }

    public string? ProviderRevisionIdentifier { get; }

    public DateTimeOffset? SourceRetrievedAtUtc { get; }

    public string? DeclaredMarket { get; }

    public string? DeclaredTimeZoneId { get; }

    public string AvailabilityPolicyIdentifier { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public ImmutableArray<DateOnly> ExceptionalCalendarClosures { get; }

    public PriceAdjustmentPolicy PriceAdjustmentPolicy { get; }

    public string? ProviderAdjustmentMethodology { get; }

    public bool HistoricalEvidenceIndependentlyVerified { get; }

    public ObservationDomainAdmissionMode AdmissionMode { get; }

    public DateOnly OriginSession { get; }

    public DateTimeOffset? InformationCutoffUtc { get; }

    public ObservationWindowPolicy WindowPolicy { get; }

    public int? RequestedFittingObservationCount { get; }

    public int EffectiveFittingObservationCount { get; }

    public DateOnly FittingStartSession { get; }

    public DateOnly FittingEndSession => OriginSession;

    public int RequestedWarmupObservationCount { get; }

    public DateOnly? WarmupStartSession { get; }

    public DateOnly? WarmupEndSession { get; }

    public ObservationGapPolicy GapPolicy { get; }

    private static string ValidateSha256(string value, string parameterName)
    {
        string normalized = NormalizeRequired(value, parameterName);
        if (normalized.Length != 64 || normalized.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException("Value must be a lowercase SHA-256 digest.", parameterName);
        }

        return normalized;
    }

    private static string ValidateImportFingerprint(string value)
    {
        const string prefix = "aetherion.a1.historical-import.v1:";
        string normalized = NormalizeRequired(value, nameof(HistoricalImportFingerprint));
        if (!normalized.StartsWith(prefix, StringComparison.Ordinal)
            || normalized.Length != prefix.Length + 64
            || normalized[prefix.Length..].Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("Historical-import fingerprint must use the existing A1 schema-v1 SHA-256 identity.", nameof(value));
        }

        return normalized;
    }

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';

    private static string NormalizeRequired(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return NormalizeOptional(value, parameterName)!;
    }

    private static string? NormalizeOptional(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        string normalized = value.Trim();
        if (normalized.Length == 0 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Value must be nonempty and contain no control characters.", parameterName);
        }

        return normalized;
    }
}

public sealed record ObservationDomainTarget
{
    public const string CoordinateStepPolicyIdentifier = "scheduled-session-as-prospective-observation-step-v1";

    public ObservationDomainTarget(int horizon, int numericalCoordinate, DateOnly targetSession)
    {
        if (horizon is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(horizon));
        }

        if (numericalCoordinate < 0 || targetSession == default)
        {
            throw new ArgumentOutOfRangeException(nameof(numericalCoordinate));
        }

        Horizon = horizon;
        NumericalCoordinate = numericalCoordinate;
        TargetSession = targetSession;
    }

    public int Horizon { get; }

    public int NumericalCoordinate { get; }

    public DateOnly TargetSession { get; }
}

public sealed class ObservationDomainSeries
{
    public const string CurrentCoordinatePolicyIdentifier = "observation-domain-v1";
    public const int CurrentCoordinatePolicyVersion = 1;

    public ObservationDomainSeries(
        IEnumerable<decimal> fittingValues,
        IEnumerable<ObservationCoordinateMapping> fittingMappings,
        IEnumerable<decimal> warmupValues,
        IEnumerable<ObservationCoordinateMapping> warmupMappings,
        IEnumerable<ObservationDomainTarget> prospectiveTargets,
        IEnumerable<DateOnly> missingExpectedSessions,
        IEnumerable<ObservationDomainDiagnostic> diagnostics,
        ObservationDomainSeriesMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(fittingValues);
        ArgumentNullException.ThrowIfNull(fittingMappings);
        ArgumentNullException.ThrowIfNull(warmupValues);
        ArgumentNullException.ThrowIfNull(warmupMappings);
        ArgumentNullException.ThrowIfNull(prospectiveTargets);
        ArgumentNullException.ThrowIfNull(missingExpectedSessions);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(metadata);

        int maximumPreparedCount = ObservationDomainResourcePolicy.MaximumPreparedObservationCount;
        FittingValues = ObservationDomainContractMaterializer.Materialize(fittingValues, maximumPreparedCount, nameof(fittingValues));
        if (FittingValues.Length >= maximumPreparedCount)
        {
            WarmupValues = ObservationDomainContractMaterializer.Materialize(warmupValues, 0, nameof(warmupValues));
        }
        else
        {
            WarmupValues = ObservationDomainContractMaterializer.Materialize(
                warmupValues,
                maximumPreparedCount - FittingValues.Length,
                nameof(warmupValues));
        }

        int combinedCount = FittingValues.Length + WarmupValues.Length;
        FittingMappings = ObservationDomainContractMaterializer.Materialize(fittingMappings, FittingValues.Length, nameof(fittingMappings));
        WarmupMappings = ObservationDomainContractMaterializer.Materialize(warmupMappings, WarmupValues.Length, nameof(warmupMappings));
        ProspectiveTargets = ObservationDomainContractMaterializer.Materialize(prospectiveTargets, 5, nameof(prospectiveTargets));
        ImmutableArray<DateOnly> missingSessions = ObservationDomainContractMaterializer.Materialize(
            missingExpectedSessions,
            maximumPreparedCount,
            nameof(missingExpectedSessions));
        if (missingSessions.Distinct().Count() != missingSessions.Length)
        {
            throw new ArgumentException("Missing expected-session dates must be unique; duplicate entries are rejected.", nameof(missingExpectedSessions));
        }

        MissingExpectedSessions = missingSessions.Order().ToImmutableArray();
        Diagnostics = ObservationDomainContractMaterializer.Materialize(diagnostics, maximumPreparedCount, nameof(diagnostics))
            .OrderBy(item => item.SessionDate ?? DateOnly.MinValue)
            .ThenBy(item => item.SourceRowNumber ?? 0)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToImmutableArray();
        Metadata = metadata;

        if (FittingValues.Length != FittingMappings.Length
            || WarmupValues.Length != WarmupMappings.Length
            || combinedCount > maximumPreparedCount)
        {
            throw new ArgumentException("Each observation value must have exactly one original-observation mapping.");
        }

        ValidateMappings(FittingValues, FittingMappings, firstCoordinate: 0, metadata.AdmissionMode, metadata.InformationCutoffUtc);
        ValidateMappings(WarmupValues, WarmupMappings, -WarmupValues.Length, metadata.AdmissionMode, metadata.InformationCutoffUtc);
        if (FittingValues.IsEmpty
            || FittingValues.Length != FittingMappings.Length
            || WarmupValues.Length != WarmupMappings.Length
            || FittingValues.Length != metadata.EffectiveFittingObservationCount
            || WarmupValues.Length != metadata.RequestedWarmupObservationCount
            || FittingMappings[^1].OriginalSessionDate != metadata.OriginSession
            || FittingMappings[0].OriginalSessionDate != metadata.FittingStartSession
            || ProspectiveTargets.Length != 5
            || (metadata.GapPolicy == ObservationGapPolicy.Reject && !MissingExpectedSessions.IsEmpty))
        {
            throw new ArgumentException("Observation values, mappings, windows, diagnostics, and targets are inconsistent.");
        }

        HashSet<DateOnly> preparedDates = FittingMappings.Concat(WarmupMappings)
            .Select(mapping => mapping.OriginalSessionDate)
            .ToHashSet();
        HashSet<DateOnly> exceptionalClosures = metadata.ExceptionalCalendarClosures.ToHashSet();
        DateOnly contextStart = metadata.WarmupStartSession ?? metadata.FittingStartSession;
        foreach (DateOnly missingSession in MissingExpectedSessions)
        {
            if (missingSession == default
                || missingSession < contextStart
                || missingSession > metadata.OriginSession
                || preparedDates.Contains(missingSession)
                || exceptionalClosures.Contains(missingSession))
            {
                throw new ArgumentException(
                    "Missing expected-session dates must be valid, within the prepared context, absent from observations, and not declared closures.",
                    nameof(missingExpectedSessions));
            }
        }

        if ((!WarmupMappings.IsEmpty
                && WarmupMappings[^1].OriginalSessionDate >= FittingMappings[0].OriginalSessionDate)
            || (WarmupMappings.IsEmpty
                ? metadata.WarmupStartSession.HasValue || metadata.WarmupEndSession.HasValue
                : metadata.WarmupStartSession != WarmupMappings[0].OriginalSessionDate
                    || metadata.WarmupEndSession != WarmupMappings[^1].OriginalSessionDate)
            || WarmupMappings.Select(item => item.SourceRowNumber).Intersect(FittingMappings.Select(item => item.SourceRowNumber)).Any())
        {
            throw new ArgumentException("Warm-up observations must be distinct from and precede the fitting window.");
        }

        if (metadata.AdmissionMode == ObservationDomainAdmissionMode.StrictPointInTime
            && FittingMappings[^1].DataAvailableAtUtc != metadata.InformationCutoffUtc)
        {
            throw new ArgumentException("The strict information cutoff must equal the origin observation's availability timestamp.");
        }

        int originCoordinate = FittingValues.Length - 1;
        for (int index = 0; index < ProspectiveTargets.Length; index++)
        {
            ObservationDomainTarget target = ProspectiveTargets[index];
            if (target.Horizon != index + 1
                || target.NumericalCoordinate != originCoordinate + target.Horizon
                || target.TargetSession <= metadata.OriginSession
                || (index > 0 && target.TargetSession <= ProspectiveTargets[index - 1].TargetSession))
            {
                throw new ArgumentException("Prospective targets must map horizons one through five to increasing scheduled sessions and observation coordinates.", nameof(prospectiveTargets));
            }
        }

        ImmutableArray<int>.Builder coordinates = ImmutableArray.CreateBuilder<int>(FittingValues.Length);
        for (int index = 0; index < FittingValues.Length; index++)
        {
            coordinates.Add(index);
        }

        FittingCoordinates = coordinates.ToImmutable();
    }

    public ImmutableArray<decimal> FittingValues { get; }

    public ImmutableArray<int> FittingCoordinates { get; }

    public ImmutableArray<ObservationCoordinateMapping> FittingMappings { get; }

    public ImmutableArray<decimal> WarmupValues { get; }

    public ImmutableArray<ObservationCoordinateMapping> WarmupMappings { get; }

    public ImmutableArray<ObservationDomainTarget> ProspectiveTargets { get; }

    public ImmutableArray<DateOnly> MissingExpectedSessions { get; }

    public ImmutableArray<ObservationDomainDiagnostic> Diagnostics { get; }

    public ObservationDomainSeriesMetadata Metadata { get; }

    public string CoordinatePolicyIdentifier => CurrentCoordinatePolicyIdentifier;

    public int CoordinatePolicyVersion => CurrentCoordinatePolicyVersion;

    public int ObservationCount => FittingValues.Length;

    private static void ValidateMappings(
        ImmutableArray<decimal> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        int firstCoordinate,
        ObservationDomainAdmissionMode admissionMode,
        DateTimeOffset? informationCutoffUtc)
    {
        HashSet<int> sourceRows = [];
        DateOnly? previousDate = null;
        for (int index = 0; index < values.Length; index++)
        {
            ObservationCoordinateMapping mapping = mappings[index];
            if (values[index] <= 0
                || mapping.NumericalCoordinate != firstCoordinate + index
                || !sourceRows.Add(mapping.SourceRowNumber)
                || (previousDate.HasValue && mapping.OriginalSessionDate <= previousDate.Value))
            {
                throw new ArgumentException("Observation values and mappings must be positive, unique, ordered, and continuously indexed.");
            }

            if (admissionMode == ObservationDomainAdmissionMode.StrictPointInTime
                && (mapping.AvailabilityEvidence != ObservationAvailabilityEvidence.AvailableByCutoff
                    || !mapping.DataAvailableAtUtc.HasValue
                    || mapping.DataAvailableAtUtc.Value > informationCutoffUtc!.Value))
            {
                throw new ArgumentException("Strict point-in-time samples must be explicitly available by the information cutoff.");
            }

            if (admissionMode == ObservationDomainAdmissionMode.Retrospective
                && mapping.AvailabilityEvidence == ObservationAvailabilityEvidence.AvailableByCutoff)
            {
                throw new ArgumentException("Retrospective samples must not be represented as strict cutoff-verified evidence.");
            }

            previousDate = mapping.OriginalSessionDate;
        }
    }
}