using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Evaluation;

namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchExecution(
    HistoricalResearchExperimentSpecification Specification,
    HistoricalResearchDataset Dataset,
    ImmutableArray<HistoricalResearchForecastLedgerRow> ForecastLedger,
    ImmutableArray<HistoricalResearchEvaluationLedgerRow> EvaluationLedger,
    ForecastEvaluationCalculationResult Calculation,
    HistoricalResearchReport Report);

public sealed class HistoricalResearchExecutor
{
    private const string MissingOriginCode = "historical.research.origin.missing";
    private const string InvalidOriginCode = "historical.research.origin.adjusted_close_unavailable";
    private const string IncompleteTrainingCode = "historical.research.training_window.incomplete";
    private const string InsufficientHistoryCode = "historical.research.training_window.insufficient_history";
    private const string ModelFailureCode = "historical.research.model.execution_failed";
    private const string InvalidModelResultCode = "historical.research.model.result_invalid";

    public async Task<HistoricalResearchExecution> ExecuteAsync(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset dataset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(dataset);
        cancellationToken.ThrowIfCancellationRequested();
        if (!dataset.Calendar.IsTradingSession(configuration.EvaluationStartSession)
            || !dataset.Calendar.IsTradingSession(configuration.EvaluationEndSession))
        {
            throw new HistoricalResearchAdmissionException("Evaluation endpoints must be sessions in the imported calendar.");
        }

        HistoricalResearchExperimentSpecification specification = HistoricalResearchExperimentSpecification.Create(configuration, dataset);
        ImmutableArray<HistoricalResearchForecastLedgerRow> forecasts;
        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluations;
        if (configuration.Mode == HistoricalResearchMode.StrictPointInTime)
        {
            (forecasts, evaluations) = await ExecuteStrictAsync(configuration, dataset, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            (forecasts, evaluations) = await ExecuteRetrospectiveAsync(configuration, dataset, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        ForecastEvaluationCalculationResult calculation = HistoricalResearchReportBuilder.CalculateEvaluation(
            specification,
            evaluations,
            cancellationToken);
        HistoricalResearchReport report = HistoricalResearchReportBuilder.Build(
            specification,
            dataset.Imported,
            forecasts,
            evaluations,
            calculation,
            cancellationToken);
        return new HistoricalResearchExecution(specification, dataset, forecasts, evaluations, calculation, report);
    }

    private static async Task<(ImmutableArray<HistoricalResearchForecastLedgerRow> Forecasts, ImmutableArray<HistoricalResearchEvaluationLedgerRow> Evaluations)> ExecuteStrictAsync(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset dataset,
        CancellationToken cancellationToken)
    {
        WalkForwardSpecification walkForwardSpecification = new(
            configuration.OriginStartSession,
            configuration.OriginEndSession,
            configuration.OriginStrideTradingSessions,
            configuration.Horizons,
            ForecastOriginCutoffPolicy.OriginAdjustedCloseAvailableAtUtc,
            configuration.TrainingWindow,
            configuration.Evaluation);
        WalkForwardModelDefinition[] models = configuration.Models
            .Select(model => new WalkForwardModelDefinition(
                A1ResearchRunConfiguration.CreateModel(model.Identity.ModelIdentifier, model.Identity.ModelVersion),
                model.Configuration))
            .ToArray();
        WalkForwardRequest request = new(
            dataset.Snapshot,
            walkForwardSpecification,
            models,
            dataset.Calendar,
            configuration.CalendarIdentifier,
            configuration.CalendarVersion);
        WalkForwardResult result = await new WalkForwardCoordinator().ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        ForecastEvaluationResult evaluation = await new ForecastEvaluationCoordinator().EvaluateAsync(
            new ForecastEvaluationRequest(result, dataset.Snapshot, configuration.EvaluationAsOfUtc!.Value),
            cancellationToken).ConfigureAwait(false);

        Dictionary<(string Model, DateOnly Origin, int Horizon), ForecastEvaluationRecord> records = evaluation.Records
            .ToDictionary(record => (
                record.Identity.ModelIdentity.ModelIdentifier,
                record.Identity.OriginSession,
                record.Identity.HorizonTradingDays));
        ImmutableArray<HistoricalResearchForecastLedgerRow>.Builder forecastRows = ImmutableArray.CreateBuilder<HistoricalResearchForecastLedgerRow>();
        foreach (WalkForwardOriginResult origin in result.Origins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (WalkForwardModelResult model in origin.ModelResults)
            {
                foreach (ForecastHorizonResult forecast in model.Forecasts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    forecastRows.Add(new HistoricalResearchForecastLedgerRow(
                        origin.OriginSession,
                        origin.Status.ToString(),
                        origin.Status == WalkForwardOriginStatus.Completed,
                        model.ExecutionStatus != WalkForwardModelExecutionStatus.NotInvoked,
                        origin.InformationCutoffUtc,
                        origin.OriginAdjustedClose,
                        null,
                        origin.OriginSession,
                        null,
                        model.ModelIdentity.ModelIdentifier,
                        model.ModelIdentity.ModelVersion,
                        model.ModelIdentity.ImplementationMetadata?.CanonicalJson,
                        result.ModelConfigurations.Single(item => item.ModelIdentity == model.ModelIdentity).Configuration.CanonicalJson,
                        forecast.Horizon.TradingDays,
                        forecast.TargetSession,
                        forecast.Status,
                        forecast.PredictedAdjustedClose,
                        ToDiagnostics(origin.Diagnostics, model.Diagnostics, forecast.Diagnostics)));
                }
            }
        }

        ImmutableArray<HistoricalResearchEvaluationLedgerRow> evaluationRows = evaluation.Records
            .Select(HistoricalResearchEvaluationLedgerRow.FromRecord)
            .ToImmutableArray();
        if (records.Count != evaluationRows.Length)
        {
            throw new InvalidOperationException("Strict evaluation ledger contains duplicate model/origin/horizon keys.");
        }

        return (forecastRows.ToImmutable(), evaluationRows);
    }

    private static async Task<(ImmutableArray<HistoricalResearchForecastLedgerRow> Forecasts, ImmutableArray<HistoricalResearchEvaluationLedgerRow> Evaluations)> ExecuteRetrospectiveAsync(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset dataset,
        CancellationToken cancellationToken)
    {
        Dictionary<DateOnly, MarketBar> barsBySession = dataset.Snapshot.Bars.ToDictionary(bar => bar.SessionDate);
        ImmutableArray<PlannedOrigin> origins = PlanOrigins(configuration, dataset.Calendar, cancellationToken);
        WalkForwardModelDefinition[] models = configuration.Models
            .Select(model => new WalkForwardModelDefinition(
                A1ResearchRunConfiguration.CreateModel(model.Identity.ModelIdentifier, model.Identity.ModelVersion),
                model.Configuration))
            .ToArray();
        ImmutableArray<HistoricalResearchForecastLedgerRow>.Builder forecastRows = ImmutableArray.CreateBuilder<HistoricalResearchForecastLedgerRow>();
        ImmutableArray<PendingRetrospectiveEvaluation>.Builder pendingEvaluations = ImmutableArray.CreateBuilder<PendingRetrospectiveEvaluation>();
        foreach (PlannedOrigin plan in origins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool originAvailable = barsBySession.TryGetValue(plan.Session, out MarketBar? originBar)
                && originBar?.AdjustedClose is > 0;
            TrainingWindowResult window = originAvailable
                ? BuildRetrospectiveTrainingWindow(dataset, barsBySession, plan.Session, configuration.TrainingWindow, cancellationToken)
                : TrainingWindowResult.Rejected(
                    WalkForwardOriginStatus.OriginUnavailable,
                    [new ForecastDiagnostic(MissingOriginCode, "The planned origin session has no normalized adjusted-close observation.")]);
            bool eligible = originAvailable && window.Status == WalkForwardOriginStatus.Completed;
            ImmutableArray<ForecastTrainingObservation> observations = window.Observations;
            decimal? originClose = originAvailable ? originBar!.AdjustedClose : null;
            ImmutableArray<ForecastTrainingObservation> modelObservations = observations;

            foreach (WalkForwardModelDefinition model in models)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ImmutableArray<ForecastHorizonResult> forecasts;
                bool attempted = false;
                if (eligible)
                {
                    attempted = true;
                    ForecastModelRequest modelRequest = new(
                        dataset.Snapshot.Instrument,
                        plan.Session,
                        originInformationCutoffUtc: null,
                        modelObservations,
                        plan.Targets,
                        model.Configuration,
                        trainingSessionSequence: window.SessionSequence,
                        dataMode: ForecastModelDataMode.Retrospective);
                    forecasts = await ExecuteRetrospectiveModelAsync(model, modelRequest, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    ForecastStatus status = window.Status == WalkForwardOriginStatus.InsufficientHistory
                        ? ForecastStatus.InsufficientHistory
                        : ForecastStatus.InvalidInput;
                    ImmutableArray<ForecastDiagnostic> failureDiagnostics = window.Diagnostics.IsEmpty
                        ? [new ForecastDiagnostic(InvalidOriginCode, "The retrospective origin or training window is not eligible.")]
                        : window.Diagnostics;
                    forecasts = plan.Targets.Select(target => new ForecastHorizonResult(
                        target.Horizon,
                        target.TargetSession,
                        status,
                        diagnostics: failureDiagnostics)).ToImmutableArray();
                }

                foreach (ForecastHorizonResult forecast in forecasts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ImmutableArray<HistoricalResearchDiagnostic> diagnostics = ToDiagnostics(window.Diagnostics, forecast.Diagnostics);
                    string modelStatus = eligible ? WalkForwardOriginStatus.Completed.ToString() : window.Status.ToString();
                    HistoricalResearchForecastLedgerRow forecastRow = new(
                        plan.Session,
                        modelStatus,
                        eligible,
                        attempted,
                        null,
                        originClose,
                        eligible ? observations[0].Bar.SessionDate : null,
                        eligible ? plan.Session : null,
                        eligible ? observations.Length : null,
                        model.Identity.ModelIdentifier,
                        model.Identity.ModelVersion,
                        model.Identity.ImplementationMetadata?.CanonicalJson,
                        model.Configuration.CanonicalJson,
                        forecast.Horizon.TradingDays,
                        forecast.TargetSession,
                        forecast.Status,
                        forecast.PredictedAdjustedClose,
                        diagnostics);
                    forecastRows.Add(forecastRow);
                    ForecastEvaluationDisposition disposition = forecast.TargetSession >= configuration.EvaluationStartSession
                        && forecast.TargetSession <= configuration.EvaluationEndSession
                            ? ForecastEvaluationDisposition.IncludedInEvaluationWindow
                            : ForecastEvaluationDisposition.ExcludedFromEvaluationWindow;
                    pendingEvaluations.Add(new PendingRetrospectiveEvaluation(forecastRow, disposition));
                }
            }
        }

        ImmutableArray<HistoricalResearchEvaluationLedgerRow>.Builder evaluationRows = ImmutableArray.CreateBuilder<HistoricalResearchEvaluationLedgerRow>(pendingEvaluations.Count);
        foreach (PendingRetrospectiveEvaluation pending in pendingEvaluations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalResearchForecastLedgerRow forecast = pending.Forecast;
            ForecastOutcomeStatus outcomeStatus = barsBySession.TryGetValue(forecast.TargetSession, out MarketBar? targetBar)
                && targetBar?.AdjustedClose is > 0
                    ? ForecastOutcomeStatus.RetrospectiveValue
                    : ForecastOutcomeStatus.Missing;
            decimal? outcome = outcomeStatus == ForecastOutcomeStatus.RetrospectiveValue ? targetBar!.AdjustedClose : null;
            ImmutableArray<HistoricalResearchDiagnostic> evaluationDiagnostics = forecast.Diagnostics;
            if (outcomeStatus == ForecastOutcomeStatus.Missing)
            {
                evaluationDiagnostics = evaluationDiagnostics.Add(new HistoricalResearchDiagnostic(
                    "historical.research.outcome.missing",
                    "The imported dataset has no normalized adjusted-close value for the target session."));
            }

            if (pending.Disposition == ForecastEvaluationDisposition.ExcludedFromEvaluationWindow)
            {
                evaluationDiagnostics = evaluationDiagnostics.Add(new HistoricalResearchDiagnostic(
                    "historical.research.target.outside_evaluation_window",
                    "Forecast target session is outside the inclusive evaluation target window."));
            }

            evaluationRows.Add(new HistoricalResearchEvaluationLedgerRow(
                dataset.Snapshot.Instrument.InstrumentId,
                forecast.ModelIdentifier,
                forecast.ModelVersion,
                forecast.ModelImplementationMetadata,
                forecast.ModelConfiguration,
                forecast.OriginSession,
                null,
                forecast.TargetSession,
                forecast.HorizonTradingSessions,
                forecast.ForecastStatus,
                forecast.PredictedAdjustedClose,
                forecast.OriginAdjustedClose,
                outcomeStatus,
                outcome,
                null,
                pending.Disposition,
                evaluationDiagnostics));
        }

        return (forecastRows.ToImmutable(), evaluationRows.ToImmutable());
    }

    private static async Task<ImmutableArray<ForecastHorizonResult>> ExecuteRetrospectiveModelAsync(
        WalkForwardModelDefinition model,
        ForecastModelRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastModelResult? result = await model.Model.ForecastAsync(request, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (result is null)
            {
                throw new InvalidOperationException("Forecast model returned no result.");
            }

            result.ValidateFor(request, model.Identity);
            return result.Forecasts;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            return request.Targets.Select(target => new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                ForecastStatus.ModelFailure,
                diagnostics: [new ForecastDiagnostic(
                    ModelFailureCode,
                    $"Retrospective model execution could not be validated ({exception.GetType().Name}).")])).ToImmutableArray();
        }
    }

    private static TrainingWindowResult BuildRetrospectiveTrainingWindow(
        HistoricalResearchDataset dataset,
        IReadOnlyDictionary<DateOnly, MarketBar> barsBySession,
        DateOnly originSession,
        TrainingWindowSpecification specification,
        CancellationToken cancellationToken)
    {
        DateOnly startSession;
        if (specification.Mode == TrainingWindowMode.Expanding)
        {
            startSession = dataset.Snapshot.Bars[0].SessionDate;
            if (startSession > originSession)
            {
                return TrainingWindowResult.Rejected(
                    WalkForwardOriginStatus.InsufficientHistory,
                    [new ForecastDiagnostic(InsufficientHistoryCode, "No imported observation exists on or before the retrospective origin.")]);
            }
        }
        else
        {
            startSession = originSession;
            for (int step = 1; step < specification.MaximumLookbackTradingSessions; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (startSession == dataset.Calendar.FirstSupportedTradingSession)
                {
                    return TrainingWindowResult.Rejected(
                        WalkForwardOriginStatus.InsufficientHistory,
                        [new ForecastDiagnostic(InsufficientHistoryCode, "The complete configured rolling window exceeds the supported calendar history.")]);
                }

                startSession = dataset.Calendar.PreviousTradingSession(startSession);
            }
        }

        ImmutableArray<DateOnly>.Builder expected = ImmutableArray.CreateBuilder<DateOnly>();
        DateOnly session = startSession;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            expected.Add(session);
            if (session == originSession)
            {
                break;
            }

            session = dataset.Calendar.NextTradingSession(session);
            if (session > originSession)
            {
                throw new InvalidOperationException("The imported calendar did not enumerate the retrospective training window.");
            }
        }

        ImmutableArray<ForecastTrainingObservation>.Builder observations = ImmutableArray.CreateBuilder<ForecastTrainingObservation>();
        int missing = 0;
        DateOnly? firstMissing = null;
        foreach (DateOnly expectedSession in expected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!barsBySession.TryGetValue(expectedSession, out MarketBar? bar) || bar is null)
            {
                missing++;
                firstMissing ??= expectedSession;
                continue;
            }

            DateTimeOffset? availability = (bar.Provenance ?? dataset.Snapshot.Provenance).DataAvailableAtUtc;
            observations.Add(new ForecastTrainingObservation(bar, availability));
        }

        TrainingSessionSequence sequence = new(dataset.Imported.Result.Specification.CalendarIdentifier,
            dataset.Imported.Result.Specification.CalendarVersion, expected);
        ImmutableArray<ForecastTrainingObservation> copied = observations.ToImmutable();
        if (missing > 0 && specification.MissingSessionBehavior == MissingSessionBehavior.RejectWindow)
        {
            return TrainingWindowResult.Rejected(
                WalkForwardOriginStatus.TrainingWindowRejected,
                [new ForecastDiagnostic(
                    IncompleteTrainingCode,
                    $"{missing.ToString(System.Globalization.CultureInfo.InvariantCulture)} expected session(s) have no observation; first missing session is {firstMissing!.Value:yyyy-MM-dd}.")],
                copied,
                sequence);
        }

        if (copied.Length < specification.MinimumObservationCount)
        {
            return TrainingWindowResult.Rejected(
                WalkForwardOriginStatus.InsufficientHistory,
                [new ForecastDiagnostic(
                    InsufficientHistoryCode,
                    $"The retrospective window contains {copied.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)} observations; {specification.MinimumObservationCount.ToString(System.Globalization.CultureInfo.InvariantCulture)} are required.")],
                copied,
                sequence);
        }

        return new TrainingWindowResult(WalkForwardOriginStatus.Completed, copied, sequence, ImmutableArray<ForecastDiagnostic>.Empty);
    }

