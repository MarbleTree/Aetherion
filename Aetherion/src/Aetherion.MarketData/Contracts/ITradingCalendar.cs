namespace Aetherion.MarketData.Contracts;

public interface ITradingCalendar
{
    bool IsTradingSession(DateOnly date);

    DateOnly NextTradingSession(DateOnly date);

    DateOnly PreviousTradingSession(DateOnly date);

    DateOnly AddTradingSessions(DateOnly date, int count);

    int CountTradingSessions(DateOnly start, DateOnly end);
}