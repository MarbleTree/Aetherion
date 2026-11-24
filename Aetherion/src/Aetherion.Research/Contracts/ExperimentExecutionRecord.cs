using System.Collections.Immutable;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Research.Contracts;

public sealed class ExperimentExecutionRecord
{
    public ExperimentExecutionRecord(
        ExperimentExecutionId executionId,
        ExperimentSpecificationFingerprint specificationFingerprint,
        ExperimentReproducibilityManifest manifest,
        ExperimentExecutionStatus status,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        ExperimentFailureInformation? failureInformation = null,
        IEnumerable<string>? warnings = null,
        IEnumerable<string>? artifactReferences = null,
        int revision = 0)
    {
        if (executionId.Value == Guid.Empty)
        {
            throw new ArgumentException("Execution ID cannot be empty.", nameof(executionId));
        }

        ArgumentNullException.ThrowIfNull(specificationFingerprint);
        ArgumentNullException.ThrowIfNull(manifest);
        if (specificationFingerprint != manifest.SpecificationFingerprint)
        {
            throw new ArgumentException("Manifest and record specification fingerprints must match.", nameof(manifest));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported execution status.");
        }

        if (revision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revision));
        }

        ValidateOptionalUtc(startedAtUtc, nameof(startedAtUtc));
        ValidateOptionalUtc(completedAtUtc, nameof(completedAtUtc));
        ValidateLifecycle(status, startedAtUtc, completedAtUtc, failureInformation, manifest.CreatedAtUtc);

        ExecutionId = executionId;
        SpecificationFingerprint = specificationFingerprint;
        Manifest = manifest;
        Status = status;
        StartedAtUtc = startedAtUtc;
        CompletedAtUtc = completedAtUtc;
        FailureInformation = failureInformation;
        Warnings = CopyMessages(warnings, nameof(warnings));
        ArtifactReferences = CopyMessages(artifactReferences, nameof(artifactReferences));
        Revision = revision;
    }

    public ExperimentExecutionId ExecutionId { get; }

    public ExperimentSpecificationFingerprint SpecificationFingerprint { get; }

    public ExperimentReproducibilityManifest Manifest { get; }

    public ExperimentExecutionStatus Status { get; }

    public DateTimeOffset? StartedAtUtc { get; }

    public DateTimeOffset? CompletedAtUtc { get; }

    public ExperimentFailureInformation? FailureInformation { get; }

    public ImmutableArray<string> Warnings { get; }

    public ImmutableArray<string> ArtifactReferences { get; }

    public int Revision { get; }

    public static ExperimentExecutionRecord Create(
        ExperimentReproducibilityManifest manifest,
        ExperimentExecutionId? executionId = null,
        IEnumerable<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return new ExperimentExecutionRecord(
            executionId ?? ExperimentExecutionId.New(),
            manifest.SpecificationFingerprint,
            manifest,
            ExperimentExecutionStatus.Created,
            null,
            null,
            warnings: warnings);
    }

    public ExperimentExecutionRecord Start(DateTimeOffset startedAtUtc)
    {
        EnsureStatus(ExperimentExecutionStatus.Created);
        return Transition(ExperimentExecutionStatus.Running, startedAtUtc, null, null, null, null);
    }

    public ExperimentExecutionRecord Complete(
        DateTimeOffset completedAtUtc,
        IEnumerable<string>? warnings = null,
        IEnumerable<string>? artifactReferences = null)
    {
        EnsureStatus(ExperimentExecutionStatus.Running);
        return Transition(
            ExperimentExecutionStatus.Completed,
            StartedAtUtc,
            completedAtUtc,
            null,
            warnings,
            artifactReferences);
    }

    public ExperimentExecutionRecord Fail(
        DateTimeOffset completedAtUtc,
        ExperimentFailureInformation failureInformation,
        IEnumerable<string>? warnings = null)
    {
        EnsureStatus(ExperimentExecutionStatus.Running);
        ArgumentNullException.ThrowIfNull(failureInformation);
        return Transition(
            ExperimentExecutionStatus.Failed,
            StartedAtUtc,
            completedAtUtc,
            failureInformation,
            warnings,
            null);
    }

    public ExperimentExecutionRecord Cancel(
        DateTimeOffset completedAtUtc,
        IEnumerable<string>? warnings = null)
    {
        if (Status is not ExperimentExecutionStatus.Created and not ExperimentExecutionStatus.Running)
        {
            throw new InvalidOperationException($"An execution in status {Status} cannot be canceled.");
        }

        return Transition(
            ExperimentExecutionStatus.Canceled,
            StartedAtUtc,
            completedAtUtc,
            null,
            warnings,
            null);
    }

    public bool IsValidTransitionFrom(ExperimentExecutionRecord previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (ExecutionId != previous.ExecutionId
            || SpecificationFingerprint != previous.SpecificationFingerprint
            || Manifest != previous.Manifest
            || previous.Revision == int.MaxValue
            || Revision != previous.Revision + 1
            || !HasAllowedTransition(previous.Status, Status)
            || !HasPrefix(previous.Warnings, Warnings)
            || !HasPrefix(previous.ArtifactReferences, ArtifactReferences))
        {
            return false;
        }

        return previous.Status switch
        {
            ExperimentExecutionStatus.Created when Status == ExperimentExecutionStatus.Running =>
                StartedAtUtc is { } startedAtUtc
                    && startedAtUtc != default
                    && startedAtUtc.Offset == TimeSpan.Zero
                    && startedAtUtc >= Manifest.CreatedAtUtc
                    && !CompletedAtUtc.HasValue
                    && FailureInformation is null,
            ExperimentExecutionStatus.Created when Status == ExperimentExecutionStatus.Canceled =>
                !StartedAtUtc.HasValue && CompletedAtUtc.HasValue && FailureInformation is null,
            ExperimentExecutionStatus.Running =>
                StartedAtUtc.HasValue && StartedAtUtc == previous.StartedAtUtc,
            _ => false
        };
    }

    private ExperimentExecutionRecord Transition(
        ExperimentExecutionStatus status,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        ExperimentFailureInformation? failureInformation,
        IEnumerable<string>? warnings,
        IEnumerable<string>? artifactReferences)
    {
        return new ExperimentExecutionRecord(
            ExecutionId,
            SpecificationFingerprint,
            Manifest,
            status,
            startedAtUtc,
            completedAtUtc,
            failureInformation,
            Append(Warnings, warnings),
            Append(ArtifactReferences, artifactReferences),
            checked(Revision + 1));
    }

    private void EnsureStatus(ExperimentExecutionStatus requiredStatus)
    {
        if (Status != requiredStatus)
        {
            throw new InvalidOperationException($"Transition requires status {requiredStatus}; current status is {Status}.");
        }
    }

    private static bool HasAllowedTransition(ExperimentExecutionStatus previous, ExperimentExecutionStatus next) =>
        previous == ExperimentExecutionStatus.Created
            ? next is ExperimentExecutionStatus.Running or ExperimentExecutionStatus.Canceled
            : previous == ExperimentExecutionStatus.Running
                && next is ExperimentExecutionStatus.Completed or ExperimentExecutionStatus.Failed or ExperimentExecutionStatus.Canceled;

    private static bool HasPrefix(ImmutableArray<string> prefix, ImmutableArray<string> value)
    {
        if (value.Length < prefix.Length)
        {
            return false;
        }

        for (int index = 0; index < prefix.Length; index++)
        {
            if (!string.Equals(prefix[index], value[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> Append(ImmutableArray<string> existing, IEnumerable<string>? additions)
    {
        if (additions is null)
        {
            return existing;
        }

        return existing.AddRange(additions);
    }

    private static ImmutableArray<string> CopyMessages(IEnumerable<string>? values, string parameterName)
    {
        if (values is null)
        {
            return [];
        }

        ImmutableArray<string>.Builder copied = ImmutableArray.CreateBuilder<string>();
        foreach (string? value in values)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))
            {
                throw new ArgumentException("Values must be nonempty and contain no control characters.", parameterName);
            }

            copied.Add(value.Trim());
        }

        return copied.ToImmutable();
    }

    private static void ValidateOptionalUtc(DateTimeOffset? value, string parameterName)
    {
        if (value.HasValue && (value.Value == default || value.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Timestamp must be non-default UTC.", parameterName);
        }
    }

    private static void ValidateLifecycle(
        ExperimentExecutionStatus status,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        ExperimentFailureInformation? failureInformation,
        DateTimeOffset manifestCreatedAtUtc)
    {
        bool valid = status switch
        {
            ExperimentExecutionStatus.Created => !startedAtUtc.HasValue && !completedAtUtc.HasValue && failureInformation is null,
            ExperimentExecutionStatus.Running => startedAtUtc.HasValue && !completedAtUtc.HasValue && failureInformation is null,
            ExperimentExecutionStatus.Completed => startedAtUtc.HasValue && completedAtUtc.HasValue && failureInformation is null,
            ExperimentExecutionStatus.Failed => startedAtUtc.HasValue && completedAtUtc.HasValue && failureInformation is not null,
            ExperimentExecutionStatus.Canceled => completedAtUtc.HasValue && failureInformation is null,
            _ => false
        };
        if (!valid)
        {
            throw new ArgumentException("Execution timestamps and failure information do not match the execution status.", nameof(status));
        }

        if (startedAtUtc.HasValue && startedAtUtc.Value < manifestCreatedAtUtc)
        {
            throw new ArgumentException("Execution start cannot precede manifest creation time.", nameof(startedAtUtc));
        }

        if (completedAtUtc.HasValue
            && completedAtUtc.Value < (startedAtUtc ?? manifestCreatedAtUtc))
        {
            throw new ArgumentException("Execution completion cannot precede its start or creation time.", nameof(completedAtUtc));
        }
    }
}