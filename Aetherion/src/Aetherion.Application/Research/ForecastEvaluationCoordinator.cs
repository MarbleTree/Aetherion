using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Evaluation;

namespace Aetherion.Application.Research;

public sealed class ForecastEvaluationCoordinator
{
    private const string OutcomeMissingCode = "evaluation.outcome.missing";
    private const string OutcomeNotYetAvailableCode = "evaluation.outcome.not_yet_available";
    private const string OutcomeAvailabilityUnknownCode = "evaluation.outcome.availability_unknown";
    private const string OutcomeAdjustedCloseInvalidCode = "evaluation.outcome.adjusted_close_invalid";
    private const string OutcomeAdjustmentIncompatibleCode = "evaluation.outcome.adjustment_policy_incompatible";
    private const string TargetOutsideWindowCode = "evaluation.target.outside_window";

    private readonly ForecastEvaluationCalculator calculator;

    public ForecastEvaluationCoordinator()
        : this(new ForecastEvaluationCalculator())
    {
    }

    public ForecastEvaluationCoordinator(ForecastEvaluationCalculator calculator)
    {
        ArgumentNullException.ThrowIfNull(calculator);
        this.calculator = calculator;
    }

    public Task<ForecastEvaluationResult> EvaluateAsync(
        ForecastEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        WalkForwardResult walkForwardResult = request.WalkForwardResult;
        Dictionary<DateOnly, MarketBar> barsBySession = request.OutcomeSnapshot.Bars.ToDictionary(bar => bar.SessionDate);
        Dictionary<ForecastModelIdentity, CanonicalJsonConfiguration> configurationsByModel = walkForwardResult.ModelConfigurations
            .ToDictionary(configuration => configuration.ModelIdentity, configuration => configuration.Configuration);
        ImmutableArray<ForecastEvaluationInput>.Builder inputs = ImmutableArray.CreateBuilder<ForecastEvaluationInput>(
            checked(walkForwardResult.Origins.Length
                * walkForwardResult.ModelIdentities.Length
                * walkForwardResult.Specification.ForecastHorizons.Length));

        foreach (WalkForwardOriginResult origin in walkForwardResult.Origins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (WalkForwardModelResult model in origin.ModelResults)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!configurationsByModel.TryGetValue(model.ModelIdentity, out CanonicalJsonConfiguration? modelConfiguration))
                {
                    throw new InvalidOperationException("Completed walk-forward result is missing a model configuration.");
                }

                foreach (ForecastHorizonResult forecast in model.Forecasts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ForecastEvaluationIdentity identity = new(
                        walkForwardResult.Instrument.InstrumentId,
                        model.ModelIdentity,
                        modelConfiguration,
                        origin.OriginSession,
                        origin.InformationCutoffUtc,
                        forecast.TargetSession,
                        forecast.Horizon.TradingDays);
                    ForecastEvaluationDisposition disposition = IsWithinWindow(
                        forecast.TargetSession,
                        request.ForecastEvaluationSpecification)
                        ? ForecastEvaluationDisposition.IncludedInEvaluationWindow
                        : ForecastEvaluationDisposition.ExcludedFromEvaluationWindow;
                    ImmutableArray<ForecastEvaluationDiagnostic>.Builder diagnostics = ImmutableArray.CreateBuilder<ForecastEvaluationDiagnostic>();
                    diagnostics.AddRange(origin.Diagnostics.Select(ToEvaluationDiagnostic));
                    diagnostics.AddRange(model.Diagnostics.Select(ToEvaluationDiagnostic));
                    diagnostics.AddRange(forecast.Diagnostics.Select(ToEvaluationDiagnostic));
                    if (disposition == ForecastEvaluationDisposition.ExcludedFromEvaluationWindow)
                    {
                        diagnostics.Add(new ForecastEvaluationDiagnostic(
                            TargetOutsideWindowCode,
                            "Forecast target session is outside the inclusive evaluation target window."));
                    }

                    (ForecastOutcomeStatus outcomeStatus, decimal? observedAdjustedClose, DateTimeOffset? availableAtUtc, ForecastEvaluationDiagnostic? outcomeDiagnostic) =
                        ResolveOutcome(request, forecast.TargetSession, barsBySession);
                    if (outcomeDiagnostic is not null)
                    {
                        diagnostics.Add(outcomeDiagnostic);
                    }

                    inputs.Add(new ForecastEvaluationInput(
                        identity,
                        forecast.Status,
                        forecast.PredictedAdjustedClose,
                        origin.OriginAdjustedClose,
                        outcomeStatus,
                        observedAdjustedClose,
                        availableAtUtc,
                        disposition,
                        diagnostics.ToImmutable()));
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        ForecastEvaluationCalculationResult calculation = calculator.Calculate(
            request.ForecastEvaluationSpecification,
            inputs.ToImmutable(),
            request.EvaluationAsOfUtc,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new ForecastEvaluationResult(request, calculation));
    }

    private static (ForecastOutcomeStatus Status, decimal? AdjustedClose, DateTimeOffset? AvailableAtUtc, ForecastEvaluationDiagnostic? Diagnostic) ResolveOutcome(
        ForecastEvaluationRequest request,
        DateOnly targetSession,
        IReadOnlyDictionary<DateOnly, MarketBar> barsBySession)
    {
        if (!barsBySession.TryGetValue(targetSession, out MarketBar? bar))
        {
            return (
                ForecastOutcomeStatus.Missing,
                null,
                null,
                new ForecastEvaluationDiagnostic(OutcomeMissingCode, "Target session is absent from the supplied outcome snapshot."));
        }

        if (bar.AdjustmentPolicy != request.WalkForwardResult.AdjustmentPolicy)
        {
            return (
                ForecastOutcomeStatus.IncompatibleAdjustmentPolicy,
                null,
                null,
                new ForecastEvaluationDiagnostic(OutcomeAdjustmentIncompatibleCode, "Target bar uses an adjustment policy incompatible with the forecasting snapshot."));
        }

        MarketDataProvenance effectiveProvenance = bar.Provenance ?? request.OutcomeSnapshot.Provenance;
        DateTimeOffset? availableAtUtc = effectiveProvenance.DataAvailableAtUtc;
        if (!availableAtUtc.HasValue)
        {
            return (
                ForecastOutcomeStatus.AvailabilityUnknown,
                null,
                null,
                new ForecastEvaluationDiagnostic(OutcomeAvailabilityUnknownCode, "Effective outcome availability timestamp is unknown."));
        }

        if (availableAtUtc.Value > request.EvaluationAsOfUtc)
        {
            return (
                ForecastOutcomeStatus.NotYetAvailable,
                null,
                availableAtUtc,
                new ForecastEvaluationDiagnostic(OutcomeNotYetAvailableCode, "Outcome availability is later than the evaluation-as-of timestamp."));
        }

        if (!bar.AdjustedClose.HasValue || bar.AdjustedClose.Value <= 0)
        {
            return (
                ForecastOutcomeStatus.InvalidAdjustedClose,
                null,
                availableAtUtc,
                new ForecastEvaluationDiagnostic(OutcomeAdjustedCloseInvalidCode, "Outcome does not contain a valid positive adjusted close."));
        }

        return (ForecastOutcomeStatus.Available, bar.AdjustedClose.Value, availableAtUtc, null);
    }

    private static ForecastEvaluationDiagnostic ToEvaluationDiagnostic(ForecastDiagnostic diagnostic) =>
        new(diagnostic.Code, diagnostic.Message);

    private static bool IsWithinWindow(DateOnly targetSession, ForecastEvaluationSpecification specification) =>
        targetSession >= specification.TargetWindowStartSession
        && targetSession <= specification.TargetWindowEndSession;
}