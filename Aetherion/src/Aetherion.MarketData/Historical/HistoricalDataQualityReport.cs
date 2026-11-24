using System.Collections.Immutable;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Historical;

public sealed class HistoricalDataQualityReport
{
    public HistoricalDataQualityReport(
        int totalInputRows,
        int acceptedRows,
        int rejectedRows,
        int duplicateSessionRows,
        int missingTradingSessions,
        int nonTradingDates,
        int invalidPrices,
        int invalidOhlcRelationships,
        int invalidVolumes,
        int missingAdjustedCloseValues,
        int unknownAvailabilityRows,
        int providerRevisionRows,
        DateOnly? earliestSession,
        DateOnly? latestSession,
        IEnumerable<MarketDataDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (totalInputRows < 0 || acceptedRows < 0 || rejectedRows < 0
            || duplicateSessionRows < 0 || missingTradingSessions < 0 || nonTradingDates < 0
            || invalidPrices < 0 || invalidOhlcRelationships < 0 || invalidVolumes < 0
            || missingAdjustedCloseValues < 0 || unknownAvailabilityRows < 0 || providerRevisionRows < 0
            || acceptedRows + rejectedRows > totalInputRows)
        {
            throw new ArgumentOutOfRangeException(nameof(totalInputRows), "Quality counts must be nonnegative and accepted/rejected rows cannot exceed total input rows.");
        }

        if (earliestSession.HasValue != latestSession.HasValue
            || earliestSession.HasValue && earliestSession.Value > latestSession!.Value)
        {
            throw new ArgumentException("Earliest/latest session bounds must both be absent or form an ordered range.");
        }

        TotalInputRows = totalInputRows;
        AcceptedRows = acceptedRows;
        RejectedRows = rejectedRows;
        DuplicateSessionRows = duplicateSessionRows;
        MissingTradingSessions = missingTradingSessions;
        NonTradingDates = nonTradingDates;
        InvalidPrices = invalidPrices;
        InvalidOhlcRelationships = invalidOhlcRelationships;
        InvalidVolumes = invalidVolumes;
        MissingAdjustedCloseValues = missingAdjustedCloseValues;
        UnknownAvailabilityRows = unknownAvailabilityRows;
        ProviderRevisionRows = providerRevisionRows;
        EarliestSession = earliestSession;
        LatestSession = latestSession;
        Diagnostics = diagnostics
            .OrderBy(item => item.SessionDate ?? DateOnly.MinValue)
            .ThenBy(item => item.RowNumber ?? 0)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public int TotalInputRows { get; }

    public int AcceptedRows { get; }

    public int RejectedRows { get; }

    public int DuplicateSessionRows { get; }

    public int MissingTradingSessions { get; }

    public int NonTradingDates { get; }

    public int InvalidPrices { get; }

    public int InvalidOhlcRelationships { get; }

    public int InvalidVolumes { get; }

    public int MissingAdjustedCloseValues { get; }

    public int UnknownAvailabilityRows { get; }

    public int ProviderRevisionRows { get; }

    public DateOnly? EarliestSession { get; }

    public DateOnly? LatestSession { get; }

    public ImmutableArray<MarketDataDiagnostic> Diagnostics { get; }

    public int WarningCount => Diagnostics.Count(item => item.Severity == MarketDataDiagnosticSeverity.Warning);

    public int ErrorCount => Diagnostics.Count(item => item.Severity == MarketDataDiagnosticSeverity.Error);
}
