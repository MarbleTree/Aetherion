using System.Collections.Immutable;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

public enum A1ResearchExecutionStatus
{
    Created = 0,
    Running = 1,
    Completed = 2,
    Failed = 3,
    Canceled = 4,
}

public sealed record A1ResearchExecutionRecord
{
    private A1ResearchExecutionRecord(
        string executionId,
        A1ResearchExperimentFingerprint experimentFingerprint,
        A1ResearchExecutionStatus status,
        int revision,
        string instrumentId,
        IEnumerable<string> modelIdentities,
        DateOnly originStartSession,
        DateOnly originEndSession,
        DateTimeOffset evaluationAsOfUtc,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        string? artifactReference,
        string? failure,
        IEnumerable<string>? warnings)
    {
        if (!Guid.TryParseExact(executionId, "N", out Guid parsedId) || parsedId == Guid.Empty)
        {
            throw new ArgumentException("Execution ID must be a nonempty 32-character GUID.", nameof(executionId));
        }

        ArgumentNullException.ThrowIfNull(experimentFingerprint);
        if (!Enum.IsDefined(status) || revision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentNullException.ThrowIfNull(modelIdentities);
        ImmutableArray<string> models = modelIdentities.ToImmutableArray();
        if (models.IsEmpty || models.Any(string.IsNullOrWhiteSpace) || models.Distinct(StringComparer.Ordinal).Count() != models.Length)
        {
            throw new ArgumentException("Execution must retain unique model identities.", nameof(modelIdentities));
        }

        ValidateUtc(evaluationAsOfUtc, nameof(evaluationAsOfUtc));
        ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        ValidateOptionalUtc(startedAtUtc, nameof(startedAtUtc));
        ValidateOptionalUtc(completedAtUtc, nameof(completedAtUtc));
        if (originStartSession == default || originEndSession < originStartSession)
        {
            throw new ArgumentException("Origin sessions must be valid and ordered.", nameof(originEndSession));
        }

        bool validLifecycle = status switch
        {
            A1ResearchExecutionStatus.Created => !startedAtUtc.HasValue && !completedAtUtc.HasValue && artifactReference is null && failure is null,
            A1ResearchExecutionStatus.Running => startedAtUtc.HasValue && !completedAtUtc.HasValue && artifactReference is null && failure is null,
            A1ResearchExecutionStatus.Completed => startedAtUtc.HasValue && completedAtUtc.HasValue && !string.IsNullOrWhiteSpace(artifactReference) && failure is null,
            A1ResearchExecutionStatus.Failed => startedAtUtc.HasValue && completedAtUtc.HasValue && artifactReference is null && !string.IsNullOrWhiteSpace(failure),
            A1ResearchExecutionStatus.Canceled => completedAtUtc.HasValue && artifactReference is null && failure is null,
            _ => false
        };
        if (!validLifecycle)
        {
            throw new ArgumentException("Execution timestamps and details do not match its status.", nameof(status));
        }

        ExecutionId = executionId;
        ExperimentFingerprint = experimentFingerprint;
        Status = status;
        Revision = revision;
        InstrumentId = instrumentId.Trim();
        ModelIdentities = models;
        OriginStartSession = originStartSession;
        OriginEndSession = originEndSession;
        EvaluationAsOfUtc = evaluationAsOfUtc;
        CreatedAtUtc = createdAtUtc;
        StartedAtUtc = startedAtUtc;
        CompletedAtUtc = completedAtUtc;
        ArtifactReference = artifactReference;
        Failure = failure;
        Warnings = warnings?.ToImmutableArray() ?? ImmutableArray<string>.Empty;
    }

    public string ExecutionId { get; }
    public A1ResearchExperimentFingerprint ExperimentFingerprint { get; }
    public A1ResearchExecutionStatus Status { get; }
    public int Revision { get; }
    public string InstrumentId { get; }
    public ImmutableArray<string> ModelIdentities { get; }
    public DateOnly OriginStartSession { get; }
    public DateOnly OriginEndSession { get; }
    public DateTimeOffset EvaluationAsOfUtc { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset? StartedAtUtc { get; }
    public DateTimeOffset? CompletedAtUtc { get; }
    public string? ArtifactReference { get; }
    public string? Failure { get; }
    public ImmutableArray<string> Warnings { get; }

    public static A1ResearchExecutionRecord Create(
        A1ResearchExperimentFingerprint fingerprint,
        string instrumentId,
        IEnumerable<string> modelIdentities,
        DateOnly originStartSession,
        DateOnly originEndSession,
        DateTimeOffset evaluationAsOfUtc,
        DateTimeOffset createdAtUtc,
        string? executionId = null,
        IEnumerable<string>? warnings = null) => new(
            executionId ?? Guid.NewGuid().ToString("N"), fingerprint, A1ResearchExecutionStatus.Created, 0,
            instrumentId, modelIdentities, originStartSession, originEndSession, evaluationAsOfUtc, createdAtUtc,
            null, null, null, null, warnings);

    public static A1ResearchExecutionRecord Restore(
        string executionId,
        A1ResearchExperimentFingerprint fingerprint,
        A1ResearchExecutionStatus status,
        int revision,
        string instrumentId,
        IEnumerable<string> modelIdentities,
        DateOnly originStartSession,
        DateOnly originEndSession,
        DateTimeOffset evaluationAsOfUtc,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        string? artifactReference,
        string? failure,
        IEnumerable<string>? warnings) => new(
            executionId, fingerprint, status, revision, instrumentId, modelIdentities,
            originStartSession, originEndSession, evaluationAsOfUtc, createdAtUtc,
            startedAtUtc, completedAtUtc, artifactReference, failure, warnings);

    public A1ResearchExecutionRecord Start(DateTimeOffset startedAtUtc)
    {
        EnsureStatus(A1ResearchExecutionStatus.Created);
        return Copy(A1ResearchExecutionStatus.Running, checked(Revision + 1), startedAtUtc, null, null, null);
    }

    public A1ResearchExecutionRecord Complete(DateTimeOffset completedAtUtc, string artifactReference)
    {
        EnsureStatus(A1ResearchExecutionStatus.Running);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactReference);
        return Copy(A1ResearchExecutionStatus.Completed, checked(Revision + 1), StartedAtUtc, completedAtUtc, artifactReference, null);
    }

    public A1ResearchExecutionRecord Fail(DateTimeOffset completedAtUtc, string failure)
    {
        EnsureStatus(A1ResearchExecutionStatus.Running);
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);
        string stable = new(failure.Select(character => char.IsControl(character) ? ' ' : character).ToArray());
        return Copy(A1ResearchExecutionStatus.Failed, checked(Revision + 1), StartedAtUtc, completedAtUtc, null, stable);
    }

