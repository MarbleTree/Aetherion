namespace Aetherion.Domain.Research;

public readonly record struct ForecastHorizon
{
    public ForecastHorizon(int tradingDays)
    {
        if (tradingDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tradingDays), tradingDays, "Forecast horizon must be at least one trading day.");
        }

        TradingDays = tradingDays;
    }

    public int TradingDays { get; }

    public override string ToString() => $"{TradingDays}D";
}