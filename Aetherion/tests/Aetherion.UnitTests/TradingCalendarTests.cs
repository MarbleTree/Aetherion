using Aetherion.MarketData.Calendars;

namespace Aetherion.UnitTests;

public sealed class TradingCalendarTests
{
    private readonly UsEquityTradingCalendar calendar = new("NYSE");

    [Theory]
    [InlineData(2024, 1, 1)]
    [InlineData(2024, 1, 15)]
    [InlineData(2024, 2, 19)]
    [InlineData(2024, 3, 29)]
    [InlineData(2024, 5, 27)]
    [InlineData(2024, 6, 19)]
    [InlineData(2024, 7, 4)]
    [InlineData(2024, 9, 2)]
    [InlineData(2024, 11, 28)]
    [InlineData(2024, 12, 25)]
    public void IsTradingSession_RecognizesStandard2024Holidays(int year, int month, int day)
    {
        Assert.False(calendar.IsTradingSession(new DateOnly(year, month, day)));
    }

    [Fact]
    public void IsTradingSession_RecognizesWeekendsAndOrdinaryWeekdays()
    {
        Assert.False(calendar.IsTradingSession(new DateOnly(2024, 6, 15)));
        Assert.False(calendar.IsTradingSession(new DateOnly(2024, 6, 16)));
        Assert.True(calendar.IsTradingSession(new DateOnly(2024, 6, 17)));
    }

    [Theory]
    [InlineData(2005, 2004)]
    [InlineData(2011, 2010)]
    [InlineData(2022, 2021)]
    public void HolidayRules_SaturdayNewYearDoesNotCloseThePriorFriday(int newYearYear, int priorFridayYear)
    {
        DateOnly newYear = new(newYearYear, 1, 1);
        DateOnly priorFriday = new(priorFridayYear, 12, 31);

        Assert.Equal(DayOfWeek.Saturday, newYear.DayOfWeek);
        Assert.True(calendar.IsTradingSession(priorFriday));
        Assert.DoesNotContain(priorFriday, UsEquityHolidayRules.GetHolidays(priorFridayYear));
        Assert.True(calendar.IsTradingSession(new DateOnly(newYearYear, 1, 3)));
    }

    [Theory]
    [InlineData(1984)]
    [InlineData(2006)]
    [InlineData(2017)]
    [InlineData(2023)]
    public void HolidayRules_SundayNewYearIsObservedOnMonday(int newYearYear)
    {
        DateOnly newYear = new(newYearYear, 1, 1);
        DateOnly observedMonday = new(newYearYear, 1, 2);

        Assert.Equal(DayOfWeek.Sunday, newYear.DayOfWeek);
        Assert.Contains(observedMonday, UsEquityHolidayRules.GetHolidays(newYearYear));
        Assert.False(calendar.IsTradingSession(observedMonday));
    }

    [Fact]
    public void HolidayRules_ApplyJuneteenthStartingIn2022()
    {
        Assert.DoesNotContain(new DateOnly(2021, 6, 18), UsEquityHolidayRules.GetHolidays(2021));
        Assert.Contains(new DateOnly(2022, 6, 20), UsEquityHolidayRules.GetHolidays(2022));
    }

    [Fact]
    public void TradingSessionArithmetic_SkipsWeekendAndHoliday()
    {
        DateOnly beforeJuneteenth = new(2024, 6, 18);
        Assert.Equal(new DateOnly(2024, 6, 20), calendar.NextTradingSession(beforeJuneteenth));
        Assert.Equal(new DateOnly(2024, 6, 18), calendar.PreviousTradingSession(new DateOnly(2024, 6, 20)));
        Assert.Equal(new DateOnly(2024, 6, 20), calendar.AddTradingSessions(beforeJuneteenth, 1));
        Assert.Equal(new DateOnly(2024, 6, 17), calendar.AddTradingSessions(beforeJuneteenth, -1));
        Assert.Equal(beforeJuneteenth, calendar.AddTradingSessions(beforeJuneteenth, 0));
        Assert.Equal(4, calendar.CountTradingSessions(new DateOnly(2024, 6, 14), new DateOnly(2024, 6, 20)));
    }

    [Fact]
    public void TradingSessionArithmetic_PreservesLeapDayAsTradingSession()
    {
        DateOnly beforeLeapDay = new(2024, 2, 28);
        DateOnly leapDay = new(2024, 2, 29);

        Assert.True(calendar.IsTradingSession(leapDay));
        Assert.Equal(leapDay, calendar.AddTradingSessions(beforeLeapDay, 1));
        Assert.Equal(new DateOnly(2024, 3, 1), calendar.AddTradingSessions(beforeLeapDay, 2));
    }

    [Fact]
    public void ExceptionalClosures_AreAppliedWithoutChangingHolidayRules()
    {
        DateOnly closure = new(2024, 1, 2);
        UsEquityTradingCalendar exceptionalCalendar = new("NYSE", [closure]);

        Assert.False(exceptionalCalendar.IsTradingSession(closure));
        Assert.Equal(new DateOnly(2024, 1, 3), exceptionalCalendar.NextTradingSession(new DateOnly(2023, 12, 29)));
        Assert.True(calendar.IsTradingSession(closure));
    }

    [Fact]
    public void ExceptionalClosures_RecognizeJanuaryNinth2025EquityMarketClosure()
    {
        DateOnly closure = new(2025, 1, 9);
        UsEquityTradingCalendar exceptionalCalendar = new("NYSEARCA", [closure]);

        Assert.False(exceptionalCalendar.IsTradingSession(closure));
        Assert.Equal(new DateOnly(2025, 1, 10), exceptionalCalendar.NextTradingSession(new DateOnly(2025, 1, 8)));
        Assert.True(exceptionalCalendar.IsTradingSession(new DateOnly(2025, 1, 8)));
        Assert.True(exceptionalCalendar.IsTradingSession(new DateOnly(2025, 1, 10)));
    }

    [Fact]
    public void UnsupportedExchangeAndDateFailExplicitly()
    {
        Assert.Throws<NotSupportedException>(() => new UsEquityTradingCalendar("LSE"));
        Assert.Throws<NotSupportedException>(() => calendar.IsTradingSession(new DateOnly(1970, 12, 31)));
        Assert.Throws<ArgumentOutOfRangeException>(() => UsEquityHolidayRules.GetHolidays(1970));
        Assert.Throws<ArgumentException>(() => new UsEquityTradingCalendar("NYSE", [new DateOnly(1970, 12, 31)]));
        Assert.Throws<ArgumentException>(() => new UsEquityTradingCalendar("NYSE", [new DateOnly(2201, 1, 1)]));
    }

    [Fact]
    public void LegacyCalendarContractUsesTheSameTradingSessionSemantics()
    {
        Assert.True(calendar.IsTradingDay(new DateOnly(2024, 6, 17)));
        Assert.Equal(new DateOnly(2024, 6, 20), calendar.AdvanceTradingDays(new DateOnly(2024, 6, 18), 1));
    }
}