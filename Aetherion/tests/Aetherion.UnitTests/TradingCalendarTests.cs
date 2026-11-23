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

    [Fact]
    public void HolidayRules_IncludeObservedNewYearOnPriorCrossYearDate()
    {
        Assert.Contains(new DateOnly(2021, 12, 31), UsEquityHolidayRules.GetHolidays(2021));
        Assert.Contains(new DateOnly(2023, 1, 2), UsEquityHolidayRules.GetHolidays(2023));
        Assert.False(calendar.IsTradingSession(new DateOnly(2021, 12, 31)));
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
    public void ExceptionalClosures_AreAppliedWithoutChangingHolidayRules()
    {
        DateOnly closure = new(2024, 1, 2);
        UsEquityTradingCalendar exceptionalCalendar = new("NYSE", [closure]);

        Assert.False(exceptionalCalendar.IsTradingSession(closure));
        Assert.Equal(new DateOnly(2024, 1, 3), exceptionalCalendar.NextTradingSession(new DateOnly(2023, 12, 29)));
        Assert.True(calendar.IsTradingSession(closure));
    }

    [Fact]
    public void UnsupportedExchangeAndDateFailExplicitly()
    {
        Assert.Throws<NotSupportedException>(() => new UsEquityTradingCalendar("LSE"));
        Assert.Throws<NotSupportedException>(() => calendar.IsTradingSession(new DateOnly(1899, 12, 31)));
        Assert.Throws<ArgumentException>(() => new UsEquityTradingCalendar("NYSE", [new DateOnly(2201, 1, 1)]));
    }

    [Fact]
    public void LegacyCalendarContractUsesTheSameTradingSessionSemantics()
    {
        Assert.True(calendar.IsTradingDay(new DateOnly(2024, 6, 17)));
        Assert.Equal(new DateOnly(2024, 6, 20), calendar.AdvanceTradingDays(new DateOnly(2024, 6, 18), 1));
    }
}