    private static ImmutableArray<PlannedOrigin> PlanOrigins(
        HistoricalResearchRunConfiguration configuration,
        ITradingCalendar calendar,
        CancellationToken cancellationToken)
    {
        if (!calendar.IsTradingSession(configuration.OriginStartSession)
            || !calendar.IsTradingSession(configuration.OriginEndSession))
        {
            throw new ArgumentException("Retrospective origin endpoints must be sessions in the imported calendar.", nameof(configuration));
        }

        ImmutableArray<PlannedOrigin>.Builder origins = ImmutableArray.CreateBuilder<PlannedOrigin>();
        DateOnly current = configuration.OriginStartSession;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ImmutableArray<ForecastTarget>.Builder targets = ImmutableArray.CreateBuilder<ForecastTarget>(configuration.Horizons.Length);
            foreach (ForecastHorizon horizon in configuration.Horizons)
            {
                DateOnly target = current;
                for (int step = 0; step < horizon.TradingDays; step++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    target = calendar.NextTradingSession(target);
                }

                targets.Add(new ForecastTarget(horizon, target));
            }

            origins.Add(new PlannedOrigin(current, targets.ToImmutable()));
            DateOnly next = current;
            bool withinEnd = true;
            for (int step = 0; step < configuration.OriginStrideTradingSessions; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                next = calendar.NextTradingSession(next);
                if (next > configuration.OriginEndSession)
                {
                    withinEnd = false;
                    break;
                }
            }

            if (!withinEnd)
            {
                break;
            }

            current = next;
        }