    public A1ResearchExecutionRecord Cancel(DateTimeOffset completedAtUtc)
    {
        if (Status is not A1ResearchExecutionStatus.Created and not A1ResearchExecutionStatus.Running)
        {
            throw new InvalidOperationException($"Execution in status {Status} cannot be canceled.");
        }

        return Copy(A1ResearchExecutionStatus.Canceled, checked(Revision + 1), StartedAtUtc, completedAtUtc, null, null);
    }

    public bool IsValidTransitionFrom(A1ResearchExecutionRecord previous) =>
        ExecutionId == previous.ExecutionId
        && ExperimentFingerprint == previous.ExperimentFingerprint
        && InstrumentId == previous.InstrumentId
        && ModelIdentities.SequenceEqual(previous.ModelIdentities, StringComparer.Ordinal)
        && Revision == previous.Revision + 1
        && Status switch
        {
            A1ResearchExecutionStatus.Running => previous.Status == A1ResearchExecutionStatus.Created && StartedAtUtc >= CreatedAtUtc,
            A1ResearchExecutionStatus.Completed or A1ResearchExecutionStatus.Failed => previous.Status == A1ResearchExecutionStatus.Running && StartedAtUtc == previous.StartedAtUtc,
            A1ResearchExecutionStatus.Canceled => previous.Status is A1ResearchExecutionStatus.Created or A1ResearchExecutionStatus.Running,
            _ => false
        };

    private A1ResearchExecutionRecord Copy(
        A1ResearchExecutionStatus status,
        int revision,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        string? artifactReference,
        string? failure) => new(
            ExecutionId, ExperimentFingerprint, status, revision, InstrumentId, ModelIdentities,
            OriginStartSession, OriginEndSession, EvaluationAsOfUtc, CreatedAtUtc, startedAtUtc,
            completedAtUtc, artifactReference, failure, Warnings);

    private void EnsureStatus(A1ResearchExecutionStatus status)
    {
        if (Status != status)
        {
            throw new InvalidOperationException($"Transition requires {status}; current status is {Status}.");
        }
    }

    private static void ValidateUtc(DateTimeOffset value, string name)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default UTC.", name);
        }
    }

    private static void ValidateOptionalUtc(DateTimeOffset? value, string name)
    {
        if (value.HasValue)
        {
            ValidateUtc(value.Value, name);
        }
    }
}
