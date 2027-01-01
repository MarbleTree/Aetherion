using System.Collections.Immutable;
using Aetherion.MarketData.Contracts;

namespace Aetherion.MarketData.Calendars;

public sealed class UsEquityTradingCalendar : ITradingCalendar, IMarketCalendar
{
    private static readonly ImmutableHashSet<string> SupportedExchanges = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ARCX",
        "NASDAQ",
        "NYSE",
        "NYSEARCA",
        "XNYS",
        "XNAS");

    private readonly ImmutableHashSet<DateOnly> exceptionalClosures;

    public UsEquityTradingCalendar(string exchange, IEnumerable<DateOnly>? exceptionalClosures = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exchange);
        string normalizedExchange = exchange.Trim().ToUpperInvariant();
        if (!SupportedExchanges.Contains(normalizedExchange))
        {
            throw new NotSupportedException($"The US equity calendar does not support exchange '{exchange}'.");
        }

        this.exceptionalClosures = (exceptionalClosures ?? []).ToImmutableHashSet();
        if (this.exceptionalClosures.Any(date =>
            date == default
            || date.Year is < UsEquityHolidayRules.MinimumSupportedYear or > UsEquityHolidayRules.MaximumSupportedYear))
        {
            throw new ArgumentException(
                $"Exceptional closure dates must be within {UsEquityHolidayRules.MinimumSupportedYear} through {UsEquityHolidayRules.MaximumSupportedYear}.",
                nameof(exceptionalClosures));
        }

        Exchange = normalizedExchange;
        FirstSupportedTradingSession = FindSupportedSession(
            new DateOnly(UsEquityHolidayRules.MinimumSupportedYear, 1, 1),
            1);
        LastSupportedTradingSession = FindSupportedSession(
            new DateOnly(UsEquityHolidayRules.MaximumSupportedYear, 12, 31),
            -1);
    }

    public string Exchange { get; }

    public ImmutableHashSet<DateOnly> ExceptionalClosures => exceptionalClosures;

    public DateOnly FirstSupportedTradingSession { get; }

    public DateOnly LastSupportedTradingSession { get; }

    public bool IsTradingSession(DateOnly date)
    {
        EnsureSupported(date);
        return date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday
            && !UsEquityHolidayRules.GetHolidays(date.Year).Contains(date)
            && !exceptionalClosures.Contains(date);
    }

    public bool IsTradingDay(DateOnly sessionDate) => IsTradingSession(sessionDate);

    public DateOnly NextTradingSession(DateOnly date) => FindSession(date, 1);

    public DateOnly PreviousTradingSession(DateOnly date) => FindSession(date, -1);

    public DateOnly AddTradingSessions(DateOnly date, int count)
    {
        EnsureSupported(date);
        if (count == 0)
        {
            return date;
        }

        long remaining = Math.Abs((long)count);
        int direction = Math.Sign(count);
        DateOnly current = date;
        while (remaining > 0)
        {
            current = FindSession(current, direction);
            remaining--;
        }

        return current;
    }

    public DateOnly AdvanceTradingDays(DateOnly fromSessionDate, int tradingDays) =>
        AddTradingSessions(fromSessionDate, tradingDays);

    public int CountTradingSessions(DateOnly start, DateOnly end)
    {
        EnsureSupported(start);
        EnsureSupported(end);
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "End date must be on or after start date.");
        }

        int count = 0;
        for (DateOnly date = start; date <= end; date = date.AddDays(1))
        {
            if (IsTradingSession(date))
            {
                count++;
            }
        }

        return count;
    }

    private static void EnsureSupported(DateOnly date)
    {
        if (date == default
            || date.Year is < UsEquityHolidayRules.MinimumSupportedYear or > UsEquityHolidayRules.MaximumSupportedYear)
        {
            throw new NotSupportedException(
                $"The US equity calendar supports dates from {UsEquityHolidayRules.MinimumSupportedYear} through {UsEquityHolidayRules.MaximumSupportedYear}.");
        }
    }

    private DateOnly FindSession(DateOnly date, int direction)
    {
        EnsureSupported(date);
        DateOnly candidate = date;
        do
        {
            candidate = candidate.AddDays(direction);
            EnsureSupported(candidate);
        }
        while (!IsTradingSession(candidate));

        return candidate;
    }

    private DateOnly FindSupportedSession(DateOnly date, int direction)
    {
        DateOnly candidate = date;
        while (!IsTradingSession(candidate))
        {
            candidate = candidate.AddDays(direction);
        }

        return candidate;
    }
}