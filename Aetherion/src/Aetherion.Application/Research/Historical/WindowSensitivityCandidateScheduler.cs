using System.Collections.Immutable;
using Aetherion.MarketData.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research.Historical;

public static class WindowSensitivityCandidateScheduler
{
    public static ImmutableArray<WindowSensitivityScheduledOrigin> Resolve(
        ITradingCalendar calendar,
        WindowSensitivityOriginScheduleRequest schedule,
        WindowSensitivityResourcePolicy effectivePolicy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(effectivePolicy);
        cancellationToken.ThrowIfCancellationRequested();
        DateOnly finalDate = schedule.EndDateInclusive < schedule.SourceHistoryEndInclusive
            ? schedule.EndDateInclusive
            : schedule.SourceHistoryEndInclusive;
        if (finalDate < schedule.StartDateInclusive) return [];

        long traversalDays = checked((long)finalDate.DayNumber - schedule.StartDateInclusive.DayNumber + 1);
        if (traversalDays > effectivePolicy.MaximumCalendarDateTraversal)
        {
            throw new WindowSensitivityResourceLimitException("calendar_date_traversal_limit");
        }

        ImmutableArray<DateOnly>.Builder selected = ImmutableArray.CreateBuilder<DateOnly>();
        DateOnly? terminalSession = null;
        int scheduledOrdinal = 0;
        for (int dayOffset = 0; dayOffset < traversalDays; dayOffset++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateOnly date = schedule.StartDateInclusive.AddDays(dayOffset);
            if (!calendar.IsTradingSession(date)) continue;
            scheduledOrdinal = checked(scheduledOrdinal + 1);
            if (scheduledOrdinal > effectivePolicy.MaximumScheduledSessions)
            {
                throw new WindowSensitivityResourceLimitException("scheduled_session_limit");
            }

            terminalSession = date;
            if ((scheduledOrdinal - 1) % schedule.ScheduledSessionStride != 0) continue;
            AddCandidate(selected, date, effectivePolicy);
        }

        if (schedule.IncludeTerminalScheduledOrigin && terminalSession.HasValue
            && !selected.Contains(terminalSession.Value))
        {
            AddCandidate(selected, terminalSession.Value, effectivePolicy);
        }

        ImmutableArray<DateOnly> ordered = selected.ToImmutable().Sort();
        ImmutableArray<WindowSensitivityScheduledOrigin>.Builder resolved = ImmutableArray.CreateBuilder<WindowSensitivityScheduledOrigin>(ordered.Length);
        for (int index = 0; index < ordered.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            resolved.Add(new WindowSensitivityScheduledOrigin(index, ordered[index]));
        }
        return resolved.ToImmutable();
    }

    private static void AddCandidate(
        ImmutableArray<DateOnly>.Builder selected,
        DateOnly date,
        WindowSensitivityResourcePolicy policy)
    {
        long proposedCount = checked((long)selected.Count + 1);
        if (proposedCount > policy.MaximumCandidateOrigins)
        {
            throw new WindowSensitivityResourceLimitException("candidate_origin_limit");
        }
        if (checked(proposedCount * WindowSensitivityConfiguration.FixedMatrix.Length) > policy.MaximumConfigurationRecords)
        {
            throw new WindowSensitivityResourceLimitException("configuration_record_limit");
        }
        selected.Add(date);
    }
}

public sealed class WindowSensitivityResourceLimitException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
