using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research;

public sealed class WalkForwardCoordinator
{
    private const string OriginObservationMissingCode = "walkforward.origin.observation_missing";
    private const string OriginAdjustedCloseUnavailableCode = "walkforward.origin.adjusted_close_unavailable";
    private const string OriginAvailabilityUnknownCode = "walkforward.origin.availability_unknown";
    private const string ModelExecutionFailedCode = "walkforward.model.execution_failed";
    private const string ModelResultInvalidCode = "walkforward.model.result_invalid";

    private readonly PointInTimeTrainingWindowBuilder trainingWindowBuilder = new();

    public async Task<WalkForwardResult> ExecuteAsync(WalkForwardRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        ImmutableArray<PlannedOrigin> plans = CreateOriginPlans(request, cancellationToken);
        Dictionary<DateOnly, MarketBar> barsBySession = CreateHistoricalBarIndex(request, cancellationToken);
        ImmutableArray<PreparedOrigin> preparedOrigins = PrepareOrigins(request, plans, barsBySession, cancellationToken);
        ImmutableArray<WalkForwardOriginResult>.Builder originResults = ImmutableArray.CreateBuilder<WalkForwardOriginResult>(preparedOrigins.Length);

        foreach (PreparedOrigin origin in preparedOrigins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WalkForwardOriginStatus status = origin.Status;
            ImmutableArray<ForecastDiagnostic> diagnostics = origin.Diagnostics;
            PointInTimeTrainingWindow? window = null;
            if (status == WalkForwardOriginStatus.Completed)
            {
                window = trainingWindowBuilder.Build(
                    request.Snapshot,
                    origin.OriginSession,
                    origin.InformationCutoffUtc!.Value,
                    origin.TrainingWindowStartSession!.Value,
                    request.Specification.TrainingWindow,
                    request.TradingCalendar,
                    request.CalendarIdentifier,
                    request.CalendarVersion,
                    barsBySession,
                    cancellationToken);
                status = window.Status switch
                {
                    PointInTimeTrainingWindowStatus.Ready => WalkForwardOriginStatus.Completed,
                    PointInTimeTrainingWindowStatus.RejectedForMissingSessions => WalkForwardOriginStatus.TrainingWindowRejected,
                    PointInTimeTrainingWindowStatus.InsufficientHistory => WalkForwardOriginStatus.InsufficientHistory,
                    _ => throw new ArgumentOutOfRangeException(nameof(window), "Unsupported training-window status.")
                };
                diagnostics = window.Diagnostics;
            }

            ImmutableArray<WalkForwardModelResult>.Builder modelResults = ImmutableArray.CreateBuilder<WalkForwardModelResult>(request.Models.Length);
            foreach (WalkForwardModelDefinition model in request.Models)
            {
                cancellationToken.ThrowIfCancellationRequested();
                modelResults.Add(status == WalkForwardOriginStatus.Completed
                    ? await ExecuteModelAsync(request, origin, window!, model, cancellationToken).ConfigureAwait(false)
                    : CreateNotInvokedResult(model, origin.Targets, status, diagnostics, cancellationToken));
            }

            cancellationToken.ThrowIfCancellationRequested();
            originResults.Add(new WalkForwardOriginResult(
                origin.OriginSession,
                status,
                origin.InformationCutoffUtc,
                origin.OriginAdjustedClose,
                origin.Targets,
                diagnostics,
                modelResults.ToImmutable()));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new WalkForwardResult(request, originResults.ToImmutable());
    }

    private static ImmutableArray<PlannedOrigin> CreateOriginPlans(
        WalkForwardRequest request,
        CancellationToken cancellationToken)
    {
        WalkForwardSpecification specification = request.Specification;
        ITradingCalendar calendar = request.TradingCalendar;
        cancellationToken.ThrowIfCancellationRequested();
        if (specification.CutoffPolicy != ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc)
        {
            throw new NotSupportedException($"Cutoff policy '{specification.CutoffPolicy}' is not supported.");
        }

        bool validOriginStart = calendar.IsTradingSession(specification.OriginStartSession);
        cancellationToken.ThrowIfCancellationRequested();
        bool validOriginEnd = calendar.IsTradingSession(specification.OriginEndSession);
        cancellationToken.ThrowIfCancellationRequested();
        if (!validOriginStart || !validOriginEnd)
        {
            throw new ArgumentException("Walk-forward origin endpoints must both be supported trading sessions.", nameof(request));
        }

        ImmutableArray<PlannedOrigin>.Builder plans = ImmutableArray.CreateBuilder<PlannedOrigin>();
        DateOnly currentOrigin = specification.OriginStartSession;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ImmutableArray<ForecastTarget>.Builder targets = ImmutableArray.CreateBuilder<ForecastTarget>(specification.ForecastHorizons.Length);
            DateOnly? previousTarget = null;
            foreach (ForecastHorizon horizon in specification.ForecastHorizons)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DateOnly targetSession = AdvanceTradingSessions(
                    currentOrigin,
                    horizon.TradingDays,
                    calendar,
                    cancellationToken);
                if (targetSession <= currentOrigin || (previousTarget.HasValue && targetSession <= previousTarget.Value))
                {
                    throw new InvalidOperationException("The trading calendar produced invalid forecast target ordering.");
                }

                targets.Add(new ForecastTarget(horizon, targetSession));
                previousTarget = targetSession;
            }

            plans.Add(new PlannedOrigin(currentOrigin, targets.ToImmutable()));
            if (!TryAdvanceTradingSessions(
                currentOrigin,
                specification.OriginEndSession,
                specification.OriginStrideTradingSessions,
                calendar,
                cancellationToken,
                out DateOnly nextOrigin))
            {
                break;
            }

            if (nextOrigin <= currentOrigin)
            {
                throw new InvalidOperationException("The trading calendar did not advance the forecast origin.");
            }

            currentOrigin = nextOrigin;
        }

