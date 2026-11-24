using System.Collections.Immutable;
using Aetherion.Application.Contracts;
using Aetherion.Application.Storage;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.IntegrationTests;

public sealed class ExperimentExecutionStoreTests
{
    [Fact]
    public async Task Store_SavesRetrievesListsAndValidatesLifecycleUpdates()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);
            ExperimentExecutionRecord created = ExperimentExecutionRecord.Create(CreateManifest());

            await store.SaveAsync(created, CancellationToken.None);
            await Assert.ThrowsAsync<DuplicateExperimentExecutionException>(
                () => store.SaveAsync(created, CancellationToken.None));

            ExperimentExecutionRecord started = created.Start(DateTimeOffset.UtcNow);
            await store.UpdateAsync(started, expectedRevision: 0, CancellationToken.None);
            ExperimentExecutionRecord retrieved = await store.GetAsync(created.ExecutionId, CancellationToken.None);
            ImmutableArray<ExperimentExecutionRecord> matching = await store.ListBySpecificationFingerprintAsync(
                created.SpecificationFingerprint,
                CancellationToken.None);

            Assert.Equal(ExperimentExecutionStatus.Running, retrieved.Status);
            Assert.Equal(1, retrieved.Revision);
            Assert.Single(matching);
            Assert.Equal(created.ExecutionId, matching[0].ExecutionId);
            await Assert.ThrowsAsync<ExperimentExecutionConcurrencyException>(
                () => store.UpdateAsync(created.Start(DateTimeOffset.UtcNow.AddSeconds(1)), 0, CancellationToken.None));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.UpdateAsync(new ExperimentExecutionRecord(
                    created.ExecutionId,
                    created.SpecificationFingerprint,
                    created.Manifest,
                    ExperimentExecutionStatus.Created,
                    null,
                    null,
                    revision: 2), 1, CancellationToken.None));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_RejectsOversizedRecordBeforeReadingIt()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);
            ExperimentExecutionId executionId = ExperimentExecutionId.New();
            string path = Path.Combine(directory, $"{executionId}.json");
            await using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.SetLength((64L * 1024 * 1024) + 1);
            }

            await Assert.ThrowsAsync<CorruptExperimentStoreRecordException>(
                () => store.GetAsync(executionId, CancellationToken.None));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_PreservesFailureInformationAcrossLifecycleUpdates()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);
            ExperimentExecutionRecord created = ExperimentExecutionRecord.Create(CreateManifest());
            await store.SaveAsync(created, CancellationToken.None);
            ExperimentExecutionRecord running = created.Start(DateTimeOffset.UtcNow);
            await store.UpdateAsync(running, 0, CancellationToken.None);
            ExperimentExecutionRecord failed = running.Fail(
                DateTimeOffset.UtcNow.AddMinutes(1),
                new ExperimentFailureInformation("execution.failed", "Offline fixture failed."));
            await store.UpdateAsync(failed, 1, CancellationToken.None);

            ExperimentExecutionRecord retrieved = await store.GetAsync(created.ExecutionId, CancellationToken.None);

            Assert.Equal(ExperimentExecutionStatus.Failed, retrieved.Status);
            Assert.Equal("execution.failed", retrieved.FailureInformation!.Code);
            Assert.Equal("Offline fixture failed.", retrieved.FailureInformation.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_WritesIdenticalRecordsToIdenticalJsonBytes()
    {
        string firstDirectory = CreateTemporaryDirectory();
        string secondDirectory = CreateTemporaryDirectory();
        try
        {
            ExperimentExecutionRecord record = ExperimentExecutionRecord.Create(CreateManifest());
            await new JsonFileExperimentExecutionStore(firstDirectory).SaveAsync(record, CancellationToken.None);
            await new JsonFileExperimentExecutionStore(secondDirectory).SaveAsync(record, CancellationToken.None);

            byte[] firstBytes = await File.ReadAllBytesAsync(Path.Combine(firstDirectory, $"{record.ExecutionId}.json"));
            byte[] secondBytes = await File.ReadAllBytesAsync(Path.Combine(secondDirectory, $"{record.ExecutionId}.json"));

            Assert.Equal(firstBytes, secondBytes);
        }
        finally
        {
            Directory.Delete(firstDirectory, recursive: true);
            Directory.Delete(secondDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_ReportsMissingRecordsAndRejectsRelativeDirectories()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);

            await Assert.ThrowsAsync<ExperimentExecutionNotFoundException>(
                () => store.GetAsync(ExperimentExecutionId.New(), CancellationToken.None));
            Assert.Throws<ArgumentException>(() => new JsonFileExperimentExecutionStore("relative-store"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_RejectsMalformedJsonAndUnsupportedSchemaVersions()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);
            ExperimentExecutionId malformedId = ExperimentExecutionId.New();
            ExperimentExecutionId unsupportedId = ExperimentExecutionId.New();
            await File.WriteAllTextAsync(Path.Combine(directory, $"{malformedId}.json"), "{");
            await File.WriteAllTextAsync(Path.Combine(directory, $"{unsupportedId}.json"), "{\"schemaVersion\":99}");

            await Assert.ThrowsAsync<CorruptExperimentStoreRecordException>(
                () => store.GetAsync(malformedId, CancellationToken.None));
            UnsupportedExperimentStoreSchemaException exception = await Assert.ThrowsAsync<UnsupportedExperimentStoreSchemaException>(
                () => store.GetAsync(unsupportedId, CancellationToken.None));
            Assert.Equal(99, exception.SchemaVersion);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_HonorsCancellationAndUsesSafeExecutionIdFilenames()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore store = new(directory);
            ExperimentExecutionRecord record = ExperimentExecutionRecord.Create(CreateManifest());
            string path = Path.Combine(directory, $"{record.ExecutionId}.json");

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => store.SaveAsync(record, new CancellationToken(canceled: true)));
            Assert.False(File.Exists(path));
            await store.SaveAsync(record, CancellationToken.None);
            Assert.True(File.Exists(path));
            Assert.Equal($"{record.ExecutionId}.json", Path.GetFileName(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Store_SerializesConcurrentSavesAndRevisionUpdatesWithinProcess()
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            JsonFileExperimentExecutionStore firstStore = new(directory);
            JsonFileExperimentExecutionStore secondStore = new(directory);
            ExperimentExecutionRecord created = ExperimentExecutionRecord.Create(CreateManifest());
            bool[] saveResults = await Task.WhenAll(
                SaveWithDuplicateResultAsync(firstStore, created),
                SaveWithDuplicateResultAsync(secondStore, created));

            Assert.Single(saveResults, succeeded => succeeded);
            Assert.Single(saveResults, succeeded => !succeeded);

            ExperimentExecutionRecord firstUpdate = created.Start(DateTimeOffset.UtcNow);
            ExperimentExecutionRecord competingUpdate = created.Start(DateTimeOffset.UtcNow.AddSeconds(1));
            bool[] updateResults = await Task.WhenAll(
                UpdateWithConflictResultAsync(firstStore, firstUpdate),
                UpdateWithConflictResultAsync(secondStore, competingUpdate));

            Assert.Single(updateResults, succeeded => succeeded);
            Assert.Single(updateResults, succeeded => !succeeded);
            Assert.Equal(1, (await firstStore.GetAsync(created.ExecutionId, CancellationToken.None)).Revision);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<bool> SaveWithDuplicateResultAsync(
        IExperimentExecutionStore store,
        ExperimentExecutionRecord record)
    {
        try
        {
            await store.SaveAsync(record, CancellationToken.None);
            return true;
        }
        catch (DuplicateExperimentExecutionException)
        {
            return false;
        }
    }

    private static async Task<bool> UpdateWithConflictResultAsync(
        IExperimentExecutionStore store,
        ExperimentExecutionRecord record)
    {
        try
        {
            await store.UpdateAsync(record, 0, CancellationToken.None);
            return true;
        }
        catch (ExperimentExecutionConcurrencyException)
        {
            return false;
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"aetherion-store-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static ExperimentReproducibilityManifest CreateManifest()
    {
        ExperimentSpecificationFingerprint specificationFingerprint = new(
            $"{ExperimentSpecificationFingerprint.SchemaIdentifier}:{new string('a', 64)}");
        SnapshotContentFingerprint snapshotFingerprint = new(
            $"{SnapshotContentFingerprint.SchemaIdentifier}:{new string('b', 64)}");
        return new ExperimentReproducibilityManifest(
            specificationFingerprint,
            snapshotFingerprint,
            "baseline",
            "1.0",
            specificationSchemaVersion: 1,
            configurationSchemaVersion: 1,
            randomSeed: 17,
            aetherionVersion: ExperimentReproducibilityManifest.UnknownVersion,
            tensorSpacePackageName: ExperimentReproducibilityManifest.UnknownVersion,
            tensorSpacePackageVersion: ExperimentReproducibilityManifest.UnknownVersion,
            DateTimeOffset.UtcNow);
    }
}