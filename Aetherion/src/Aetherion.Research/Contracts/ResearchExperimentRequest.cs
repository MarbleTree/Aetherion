using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;

namespace Aetherion.Research.Contracts;

public sealed record ResearchExperimentRequest
{
    public ResearchExperimentRequest(
        string experimentName,
        Instrument instrument,
        IReadOnlyList<MarketBar> trainingBars,
        IReadOnlyList<ForecastHorizon> horizons)
    {
        if (string.IsNullOrWhiteSpace(experimentName))
        {
            throw new ArgumentException("Experiment name is required.", nameof(experimentName));
        }

        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(trainingBars);
        ArgumentNullException.ThrowIfNull(horizons);

        MarketBar[] copiedTrainingBars = trainingBars.ToArray();
        if (copiedTrainingBars.Length == 0)
        {
            throw new ArgumentException("At least one training bar is required.", nameof(trainingBars));
        }

        DateOnly? previousSessionDate = null;
        foreach (MarketBar? bar in copiedTrainingBars)
        {
            ArgumentNullException.ThrowIfNull(bar);
            if (!instrument.Equals(bar.Instrument))
            {
                throw new ArgumentException("Every training bar must belong to the requested instrument identity.", nameof(trainingBars));
            }

            if (previousSessionDate.HasValue && bar.SessionDate <= previousSessionDate.Value)
            {
                throw new ArgumentException("Training bars must have strictly increasing, unique session dates.", nameof(trainingBars));
            }

            previousSessionDate = bar.SessionDate;
        }

        ForecastHorizon[] copiedHorizons = horizons.ToArray();
        if (copiedHorizons.Length == 0)
        {
            throw new ArgumentException("At least one forecast horizon is required.", nameof(horizons));
        }

        if (copiedHorizons.Any(horizon => horizon.TradingDays <= 0))
        {
            throw new ArgumentException("Forecast horizons must be valid positive trading-day counts.", nameof(horizons));
        }

        ExperimentName = experimentName.Trim();
        Instrument = instrument;
        TrainingBars = Array.AsReadOnly(copiedTrainingBars);
        Horizons = Array.AsReadOnly(copiedHorizons);
    }

    public string ExperimentName { get; }

    public Instrument Instrument { get; }

    public IReadOnlyList<MarketBar> TrainingBars { get; }

    public IReadOnlyList<ForecastHorizon> Horizons { get; }
}