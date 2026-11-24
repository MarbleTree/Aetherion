using System.Collections.Immutable;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.Research.Models;

public sealed class HistoricalDriftForecastModel : IForecastModel
{
    private const string InsufficientHistoryCode = "baseline.drift.insufficient_history";
    private const string MissingSessionSequenceCode = "baseline.drift.session_sequence_required";
    private const string NonContiguousHistoryCode = "baseline.drift.non_contiguous_sessions";
    private const string ReturnCalculationFailureCode = "baseline.drift.return_calculation_overflow";
    private const string InvalidGrowthFactorCode = "baseline.drift.nonpositive_growth_factor";
    private const string CompoundingFailureCode = "baseline.drift.compounding_overflow";
    private const string NonpositivePredictionCode = "baseline.drift.nonpositive_prediction";

    public ForecastModelIdentity Identity { get; } = new("baseline.drift", "1.0");

    public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureEmptyConfiguration(request.ModelConfiguration);

        if (request.TrainingObservations.Length < 2)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InsufficientHistory,
                InsufficientHistoryCode,
                "Historical drift requires at least two adjusted-close observations.",
                cancellationToken));
        }

        TrainingSessionSequence? sessionSequence = request.TrainingSessionSequence;
        if (sessionSequence is null)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InvalidInput,
                MissingSessionSequenceCode,
                "Historical drift requires a calendar-validated training-session sequence.",
                cancellationToken));
        }

        if (!sessionSequence.MatchesObservations(request.TrainingObservations, cancellationToken))
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.InvalidInput,
                NonContiguousHistoryCode,
                "Training observations omit one or more expected trading sessions.",
                cancellationToken));
        }

        decimal totalReturn = 0m;
        try
        {
            for (int index = 1; index < request.TrainingObservations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                decimal previousPrice = GetAdjustedClose(request.TrainingObservations[index - 1]);
                decimal currentPrice = GetAdjustedClose(request.TrainingObservations[index]);
                decimal oneSessionReturn = checked((currentPrice / previousPrice) - 1m);
                totalReturn = checked(totalReturn + oneSessionReturn);
            }
        }
        catch (OverflowException)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.NumericalFailure,
                ReturnCalculationFailureCode,
                "Decimal overflow occurred while estimating historical one-session returns.",
                cancellationToken));
        }

        decimal meanReturn;
        decimal growthFactor;
        try
        {
            meanReturn = checked(totalReturn / (request.TrainingObservations.Length - 1));
            growthFactor = checked(1m + meanReturn);
        }
        catch (OverflowException)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.NumericalFailure,
                ReturnCalculationFailureCode,
                "Decimal overflow occurred while calculating mean historical drift.",
                cancellationToken));
        }

        if (growthFactor <= 0m)
        {
            return Task.FromResult(CreateFailureResult(
                request,
                ForecastStatus.NumericalFailure,
                InvalidGrowthFactorCode,
                "The estimated drift produces a nonpositive compounding factor.",
                cancellationToken));
        }

        decimal originAdjustedClose = GetAdjustedClose(request.TrainingObservations[^1]);
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(request.Targets.Length);
        foreach (ForecastTarget target in request.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            decimal factor = 1m;
            bool positiveFactor = true;
            try
            {
                for (int session = 0; session < target.Horizon.TradingDays; session++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    factor = checked(factor * growthFactor);
                    if (factor <= 0m)
                    {
                        positiveFactor = false;
                        break;
                    }
                }

                if (!positiveFactor)
                {
                    forecasts.Add(CreateFailure(
                        target,
                        ForecastStatus.NumericalFailure,
                        NonpositivePredictionCode,
                        "Compounding produced a nonpositive forecast factor."));
                    continue;
                }

                decimal prediction = checked(originAdjustedClose * factor);
                forecasts.Add(prediction > 0m
                    ? new ForecastHorizonResult(target.Horizon, target.TargetSession, ForecastStatus.Success, prediction)
                    : CreateFailure(
                        target,
                        ForecastStatus.NumericalFailure,
                        NonpositivePredictionCode,
                        "Compounding produced a nonpositive adjusted-close prediction."));
            }
            catch (OverflowException)
            {
                forecasts.Add(CreateFailure(
                    target,
                    ForecastStatus.NumericalFailure,
                    CompoundingFailureCode,
                    "Decimal overflow occurred while compounding the historical drift forecast."));
            }
        }

        ForecastModelResult result = CreateResult(request, forecasts.ToImmutable());
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(result);
    }

    private ForecastModelResult CreateFailureResult(
        ForecastModelRequest request,
        ForecastStatus status,
        string code,
        string message,
        CancellationToken cancellationToken)
    {
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(request.Targets.Length);
        foreach (ForecastTarget target in request.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            forecasts.Add(CreateFailure(target, status, code, message));
        }

        return CreateResult(request, forecasts.ToImmutable());
    }

    private ForecastModelResult CreateResult(ForecastModelRequest request, ImmutableArray<ForecastHorizonResult> forecasts)
    {
        ForecastModelResult result = new(
            Identity,
            request.Instrument,
            request.OriginSession,
            request.OriginInformationCutoffUtc,
            forecasts);
        result.ValidateFor(request, Identity);
        return result;
    }

    private static ForecastHorizonResult CreateFailure(ForecastTarget target, ForecastStatus status, string code, string message)
    {
        return new ForecastHorizonResult(
            target.Horizon,
            target.TargetSession,
            status,
            diagnostics: [new ForecastDiagnostic(code, message)]);
    }

    private static decimal GetAdjustedClose(ForecastTrainingObservation observation)
    {
        return observation.Bar.AdjustedClose
            ?? throw new InvalidOperationException("A validated training observation has no adjusted close.");
    }

    private static void EnsureEmptyConfiguration(CanonicalJsonConfiguration configuration)
    {
        if (!string.Equals(configuration.CanonicalJson, CanonicalJsonConfiguration.Empty.CanonicalJson, StringComparison.Ordinal))
        {
            throw new ArgumentException("The historical drift baseline does not support model configuration parameters.", nameof(configuration));
        }
    }
}
