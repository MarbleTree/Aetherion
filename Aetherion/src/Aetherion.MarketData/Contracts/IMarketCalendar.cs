namespace Aetherion.MarketData.Contracts;

public interface IMarketCalendar
{
    bool IsTradingDay(DateOnly sessionDate);

    DateOnly AdvanceTradingDays(DateOnly fromSessionDate, int tradingDays);
}