using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research;

internal enum PointInTimeTrainingWindowStatus
{
    Ready = 0,
    RejectedForMissingSessions = 1,
    InsufficientHistory = 2,
}

internal sealed record PointInTimeTrainingWindow(
    PointInTimeTrainingWindowStatus Status,
    ImmutableArray<ForecastTrainingObservation> Observations,
    TrainingSessionSequence SessionSequence,
    ImmutableArray<ForecastDiagnostic> Diagnostics);

internal sealed class PointInTimeTrainingWindowBuilder
{
    private const string CalendarHistoryInsufficientCode = "walkforward.training_window.calendar_history_insufficient";

    public bool TryResolveStartSession(
        MarketDataSnapshot snapshot,
        DateOnly originSession,
        DateTimeOffset informationCutoffUtc,
        TrainingWindowSpecification specification,
        ITradingCalendar calendar,
        CancellationToken cancellationToken,
        out DateOnly startSession,
        out ForecastDiagnostic? diagnostic)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(calendar);
        cancellationToken.ThrowIfCancellationRequested();

        if (specification.Mode == TrainingWindowMode.Expanding)
        {
            startSession = FindFirstEligibleSession(
                snapshot,
                originSession,
                informationCutoffUtc,
                calendar,
                cancellationToken);
            diagnostic = null;
            return true;
        }

        if (specification.Mode == TrainingWindowMode.Rolling)
        {
            return TryGetRollingStartSession(
                originSession,
                specification.MaximumLookbackTradingSessions!.Value,
                calendar,
                cancellationToken,
                out startSession,
                out diagnostic);
        }

