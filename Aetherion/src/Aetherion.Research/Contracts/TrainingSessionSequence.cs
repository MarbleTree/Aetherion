using System.Collections.Immutable;

namespace Aetherion.Research.Contracts;

public sealed record TrainingSessionSequence
{
    public TrainingSessionSequence(
        string calendarIdentifier,
        string calendarVersion,
        IEnumerable<DateOnly> expectedTrainingSessions)
    {
        CalendarIdentifier = NormalizeIdentifier(calendarIdentifier, nameof(calendarIdentifier));
        CalendarVersion = NormalizeIdentifier(calendarVersion, nameof(calendarVersion));
        ArgumentNullException.ThrowIfNull(expectedTrainingSessions);

        ImmutableArray<DateOnly> sessions = expectedTrainingSessions.ToImmutableArray();
        if (sessions.IsEmpty)
        {
            throw new ArgumentException("At least one expected trading session is required.", nameof(expectedTrainingSessions));
        }

        DateOnly? previousSession = null;
        foreach (DateOnly session in sessions)
        {
            if (session == default || (previousSession.HasValue && session <= previousSession.Value))
            {
                throw new ArgumentException("Expected trading sessions must be valid, strictly increasing, and unique.", nameof(expectedTrainingSessions));
            }

            previousSession = session;
        }

        ExpectedTrainingSessions = sessions;
    }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public ImmutableArray<DateOnly> ExpectedTrainingSessions { get; }

    public bool MatchesObservations(IReadOnlyList<ForecastTrainingObservation> observations, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(observations);
        cancellationToken.ThrowIfCancellationRequested();
        if (observations.Count != ExpectedTrainingSessions.Length)
        {
            return false;
        }

        for (int index = 0; index < observations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ForecastTrainingObservation? observation = observations[index];
            if (observation is null || observation.Bar.SessionDate != ExpectedTrainingSessions[index])
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 256
            || normalized.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not '.' and not '-' and not '_' and not ':' and not '+'))
        {
            throw new ArgumentException("Identifier must be a nonempty ASCII token using letters, digits, '.', '-', '_', ':', or '+'.", parameterName);
        }

        return normalized;
    }
}