        return origins.ToImmutable();
    }

    private static ImmutableArray<HistoricalResearchDiagnostic> ToDiagnostics(params IEnumerable<ForecastDiagnostic>[] sources) =>
        sources.SelectMany(source => source)
            .Select(diagnostic => new HistoricalResearchDiagnostic(diagnostic.Code, diagnostic.Message))
            .ToImmutableArray();

    private static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or StackOverflowException or AccessViolationException or SEHException;

    private sealed record PlannedOrigin(DateOnly Session, ImmutableArray<ForecastTarget> Targets);

    private sealed record PendingRetrospectiveEvaluation(
        HistoricalResearchForecastLedgerRow Forecast,
        ForecastEvaluationDisposition Disposition);

    private sealed record TrainingWindowResult(
        WalkForwardOriginStatus Status,
        ImmutableArray<ForecastTrainingObservation> Observations,
        TrainingSessionSequence? SessionSequence,
        ImmutableArray<ForecastDiagnostic> Diagnostics)
    {
        public static TrainingWindowResult Rejected(
            WalkForwardOriginStatus status,
            ImmutableArray<ForecastDiagnostic> diagnostics,
            ImmutableArray<ForecastTrainingObservation> observations = default,
            TrainingSessionSequence? sequence = null) =>
            new(status, observations.IsDefault ? ImmutableArray<ForecastTrainingObservation>.Empty : observations, sequence, diagnostics);
    }
}
