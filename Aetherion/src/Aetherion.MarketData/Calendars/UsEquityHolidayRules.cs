using System.Collections.Immutable;

namespace Aetherion.MarketData.Calendars;

public static class UsEquityHolidayRules
{
    public const int MinimumSupportedYear = 1971;
    public const int MaximumSupportedYear = 2200;

    public static ImmutableArray<DateOnly> GetHolidays(int year)
    {
        if (year is < MinimumSupportedYear or > MaximumSupportedYear)
        {
            throw new ArgumentOutOfRangeException(
                nameof(year),
                year,
                $"Supported calendar years are {MinimumSupportedYear} through {MaximumSupportedYear}.");
        }

        HashSet<DateOnly> holidays = [];
        for (int holidayYear = year - 1; holidayYear <= year + 1; holidayYear++)
        {
            AddObservedNewYear(holidays, new DateOnly(holidayYear, 1, 1));
            if (holidayYear >= 1998)
            {
                holidays.Add(NthWeekdayOfMonth(holidayYear, 1, DayOfWeek.Monday, 3));
            }

            holidays.Add(NthWeekdayOfMonth(holidayYear, 2, DayOfWeek.Monday, 3));
            holidays.Add(EasterSunday(holidayYear).AddDays(-2));
            holidays.Add(LastWeekdayOfMonth(holidayYear, 5, DayOfWeek.Monday));
            if (holidayYear >= 2022)
            {
                AddObservedHoliday(holidays, new DateOnly(holidayYear, 6, 19));
            }

            AddObservedHoliday(holidays, new DateOnly(holidayYear, 7, 4));
            holidays.Add(NthWeekdayOfMonth(holidayYear, 9, DayOfWeek.Monday, 1));
            holidays.Add(NthWeekdayOfMonth(holidayYear, 11, DayOfWeek.Thursday, 4));
            AddObservedHoliday(holidays, new DateOnly(holidayYear, 12, 25));
        }

        return holidays
            .Where(date => date.Year == year)
            .Order()
            .ToImmutableArray();
    }

    private static void AddObservedHoliday(HashSet<DateOnly> holidays, DateOnly actualDate)
    {
        DateOnly observedDate = actualDate.DayOfWeek switch
        {
            DayOfWeek.Saturday => actualDate.AddDays(-1),
            DayOfWeek.Sunday => actualDate.AddDays(1),
            _ => actualDate
        };
        holidays.Add(observedDate);
    }

    private static void AddObservedNewYear(HashSet<DateOnly> holidays, DateOnly actualDate)
    {
        if (actualDate.DayOfWeek == DayOfWeek.Sunday)
        {
            holidays.Add(actualDate.AddDays(1));
        }
        else if (actualDate.DayOfWeek != DayOfWeek.Saturday)
        {
            holidays.Add(actualDate);
        }
    }

    private static DateOnly NthWeekdayOfMonth(int year, int month, DayOfWeek weekday, int occurrence)
    {
        DateOnly firstDay = new(year, month, 1);
        int offset = ((int)weekday - (int)firstDay.DayOfWeek + 7) % 7;
        return firstDay.AddDays(offset + ((occurrence - 1) * 7));
    }

    private static DateOnly LastWeekdayOfMonth(int year, int month, DayOfWeek weekday)
    {
        DateOnly lastDay = new(year, month, DateTime.DaysInMonth(year, month));
        int offset = ((int)lastDay.DayOfWeek - (int)weekday + 7) % 7;
        return lastDay.AddDays(-offset);
    }

    private static DateOnly EasterSunday(int year)
    {
        int a = year % 19;
        int b = year / 100;
        int c = year % 100;
        int d = b / 4;
        int e = b % 4;
        int f = (b + 8) / 25;
        int g = (b - f + 1) / 3;
        int h = ((19 * a) + b - d - g + 15) % 30;
        int i = c / 4;
        int k = c % 4;
        int l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        int m = (a + (11 * h) + (22 * l)) / 451;
        int month = (h + l - (7 * m) + 114) / 31;
        int day = ((h + l - (7 * m) + 114) % 31) + 1;
        return new DateOnly(year, month, day);
    }
}