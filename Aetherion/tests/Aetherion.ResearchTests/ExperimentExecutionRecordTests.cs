using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.ResearchTests;

public sealed class ExperimentExecutionRecordTests
{
    private static readonly DateTimeOffset CreatedAtUtc = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset StartedAtUtc = CreatedAtUtc.AddMinutes(1);
    private static readonly DateTimeOffset CompletedAtUtc = CreatedAtUtc.AddMinutes(2);

    [Fact]
    public void ExecutionRecord_SupportsCompletedFailedAndCanceledLifecycles()
    {
        ExperimentExecutionRecord created = ExperimentExecutionRecord.Create(CreateManifest());

        ExperimentExecutionRecord completed = created.Start(StartedAtUtc).Complete(CompletedAtUtc);
        ExperimentExecutionRecord failed = ExperimentExecutionRecord.Create(CreateManifest())
            .Start(StartedAtUtc)
            .Fail(CompletedAtUtc, new ExperimentFailureInformation("model.failed", "Calculation failed."));
        ExperimentExecutionRecord canceledBeforeStart = ExperimentExecutionRecord.Create(CreateManifest())
            .Cancel(StartedAtUtc);
        ExperimentExecutionRecord canceledWhileRunning = ExperimentExecutionRecord.Create(CreateManifest())
            .Start(StartedAtUtc)
            .Cancel(CompletedAtUtc);

        Assert.Equal(ExperimentExecutionStatus.Completed, completed.Status);
        Assert.Equal(ExperimentExecutionStatus.Failed, failed.Status);
        Assert.Equal("model.failed", failed.FailureInformation!.Code);
        Assert.Equal(ExperimentExecutionStatus.Canceled, canceledBeforeStart.Status);
        Assert.Null(canceledBeforeStart.StartedAtUtc);
        Assert.Equal(ExperimentExecutionStatus.Canceled, canceledWhileRunning.Status);
        ExperimentExecutionRecord secondExecution = ExperimentExecutionRecord.Create(CreateManifest());
        Assert.NotEqual(created.ExecutionId, secondExecution.ExecutionId);
        Assert.Equal(created.SpecificationFingerprint, secondExecution.SpecificationFingerprint);
    }

    [Fact]
    public void ExecutionRecord_RejectsInvalidLifecycleTimestampCombinations()
    {
        ExperimentReproducibilityManifest manifest = CreateManifest();
        ExperimentExecutionId id = ExperimentExecutionId.New();
        ExperimentSpecificationFingerprint fingerprint = manifest.SpecificationFingerprint;

        Assert.Throws<ArgumentException>(() => new ExperimentExecutionRecord(
            id, fingerprint, manifest, ExperimentExecutionStatus.Created, StartedAtUtc, null));
        Assert.Throws<ArgumentException>(() => new ExperimentExecutionRecord(
            id, fingerprint, manifest, ExperimentExecutionStatus.Running, null, null));
        Assert.Throws<ArgumentException>(() => new ExperimentExecutionRecord(
            id, fingerprint, manifest, ExperimentExecutionStatus.Running, StartedAtUtc, CompletedAtUtc));
        Assert.Throws<ArgumentException>(() => new ExperimentExecutionRecord(
            id, fingerprint, manifest, ExperimentExecutionStatus.Failed, StartedAtUtc, CompletedAtUtc));
        Assert.Throws<ArgumentException>(() => new ExperimentExecutionRecord(
            id, fingerprint, manifest, ExperimentExecutionStatus.Running, CreatedAtUtc.AddMinutes(-1), null));
    }

    [Fact]
    public void ExecutionRecord_CopiesWarningsAndEnforcesExplicitTransitions()
    {
        string[] warnings = ["fixture warning"];
        ExperimentExecutionRecord record = ExperimentExecutionRecord.Create(CreateManifest(), warnings: warnings);
        warnings[0] = "mutated";
        ExperimentExecutionRecord started = record.Start(StartedAtUtc);

        Assert.Equal("fixture warning", record.Warnings.Single());
        Assert.True(started.IsValidTransitionFrom(record));
        Assert.Throws<InvalidOperationException>(() => started.Start(CompletedAtUtc));
        Assert.Throws<InvalidOperationException>(() => record.Complete(CompletedAtUtc));
    }

