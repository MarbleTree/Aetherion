using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.MarketData.Validation;

namespace Aetherion.Application.Research.Historical;

public sealed record ObservationDomainPreparationRequest(
    string HistoricalDataStoreDirectory,
    string HistoricalImportId,
    string ExpectedInstrumentId,
    string CalendarIdentifier,
    string CalendarVersion,
    HistoricalResearchMode ResearchMode,
    DateOnly OriginSession,
    DateTimeOffset? InformationCutoffUtc,
    ObservationWindowPolicy WindowPolicy,
    int? RollingObservationCount,
    int WarmupObservationCount,
    ObservationGapPolicy GapPolicy,
    bool AcceptQualityWarnings);

public enum ObservationDomainPreparationStatus
{
    Ready = 0,
    InvalidConfiguration = 1,
    ImportUnavailable = 2,
    ImportRejected = 3,
    UnsupportedCalendar = 4,
    OriginInvalid = 5,
    OriginUnavailable = 6,
    InsufficientHistory = 7,
    InsufficientWarmup = 8,
    MissingSessionsRejected = 9,
    ResourceLimit = 10,
    InvalidSource = 11,
}

public sealed class ObservationDomainPreparationResult
{
    private ObservationDomainPreparationResult(
        ObservationDomainPreparationStatus status,
        ObservationDomainSeries? series,
        IEnumerable<ObservationDomainDiagnostic> diagnostics,
        IEnumerable<MarketDataDiagnostic> sourceQualityDiagnostics,
        int? eligibleObservationCount)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(sourceQualityDiagnostics);
        if ((status == ObservationDomainPreparationStatus.Ready) != (series is not null))
        {
            throw new ArgumentException("Only a ready result may contain a complete observation-domain series.", nameof(series));
        }
        if (eligibleObservationCount is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eligibleObservationCount));
        }

        Status = status;
        Series = series;
        EligibleObservationCount = eligibleObservationCount;
        Diagnostics = diagnostics
            .OrderBy(item => item.SessionDate ?? DateOnly.MinValue)
            .ThenBy(item => item.SourceRowNumber ?? 0)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToImmutableArray();
        SourceQualityDiagnostics = sourceQualityDiagnostics.ToImmutableArray();
    }

    public ObservationDomainPreparationStatus Status { get; }

    public bool Succeeded => Status == ObservationDomainPreparationStatus.Ready;

    public ObservationDomainSeries? Series { get; }

    public int? EligibleObservationCount { get; }

    public ImmutableArray<ObservationDomainDiagnostic> Diagnostics { get; }

    public ImmutableArray<MarketDataDiagnostic> SourceQualityDiagnostics { get; }

    internal static ObservationDomainPreparationResult Ready(
        ObservationDomainSeries series,
        IEnumerable<MarketDataDiagnostic> sourceQualityDiagnostics,
        int eligibleObservationCount) =>
        new(ObservationDomainPreparationStatus.Ready, series, series.Diagnostics, sourceQualityDiagnostics, eligibleObservationCount);

    internal static ObservationDomainPreparationResult Failure(
        ObservationDomainPreparationStatus status,
        ObservationDomainDiagnostic diagnostic,
        IEnumerable<MarketDataDiagnostic>? sourceQualityDiagnostics = null,
        int? eligibleObservationCount = null) =>
        Failure(status, [diagnostic], sourceQualityDiagnostics, eligibleObservationCount);

    internal static ObservationDomainPreparationResult Failure(
        ObservationDomainPreparationStatus status,
        IEnumerable<ObservationDomainDiagnostic> diagnostics,
        IEnumerable<MarketDataDiagnostic>? sourceQualityDiagnostics = null,
        int? eligibleObservationCount = null) =>
        new(status, null, diagnostics, sourceQualityDiagnostics ?? [], eligibleObservationCount);
}