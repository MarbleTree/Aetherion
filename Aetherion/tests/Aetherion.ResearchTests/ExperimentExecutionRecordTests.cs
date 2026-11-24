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

    private static ExperimentReproducibilityManifest CreateManifest() => new(
        new ExperimentSpecificationFingerprint($"{ExperimentSpecificationFingerprint.SchemaIdentifier}:{new string('a', 64)}"),
        new SnapshotContentFingerprint($"{SnapshotContentFingerprint.SchemaIdentifier}:{new string('b', 64)}"),
        "baseline",
        "1.0",
        specificationSchemaVersion: 1,
        configurationSchemaVersion: 1,
        randomSeed: 17,
        aetherionVersion: ExperimentReproducibilityManifest.UnknownVersion,
        tensorSpacePackageName: ExperimentReproducibilityManifest.UnknownVersion,
        tensorSpacePackageVersion: ExperimentReproducibilityManifest.UnknownVersion,
        CreatedAtUtc);
}