        throw new ArgumentOutOfRangeException(nameof(specification), "Unsupported training-window mode.");
    }

    public PointInTimeTrainingWindow Build(
        MarketDataSnapshot snapshot,
        DateOnly originSession,
        DateTimeOffset informationCutoffUtc,
        DateOnly startSession,
        TrainingWindowSpecification specification,
        ITradingCalendar calendar,
        string calendarIdentifier,
        string calendarVersion,
        IReadOnlyDictionary<DateOnly, MarketBar> barsBySession,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(barsBySession);
        cancellationToken.ThrowIfCancellationRequested();

        ImmutableArray<DateOnly> expectedSessions = GetSessions(
            startSession,
            originSession,
            calendar,
            cancellationToken);
        TrainingSessionSequence sessionSequence = new(
            calendarIdentifier,
            calendarVersion,
            expectedSessions);
        ImmutableArray<ForecastTrainingObservation>.Builder observations = ImmutableArray.CreateBuilder<ForecastTrainingObservation>();
        int missingSessionCount = 0;
        DateOnly? firstMissingSession = null;

        foreach (DateOnly session in expectedSessions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!barsBySession.TryGetValue(session, out MarketBar? bar)
                || bar is null
                || !TryGetEligibleAvailability(snapshot, bar, informationCutoffUtc, out DateTimeOffset availableAtUtc))
            {
                missingSessionCount++;
                firstMissingSession ??= session;
                continue;
            }

            observations.Add(new ForecastTrainingObservation(bar, availableAtUtc));
        }

        ImmutableArray<ForecastDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastDiagnostic>();
        if (missingSessionCount > 0)
        {
            DateOnly firstMissing = firstMissingSession!.Value;
            string count = missingSessionCount.ToString(CultureInfo.InvariantCulture);
            string date = firstMissing.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string message = $"{count} expected trading session(s) have no eligible observation; first missing session is {date}.";
            diagnostics.Add(new ForecastDiagnostic(
                specification.MissingSessionBehavior == MissingSessionBehavior.RejectWindow
                    ? "walkforward.training_window.incomplete"
                    : "walkforward.training_window.gaps_preserved",
                message));
        }

        ImmutableArray<ForecastTrainingObservation> copiedObservations = observations.ToImmutable();
        if (missingSessionCount > 0 && specification.MissingSessionBehavior == MissingSessionBehavior.RejectWindow)
        {
            return new PointInTimeTrainingWindow(
                PointInTimeTrainingWindowStatus.RejectedForMissingSessions,
                copiedObservations,
                sessionSequence,
                diagnostics.ToImmutable());
        }

        if (copiedObservations.Length < specification.MinimumObservationCount)
        {
            diagnostics.Add(new ForecastDiagnostic(
                "walkforward.training_window.insufficient_history",
                $"The training window contains {copiedObservations.Length.ToString(CultureInfo.InvariantCulture)} eligible observation(s); "
                + $"{specification.MinimumObservationCount.ToString(CultureInfo.InvariantCulture)} are required."));
            return new PointInTimeTrainingWindow(
                PointInTimeTrainingWindowStatus.InsufficientHistory,
                copiedObservations,
                sessionSequence,
                diagnostics.ToImmutable());
        }

        return new PointInTimeTrainingWindow(
            PointInTimeTrainingWindowStatus.Ready,
            copiedObservations,
            sessionSequence,
            diagnostics.ToImmutable());
    }

    private static DateOnly FindFirstEligibleSession(
        MarketDataSnapshot snapshot,
        DateOnly originSession,
        DateTimeOffset informationCutoffUtc,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        foreach (MarketBar bar in snapshot.Bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (bar.SessionDate > originSession)
            {
                break;
            }

            if (!IsEligible(snapshot, bar, informationCutoffUtc, out _))
            {
                continue;
            }

            if (!calendar.IsTradingSession(bar.SessionDate))
            {
                throw new ArgumentException(
                    $"Eligible training observation {bar.SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} is not a trading session.",
                    nameof(snapshot));
            }

            return bar.SessionDate;
        }

        throw new InvalidOperationException("The eligible origin observation must establish an expanding-window start.");
    }

    private static bool TryGetRollingStartSession(
        DateOnly originSession,
        int maximumLookbackTradingSessions,
        ITradingCalendar calendar,
        CancellationToken cancellationToken,
        out DateOnly startSession,
        out ForecastDiagnostic? diagnostic)
    {
        DateOnly currentSession = originSession;
        if (calendar.FirstSupportedTradingSession == default
            || calendar.LastSupportedTradingSession == default
            || calendar.FirstSupportedTradingSession > calendar.LastSupportedTradingSession
            || originSession < calendar.FirstSupportedTradingSession
            || originSession > calendar.LastSupportedTradingSession)
        {
            throw new InvalidOperationException("The trading calendar reported an inconsistent supported-session range.");
        }

        for (int step = 1; step < maximumLookbackTradingSessions; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (currentSession == calendar.FirstSupportedTradingSession)
            {
                startSession = default;
                diagnostic = new ForecastDiagnostic(
                    CalendarHistoryInsufficientCode,
                    $"The configured rolling lookback of {maximumLookbackTradingSessions.ToString(CultureInfo.InvariantCulture)} trading sessions exceeds supported calendar history beginning on "
                    + $"{calendar.FirstSupportedTradingSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}; the complete window is unavailable.");
                return false;
            }

            if (currentSession < calendar.FirstSupportedTradingSession)
            {
                throw new InvalidOperationException("The trading calendar advanced before its first supported session.");
            }

            currentSession = calendar.PreviousTradingSession(currentSession);
            cancellationToken.ThrowIfCancellationRequested();
            if (currentSession < calendar.FirstSupportedTradingSession)
            {
                throw new InvalidOperationException("The trading calendar returned a session before its declared supported range.");
            }
        }

        startSession = currentSession;
        diagnostic = null;
        return true;
    }

    private static ImmutableArray<DateOnly> GetSessions(
        DateOnly startSession,
        DateOnly endSession,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (startSession > endSession)
        {
            throw new ArgumentException("Training-window start must not follow its origin.", nameof(startSession));
        }

        cancellationToken.ThrowIfCancellationRequested();
        bool validStart = calendar.IsTradingSession(startSession);
        cancellationToken.ThrowIfCancellationRequested();
        bool validEnd = calendar.IsTradingSession(endSession);
        cancellationToken.ThrowIfCancellationRequested();
        if (!validStart || !validEnd)
        {
            throw new ArgumentException("Training-window endpoints must be trading sessions.");
        }

        ImmutableArray<DateOnly>.Builder sessions = ImmutableArray.CreateBuilder<DateOnly>();
        DateOnly current = startSession;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sessions.Add(current);
            if (current == endSession)
            {
                break;
            }

            current = calendar.NextTradingSession(current);
            cancellationToken.ThrowIfCancellationRequested();
            if (current > endSession)
            {
                throw new InvalidOperationException("The trading calendar did not enumerate the requested training window.");
            }
        }

        return sessions.ToImmutable();
    }

    private static bool TryGetEligibleAvailability(
        MarketDataSnapshot snapshot,
        MarketBar bar,
        DateTimeOffset informationCutoffUtc,
        out DateTimeOffset availableAtUtc) =>
        IsEligible(snapshot, bar, informationCutoffUtc, out availableAtUtc);

    private static bool IsEligible(
        MarketDataSnapshot snapshot,
        MarketBar bar,
        DateTimeOffset informationCutoffUtc,
        out DateTimeOffset availableAtUtc)
    {
        MarketDataProvenance provenance = bar.Provenance ?? snapshot.Provenance;
        DateTimeOffset? availability = provenance.DataAvailableAtUtc;
        if (bar.AdjustedClose.HasValue
            && Enum.IsDefined(bar.AdjustmentPolicy)
            && bar.AdjustmentPolicy != PriceAdjustmentPolicy.Unknown
            && availability is DateTimeOffset knownAvailability
            && knownAvailability <= informationCutoffUtc)
        {
            availableAtUtc = knownAvailability;
            return true;
        }

        availableAtUtc = default;
        return false;
    }
}
