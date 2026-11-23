using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;

namespace Aetherion.MarketData.Validation;

public sealed class MarketDataValidator
{
    public MarketDataValidationResult Validate(
        Instrument expectedInstrument,
        IEnumerable<MarketBar?> candidateBars,
        MarketDataProvenance snapshotProvenance,
        ITradingCalendar calendar,
        MarketDataValidationOptions? options = null,
        IReadOnlyList<int>? sourceRowNumbers = null)
    {
        ArgumentNullException.ThrowIfNull(expectedInstrument);
        ArgumentNullException.ThrowIfNull(candidateBars);
        ArgumentNullException.ThrowIfNull(snapshotProvenance);
        ArgumentNullException.ThrowIfNull(calendar);
        options ??= new MarketDataValidationOptions();
        options.Validate();

        List<MarketDataDiagnostic> diagnostics = [];
        if (snapshotProvenance.DatasetId is null)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.dataset_identity_missing",
                MarketDataDiagnosticSeverity.Error,
                "Snapshot provenance must identify a dataset."));
        }

        List<(MarketBar Bar, int RowNumber)> bars = [];
        int rowNumber = 0;
        foreach (MarketBar? bar in candidateBars)
        {
            rowNumber++;
            if (sourceRowNumbers is not null && rowNumber > sourceRowNumbers.Count)
            {
                throw new ArgumentException("Source row number count must match the candidate bar count.", nameof(sourceRowNumbers));
            }

            int sourceRowNumber = sourceRowNumbers is null ? rowNumber : sourceRowNumbers[rowNumber - 1];
            if (sourceRowNumber <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sourceRowNumbers), "Source row numbers must be positive.");
            }
            if (bar is null)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.null_bar",
                    MarketDataDiagnosticSeverity.Error,
                    "Candidate bar is null.",
                    rowNumber: sourceRowNumber));
                continue;
            }

            bars.Add((bar, sourceRowNumber));
            ValidateBar(bar, expectedInstrument, snapshotProvenance, calendar, options, diagnostics, sourceRowNumber);
        }

        if (sourceRowNumbers is not null && sourceRowNumbers.Count != rowNumber)
        {
            throw new ArgumentException("Source row number count must match the candidate bar count.", nameof(sourceRowNumbers));
        }

        ValidateSequence(bars, calendar, options, diagnostics);
        return new MarketDataValidationResult(diagnostics);
    }

    private static void ValidateBar(
        MarketBar bar,
        Instrument expectedInstrument,
        MarketDataProvenance snapshotProvenance,
        ITradingCalendar calendar,
        MarketDataValidationOptions options,
        List<MarketDataDiagnostic> diagnostics,
        int rowNumber)
    {
        DateOnly sessionDate = bar.SessionDate;
        if (!expectedInstrument.Equals(bar.Instrument))
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.instrument_mismatch",
                MarketDataDiagnosticSeverity.Error,
                "Bar instrument does not match the requested instrument.",
                sessionDate,
                rowNumber));
        }

        bool isTradingSession;
        try
        {
            isTradingSession = calendar.IsTradingSession(sessionDate);
        }
        catch (NotSupportedException)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "calendar.unsupported_date",
                MarketDataDiagnosticSeverity.Error,
                "Session date is outside the selected calendar's supported range.",
                sessionDate,
                rowNumber));
            isTradingSession = true;
        }

        if (!isTradingSession)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "calendar.non_trading_session",
                MarketDataDiagnosticSeverity.Error,
                "Bar date is not a trading session for the selected calendar.",
                sessionDate,
                rowNumber));
        }

        if (!bar.AdjustedClose.HasValue)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.adjusted_close_missing",
                options.RequireAdjustedClose ? MarketDataDiagnosticSeverity.Error : MarketDataDiagnosticSeverity.Warning,
                "Adjusted close is missing.",
                sessionDate,
                rowNumber));
        }

        if (bar.AdjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.adjustment_policy_unknown",
                MarketDataDiagnosticSeverity.Warning,
                "Price adjustment policy is unknown.",
                sessionDate,
                rowNumber));
        }

        if (bar.AdjustmentPolicy != snapshotProvenance.AdjustmentPolicy)
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.adjustment_policy_mismatch",
                MarketDataDiagnosticSeverity.Error,
                "Bar adjustment policy conflicts with the snapshot adjustment policy.",
                sessionDate,
                rowNumber));
        }

        MarketDataProvenance? provenance = bar.Provenance;
        if (provenance is null)
        {
            if (!snapshotProvenance.DataAvailableAtUtc.HasValue)
            {
                AddUnknownAvailabilityDiagnostic(diagnostics, sessionDate, rowNumber);
            }

            return;
        }

        if (!string.Equals(provenance.SourceId, snapshotProvenance.SourceId, StringComparison.Ordinal)
            || !string.Equals(provenance.DatasetId, snapshotProvenance.DatasetId, StringComparison.Ordinal)
            || !string.Equals(
                provenance.ProviderAdjustmentDescription,
                snapshotProvenance.ProviderAdjustmentDescription,
                StringComparison.Ordinal))
        {
            diagnostics.Add(new MarketDataDiagnostic(
                "data.provenance_mismatch",
                MarketDataDiagnosticSeverity.Error,
                "Bar provenance conflicts with the snapshot source, dataset, or adjustment metadata.",
                sessionDate,
                rowNumber));
        }

        if (!provenance.DataAvailableAtUtc.HasValue)
        {
            AddUnknownAvailabilityDiagnostic(diagnostics, sessionDate, rowNumber);
        }
    }

    private static void ValidateSequence(
        IReadOnlyList<(MarketBar Bar, int RowNumber)> bars,
        ITradingCalendar calendar,
        MarketDataValidationOptions options,
        List<MarketDataDiagnostic> diagnostics)
    {
        Dictionary<DateOnly, int> firstRowsByDate = [];
        HashSet<DateOnly> presentDates = bars.Select(item => item.Bar.SessionDate).ToHashSet();
        HashSet<DateOnly> reportedMissingDates = [];
        (MarketBar Bar, int RowNumber)? previous = null;
        foreach ((MarketBar bar, int currentRow) in bars)
        {
            if (firstRowsByDate.TryGetValue(bar.SessionDate, out int firstRow))
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.duplicate_session",
                    MarketDataDiagnosticSeverity.Error,
                    $"Session date duplicates row {firstRow}.",
                    bar.SessionDate,
                    currentRow));
            }
            else
            {
                firstRowsByDate.Add(bar.SessionDate, currentRow);
            }

            if (previous is { } prior)
            {
                if (bar.SessionDate < prior.Bar.SessionDate)
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "data.out_of_order_session",
                        MarketDataDiagnosticSeverity.Error,
                        "Session dates must be in strictly increasing order.",
                        bar.SessionDate,
                        currentRow));
                }
                else if (bar.SessionDate > prior.Bar.SessionDate)
                {
                    AddMissingTradingSessions(
                        prior.Bar.SessionDate.AddDays(1),
                        bar.SessionDate.AddDays(-1),
                        calendar,
                        presentDates,
                        reportedMissingDates,
                        options.RequireCompleteSessions,
                        diagnostics);
                    AddChangeDiagnostics(prior.Bar, bar, currentRow, options, diagnostics);
                }
            }

            previous = (bar, currentRow);
        }

        if (options.ExpectedStartDate.HasValue || options.ExpectedEndDate.HasValue)
        {
            DateOnly? rangeStart = options.ExpectedStartDate ?? (bars.Count > 0 ? bars[0].Bar.SessionDate : null);
            DateOnly? rangeEnd = options.ExpectedEndDate ?? (bars.Count > 0 ? bars[^1].Bar.SessionDate : null);
            if (rangeStart.HasValue && rangeEnd.HasValue)
            {
                AddMissingTradingSessions(
                    rangeStart.Value,
                    rangeEnd.Value,
                    calendar,
                    presentDates,
                    reportedMissingDates,
                    options.RequireCompleteSessions,
                    diagnostics);
            }

            foreach (DateOnly actualDate in firstRowsByDate.Keys)
            {
                if ((options.ExpectedStartDate.HasValue && actualDate < options.ExpectedStartDate.Value)
                    || (options.ExpectedEndDate.HasValue && actualDate > options.ExpectedEndDate.Value))
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "data.outside_expected_range",
                        MarketDataDiagnosticSeverity.Warning,
                        "Session date falls outside the expected data range.",
                        actualDate,
                        firstRowsByDate[actualDate]));
                }
            }

            if (bars.Count > 0 && options.ExpectedEndDate.HasValue)
            {
                DateOnly expectedLatestSession;
                try
                {
                    expectedLatestSession = calendar.IsTradingSession(options.ExpectedEndDate.Value)
                        ? options.ExpectedEndDate.Value
                        : calendar.PreviousTradingSession(options.ExpectedEndDate.Value);
                }
                catch (NotSupportedException)
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "calendar.unsupported_date",
                        MarketDataDiagnosticSeverity.Error,
                        "Expected end date is outside the selected calendar's supported range.",
                        options.ExpectedEndDate));
                    expectedLatestSession = bars[^1].Bar.SessionDate;
                }

                if (bars[^1].Bar.SessionDate < expectedLatestSession)
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "data.stale_or_incomplete",
                        MarketDataDiagnosticSeverity.Warning,
                        "The latest bar predates the last expected trading session.",
                        bars[^1].Bar.SessionDate,
                        bars[^1].RowNumber));
                }
            }
        }
    }

    private static void AddMissingTradingSessions(
        DateOnly start,
        DateOnly end,
        ITradingCalendar calendar,
        HashSet<DateOnly> presentDates,
        HashSet<DateOnly> reportedMissingDates,
        bool requireCompleteSessions,
        List<MarketDataDiagnostic> diagnostics)
    {
        if (end < start)
        {
            return;
        }

        for (DateOnly date = start; date <= end; date = date.AddDays(1))
        {
            if (presentDates.Contains(date) || !reportedMissingDates.Add(date))
            {
                continue;
            }

            bool isTradingSession;
            try
            {
                isTradingSession = calendar.IsTradingSession(date);
            }
            catch (NotSupportedException)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "calendar.unsupported_date",
                    MarketDataDiagnosticSeverity.Error,
                    "Expected date is outside the selected calendar's supported range.",
                    date));
                return;
            }

            if (isTradingSession)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.missing_trading_session",
                    requireCompleteSessions ? MarketDataDiagnosticSeverity.Error : MarketDataDiagnosticSeverity.Warning,
                    "Expected trading session is missing from the candidate data.",
                    date));
            }
        }
    }

    private static void AddChangeDiagnostics(
        MarketBar previous,
        MarketBar current,
        int rowNumber,
        MarketDataValidationOptions options,
        List<MarketDataDiagnostic> diagnostics)
    {
        if (options.SuspiciousPriceChangeFraction is decimal priceThreshold)
        {
            decimal change = Math.Abs(current.Close - previous.Close) / previous.Close;
            if (change >= priceThreshold)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.suspicious_price_change",
                    MarketDataDiagnosticSeverity.Warning,
                    "Close-to-close price change meets or exceeds the configured warning threshold.",
                    current.SessionDate,
                    rowNumber));
            }
        }

        if (options.SuspiciousVolumeChangeFraction is decimal volumeThreshold)
        {
            decimal baseline = Math.Max(previous.Volume, 1m);
            decimal change = Math.Abs(current.Volume - previous.Volume) / baseline;
            if (change >= volumeThreshold)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "data.suspicious_volume_change",
                    MarketDataDiagnosticSeverity.Warning,
                    "Volume change meets or exceeds the configured warning threshold.",
                    current.SessionDate,
                    rowNumber));
            }
        }
    }

    private static void AddUnknownAvailabilityDiagnostic(
        List<MarketDataDiagnostic> diagnostics,
        DateOnly sessionDate,
        int rowNumber)
    {
        diagnostics.Add(new MarketDataDiagnostic(
            "data.availability_unknown",
            MarketDataDiagnosticSeverity.Warning,
            "Historical data-availability timestamp is unknown; retrieval time is not a substitute.",
            sessionDate,
            rowNumber));
    }
}