        return plans.ToImmutable();
    }

    private ImmutableArray<PreparedOrigin> PrepareOrigins(
        WalkForwardRequest request,
        ImmutableArray<PlannedOrigin> plans,
        IReadOnlyDictionary<DateOnly, MarketBar> barsBySession,
        CancellationToken cancellationToken)
    {
        ImmutableArray<PreparedOrigin>.Builder prepared = ImmutableArray.CreateBuilder<PreparedOrigin>(plans.Length);
        foreach (PlannedOrigin plan in plans)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryResolveOriginCutoff(
                request.Snapshot,
                plan.OriginSession,
                barsBySession,
                out DateTimeOffset cutoff,
                out decimal? originAdjustedClose,
                out ForecastDiagnostic? originDiagnostic))
            {
                prepared.Add(new PreparedOrigin(
                    plan.OriginSession,
                    WalkForwardOriginStatus.OriginUnavailable,
                    null,
                    null,
                    plan.Targets,
                    [originDiagnostic!],
                    null));
                continue;
            }

            if (!trainingWindowBuilder.TryResolveStartSession(
                request.Snapshot,
                plan.OriginSession,
                cutoff,
                request.Specification.TrainingWindow,
                request.TradingCalendar,
                cancellationToken,
                out DateOnly trainingWindowStartSession,
                out ForecastDiagnostic? resolutionDiagnostic))
            {
                prepared.Add(new PreparedOrigin(
                    plan.OriginSession,
                    WalkForwardOriginStatus.InsufficientHistory,
                    cutoff,
                    originAdjustedClose,
                    plan.Targets,
                    [resolutionDiagnostic!],
                    null));
                continue;
            }

            prepared.Add(new PreparedOrigin(
                plan.OriginSession,
                WalkForwardOriginStatus.Completed,
                cutoff,
                originAdjustedClose,
                plan.Targets,
                ImmutableArray<ForecastDiagnostic>.Empty,
                trainingWindowStartSession));
        }

        return prepared.ToImmutable();
    }

    private static Dictionary<DateOnly, MarketBar> CreateHistoricalBarIndex(
        WalkForwardRequest request,
        CancellationToken cancellationToken)
    {
        Dictionary<DateOnly, MarketBar> barsBySession = [];
        foreach (MarketBar bar in request.Snapshot.Bars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (bar.SessionDate > request.Specification.OriginEndSession)
            {
                break;
            }

            barsBySession.Add(bar.SessionDate, bar);
        }

        return barsBySession;
    }

    private static bool TryResolveOriginCutoff(
        MarketDataSnapshot snapshot,
        DateOnly originSession,
        IReadOnlyDictionary<DateOnly, MarketBar> barsBySession,
        out DateTimeOffset informationCutoffUtc,
        out decimal? originAdjustedClose,
        out ForecastDiagnostic? diagnostic)
    {
        if (!barsBySession.TryGetValue(originSession, out MarketBar? originBar)
            || originBar is null)
        {
            informationCutoffUtc = default;
            originAdjustedClose = null;
            diagnostic = new ForecastDiagnostic(
                OriginObservationMissingCode,
                "The planned origin session has no market-data observation in the snapshot.");
            return false;
        }

        if (!originBar.AdjustedClose.HasValue
            || !Enum.IsDefined(originBar.AdjustmentPolicy)
            || originBar.AdjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            informationCutoffUtc = default;
            originAdjustedClose = null;
            diagnostic = new ForecastDiagnostic(
                OriginAdjustedCloseUnavailableCode,
                "The origin observation has no supported adjusted close.");
            return false;
        }

        MarketDataProvenance effectiveProvenance = originBar.Provenance ?? snapshot.Provenance;
        if (!effectiveProvenance.DataAvailableAtUtc.HasValue)
        {
            informationCutoffUtc = default;
            originAdjustedClose = null;
            diagnostic = new ForecastDiagnostic(
                OriginAvailabilityUnknownCode,
                "The origin adjusted-close observation has no known effective source-availability timestamp.");
            return false;
        }

        informationCutoffUtc = effectiveProvenance.DataAvailableAtUtc.Value;
        originAdjustedClose = originBar.AdjustedClose.Value;
        diagnostic = null;
        return true;
    }

    private static async Task<WalkForwardModelResult> ExecuteModelAsync(
        WalkForwardRequest request,
        PreparedOrigin origin,
        PointInTimeTrainingWindow window,
        WalkForwardModelDefinition model,
        CancellationToken cancellationToken)
    {
        ForecastModelRequest modelRequest = new(
            request.Snapshot.Instrument,
            origin.OriginSession,
            origin.InformationCutoffUtc!.Value,
            window.Observations,
            origin.Targets,
            model.Configuration,
            request.RandomSeed,
            window.SessionSequence);

        ForecastModelResult? modelResult;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            modelResult = await model.Model.ForecastAsync(modelRequest, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            return CreateModelFailure(model, origin.Targets, ModelExecutionFailedCode, exception.GetType().Name, cancellationToken);
        }

        try
        {
            if (modelResult is null)
            {
                throw new InvalidOperationException("Forecast model returned no result.");
            }

            modelResult.ValidateFor(modelRequest, model.Identity);
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            return CreateModelFailure(model, origin.Targets, ModelResultInvalidCode, exception.GetType().Name, cancellationToken);
        }

        return new WalkForwardModelResult(
            model.Identity,
            WalkForwardModelExecutionStatus.Completed,
            modelResult!.Forecasts,
            modelResult.Forecasts.SelectMany(forecast => forecast.Diagnostics));
    }

    private static WalkForwardModelResult CreateNotInvokedResult(
        WalkForwardModelDefinition model,
        ImmutableArray<ForecastTarget> targets,
        WalkForwardOriginStatus originStatus,
        ImmutableArray<ForecastDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        ForecastStatus forecastStatus = originStatus == WalkForwardOriginStatus.InsufficientHistory
            ? ForecastStatus.InsufficientHistory
            : ForecastStatus.InvalidInput;
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(targets.Length);
        foreach (ForecastTarget target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            forecasts.Add(new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                forecastStatus,
                diagnostics: diagnostics));
        }

        return new WalkForwardModelResult(
            model.Identity,
            WalkForwardModelExecutionStatus.NotInvoked,
            forecasts.ToImmutable(),
            diagnostics);
    }

    private static WalkForwardModelResult CreateModelFailure(
        WalkForwardModelDefinition model,
        ImmutableArray<ForecastTarget> targets,
        string diagnosticCode,
        string exceptionType,
        CancellationToken cancellationToken)
    {
        ForecastDiagnostic diagnostic = new(
            diagnosticCode,
            $"Model execution could not be validated ({exceptionType}); all requested horizons were retained as failures.");
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(targets.Length);
        foreach (ForecastTarget target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            forecasts.Add(new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                ForecastStatus.ModelFailure,
                diagnostics: [diagnostic]));
        }

        return new WalkForwardModelResult(
            model.Identity,
            WalkForwardModelExecutionStatus.ModelFailure,
            forecasts.ToImmutable(),
            [diagnostic]);
    }

    private static DateOnly AdvanceTradingSessions(
        DateOnly session,
        int count,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        DateOnly target = session;
        for (int step = 0; step < count; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            target = calendar.NextTradingSession(target);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return target;
    }

    private static bool TryAdvanceTradingSessions(
        DateOnly session,
        DateOnly endSession,
        int count,
        ITradingCalendar calendar,
        CancellationToken cancellationToken,
        out DateOnly advancedSession)
    {
        DateOnly current = session;
        for (int step = 0; step < count; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (current == endSession)
            {
                advancedSession = default;
                return false;
            }

            current = calendar.NextTradingSession(current);
            cancellationToken.ThrowIfCancellationRequested();
            if (current > endSession)
            {
                advancedSession = default;
                return false;
            }
        }

        advancedSession = current;
        return true;
    }

    private static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException
            or StackOverflowException
            or AccessViolationException
            or SEHException;

    private sealed record PlannedOrigin(DateOnly OriginSession, ImmutableArray<ForecastTarget> Targets);

    private sealed record PreparedOrigin(
        DateOnly OriginSession,
        WalkForwardOriginStatus Status,
        DateTimeOffset? InformationCutoffUtc,
        decimal? OriginAdjustedClose,
        ImmutableArray<ForecastTarget> Targets,
        ImmutableArray<ForecastDiagnostic> Diagnostics,
        DateOnly? TrainingWindowStartSession);
}