    [Fact]
    public void IsValidTransitionFrom_ValidatesDirectlyConstructedLifecycleTimestamps()
    {
        ExperimentReproducibilityManifest manifest = CreateManifest();
        ExperimentExecutionId id = ExperimentExecutionId.New();
        ExperimentExecutionRecord created = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Created, null, null);
        ExperimentExecutionRecord running = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Running, StartedAtUtc, null, revision: 1);
        ExperimentExecutionRecord canceledBeforeStart = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Canceled, null, StartedAtUtc, revision: 1);
        ExperimentExecutionRecord canceledWithUnexpectedStart = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Canceled, StartedAtUtc, CompletedAtUtc, revision: 1);

        Assert.True(running.IsValidTransitionFrom(created));
        Assert.True(canceledBeforeStart.IsValidTransitionFrom(created));
        Assert.False(canceledWithUnexpectedStart.IsValidTransitionFrom(created));

        ExperimentExecutionRecord completed = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Completed, StartedAtUtc, CompletedAtUtc, revision: 2);
        ExperimentExecutionRecord failed = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Failed,
            StartedAtUtc,
            CompletedAtUtc,
            new ExperimentFailureInformation("model.failed", "Calculation failed."),
            revision: 2);
        ExperimentExecutionRecord canceledWhileRunning = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Canceled, StartedAtUtc, CompletedAtUtc, revision: 2);
        ExperimentExecutionRecord runningForTerminalTransitions = CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Running, StartedAtUtc, null, revision: 1);
        ExperimentExecutionRecord completedWithChangedStart = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Completed,
            StartedAtUtc.AddSeconds(1),
            CompletedAtUtc,
            revision: 2);
        ExperimentExecutionRecord failedWithChangedStart = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Failed,
            StartedAtUtc.AddSeconds(1),
            CompletedAtUtc.AddSeconds(1),
            new ExperimentFailureInformation("model.failed", "Calculation failed."),
            revision: 2);
        ExperimentExecutionRecord canceledWithChangedStart = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Canceled,
            StartedAtUtc.AddSeconds(1),
            CompletedAtUtc.AddSeconds(1),
            revision: 2);

        Assert.True(completed.IsValidTransitionFrom(runningForTerminalTransitions));
        Assert.True(failed.IsValidTransitionFrom(runningForTerminalTransitions));
        Assert.True(canceledWhileRunning.IsValidTransitionFrom(runningForTerminalTransitions));
        Assert.False(completedWithChangedStart.IsValidTransitionFrom(runningForTerminalTransitions));
        Assert.False(failedWithChangedStart.IsValidTransitionFrom(runningForTerminalTransitions));
        Assert.False(canceledWithChangedStart.IsValidTransitionFrom(runningForTerminalTransitions));
    }

    [Fact]
    public void IsValidTransitionFrom_PreservesIdentityRevisionAndAppendOnlyMetadata()
    {
        ExperimentReproducibilityManifest manifest = CreateManifest();
        ExperimentExecutionId id = ExperimentExecutionId.New();
        ExperimentExecutionRecord previous = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Created,
            null,
            null,
            warnings: ["existing warning"],
            artifactReferences: ["artifact-1"]);
        ExperimentExecutionRecord validNext = CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Running,
            StartedAtUtc,
            null,
            warnings: ["existing warning", "new warning"],
            artifactReferences: ["artifact-1", "artifact-2"],
            revision: 1);

        Assert.True(validNext.IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            ExperimentExecutionId.New(), manifest, ExperimentExecutionStatus.Running, StartedAtUtc, null, revision: 1)
            .IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            id, CreateManifest(aetherionVersion: "other-version"), ExperimentExecutionStatus.Running, StartedAtUtc, null, revision: 1)
            .IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            id,
            CreateManifest(specificationFingerprint: CreateFingerprint('c')),
            ExperimentExecutionStatus.Running,
            StartedAtUtc,
            null,
            revision: 1)
            .IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            id, manifest, ExperimentExecutionStatus.Running, StartedAtUtc, null, revision: 2)
            .IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Running,
            StartedAtUtc,
            null,
            warnings: ["new warning", "existing warning"],
            artifactReferences: ["artifact-1", "artifact-2"],
            revision: 1)
            .IsValidTransitionFrom(previous));
        Assert.False(CreateDirectRecord(
            id,
            manifest,
            ExperimentExecutionStatus.Running,
            StartedAtUtc,
            null,
            warnings: ["existing warning", "new warning"],
            artifactReferences: ["artifact-2"],
            revision: 1)
            .IsValidTransitionFrom(previous));
    }

    private static ExperimentExecutionRecord CreateDirectRecord(
        ExperimentExecutionId id,
        ExperimentReproducibilityManifest manifest,
        ExperimentExecutionStatus status,
        DateTimeOffset? startedAtUtc,
        DateTimeOffset? completedAtUtc,
        ExperimentFailureInformation? failureInformation = null,
        IEnumerable<string>? warnings = null,
        IEnumerable<string>? artifactReferences = null,
        int revision = 0) => new(
            id,
            manifest.SpecificationFingerprint,
            manifest,
            status,
            startedAtUtc,
            completedAtUtc,
            failureInformation,
            warnings,
            artifactReferences,
            revision);

    private static ExperimentReproducibilityManifest CreateManifest(
        ExperimentSpecificationFingerprint? specificationFingerprint = null,
        string aetherionVersion = ExperimentReproducibilityManifest.UnknownVersion) => new(
        specificationFingerprint ?? CreateFingerprint('a'),
        new SnapshotContentFingerprint($"{SnapshotContentFingerprint.SchemaIdentifier}:{new string('b', 64)}"),
        "baseline",
        "1.0",
        specificationSchemaVersion: 1,
        configurationSchemaVersion: 1,
        randomSeed: 17,
        aetherionVersion,
        tensorSpacePackageName: ExperimentReproducibilityManifest.UnknownVersion,
        tensorSpacePackageVersion: ExperimentReproducibilityManifest.UnknownVersion,
        CreatedAtUtc);

    private static ExperimentSpecificationFingerprint CreateFingerprint(char lastHex) =>
        new($"{ExperimentSpecificationFingerprint.SchemaIdentifier}:{new string(lastHex, 64)}");
}