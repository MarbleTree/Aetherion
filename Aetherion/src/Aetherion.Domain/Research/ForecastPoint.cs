namespace Aetherion.Domain.Research;

public sealed record ForecastPoint
{
    public ForecastPoint(DateOnly originDate, ForecastHorizon horizon, decimal predictedAdjustedClose)
    {
        if (predictedAdjustedClose <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(predictedAdjustedClose), predictedAdjustedClose, "Predicted adjusted close must be greater than zero.");
        }

        OriginDate = originDate;
        Horizon = horizon;
        PredictedAdjustedClose = predictedAdjustedClose;
    }

    public DateOnly OriginDate { get; }

    public ForecastHorizon Horizon { get; }

    public decimal PredictedAdjustedClose { get; }
}