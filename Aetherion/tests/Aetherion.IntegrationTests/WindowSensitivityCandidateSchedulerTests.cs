using System.Collections.Immutable;
using Aetherion.Application.Research.Historical;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.IntegrationTests;

public sealed class WindowSensitivityCandidateSchedulerTests
{
    [Fact]
    public void Resolve_UsesRegularStrideAndAddsTerminalOriginOnceInDateOrder()
    {
        DateOnly start = new(2024, 1, 2);
        FakeCalendar calendar = new(start, start.AddDays(10), [start.AddDays(2)]);
        WindowSensitivityOriginScheduleRequest schedule = new(start, start.AddDays(8), 3, start.AddDays(7), true);

        ImmutableArray<WindowSensitivityScheduledOrigin> origins = WindowSensitivityCandidateScheduler.Resolve(
            calendar,
            schedule,
            new WindowSensitivityResourcePolicy());

        Assert.Equal(new[] { start, start.AddDays(4), start.AddDays(7) }, origins.Select(origin => origin.SessionDate));
        Assert.Equal(Enumerable.Range(0, 3), origins.Select(origin => origin.ScheduleOrdinal));
    }

    [Fact]
    public void Resolve_DoesNotDuplicateTerminalAlreadySelectedByStride()
    {
        DateOnly start = new(2024, 1, 2);
        FakeCalendar calendar = new(start, start.AddDays(8), []);
        WindowSensitivityOriginScheduleRequest schedule = new(start, start.AddDays(3), 3, start.AddDays(3), true);

        ImmutableArray<WindowSensitivityScheduledOrigin> origins = WindowSensitivityCandidateScheduler.Resolve(
            calendar,
            schedule,
            new WindowSensitivityResourcePolicy());

        Assert.Equal(new[] { start, start.AddDays(3) }, origins.Select(origin => origin.SessionDate));
        Assert.Equal(2, origins.Length);
    }

    [Fact]
    public void Resolve_UsesSourceHistoryBoundaryAndReturnsEmptyWhenRangeHasNoSessions()
    {
        DateOnly start = new(2024, 1, 2);
        FakeCalendar calendar = new(start, start.AddDays(8), [start, start.AddDays(1), start.AddDays(2)]);
        WindowSensitivityOriginScheduleRequest empty = new(start, start.AddDays(2), 1, start.AddDays(2), true);
        WindowSensitivityOriginScheduleRequest bounded = new(start, start.AddDays(8), 1, start.AddDays(5), true);

        Assert.Empty(WindowSensitivityCandidateScheduler.Resolve(calendar, empty, new WindowSensitivityResourcePolicy()));
        ImmutableArray<WindowSensitivityScheduledOrigin> origins = WindowSensitivityCandidateScheduler.Resolve(
            calendar,
            bounded,
            new WindowSensitivityResourcePolicy());

        Assert.Equal(new[] { start.AddDays(3), start.AddDays(4), start.AddDays(5) }, origins.Select(origin => origin.SessionDate));
    }

    [Fact]
    public void Resolve_LongHistoryProtocolHasTwentyThreeCandidatesAndExpectedNominalGateSplit()
    {
        DateOnly sessionZero = new(2022, 1, 3);
        DateOnly start = sessionZero.AddDays(62);
        DateOnly end = sessionZero.AddDays(511);
        FakeCalendar calendar = new(sessionZero, end, []);
        WindowSensitivityOriginScheduleRequest schedule = new(start, end, 21, end, true);

        ImmutableArray<WindowSensitivityScheduledOrigin> origins = WindowSensitivityCandidateScheduler.Resolve(
            calendar,
            schedule,
            new WindowSensitivityResourcePolicy());

        Assert.Equal(23, origins.Length);
        Assert.Equal(10, origins.Count(origin => origin.SessionDate < sessionZero.AddDays(256)));
        Assert.Equal(13, origins.Count(origin => origin.SessionDate >= sessionZero.AddDays(256)));
        Assert.Equal(sessionZero.AddDays(62), origins[0].SessionDate);
        Assert.Equal(sessionZero.AddDays(503), origins[^2].SessionDate);
        Assert.Equal(sessionZero.AddDays(511), origins[^1].SessionDate);
        Assert.Equal(Enumerable.Range(0, 23), origins.Select(origin => origin.ScheduleOrdinal));
    }

    [Fact]
    public void Resolve_RejectsStructuralCandidateOverflowBeforeReturningSchedule()
    {
        DateOnly start = new(2024, 1, 2);
        FakeCalendar calendar = new(start, start.AddDays(20), []);
        WindowSensitivityOriginScheduleRequest schedule = new(start, start.AddDays(10), 1, start.AddDays(10), false);
        WindowSensitivityResourcePolicy resources = new(maximumCandidateOrigins: 2, maximumConfigurationRecords: 32);

        WindowSensitivityResourceLimitException failure = Assert.Throws<WindowSensitivityResourceLimitException>(
            () => WindowSensitivityCandidateScheduler.Resolve(calendar, schedule, resources));

        Assert.Equal("candidate_origin_limit", failure.Code);
    }

    private sealed class FakeCalendar(DateOnly first, DateOnly last, IReadOnlyCollection<DateOnly> excluded) : ITradingCalendar
    {
        public DateOnly FirstSupportedTradingSession => first;
        public DateOnly LastSupportedTradingSession => last;
        public bool IsTradingSession(DateOnly date) => date >= first && date <= last && !excluded.Contains(date);
        public DateOnly NextTradingSession(DateOnly date) => Find(date, 1);
        public DateOnly PreviousTradingSession(DateOnly date) => Find(date, -1);
        public DateOnly AddTradingSessions(DateOnly date, int count)
        {
            DateOnly result = date;
            int direction = Math.Sign(count);
            for (int step = 0; step < Math.Abs(count); step++) result = Find(result, direction);
            return result;
        }
        public int CountTradingSessions(DateOnly start, DateOnly end)
        {
            int count = 0;
            for (DateOnly date = start; date <= end; date = date.AddDays(1)) if (IsTradingSession(date)) count++;
            return count;
        }
        private DateOnly Find(DateOnly date, int direction)
        {
            DateOnly result = date;
            do { result = result.AddDays(direction); } while (!IsTradingSession(result));
            return result;
        }
    }
}
