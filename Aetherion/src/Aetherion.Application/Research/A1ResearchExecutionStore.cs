using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research;

public sealed class A1ResearchExecutionStore
{
    private const long MaximumArtifactBytes = 128L * 1024 * 1024;
    private const string ExecutionSchema = "aetherion.a1.execution";
    private const string ManifestSchema = "aetherion.a1.execution-manifest";
    private static readonly string[] ArtifactNames = ["specification.json", "forecasts.json", "evaluation.json", "metrics.json"];
    private static readonly string[] ExecutionProperties = [
        "schemaId", "schemaVersion", "executionId", "experimentFingerprint", "status", "revision", "instrumentId",
        "modelIdentities", "originStartSession", "originEndSession", "evaluationAsOfUtc", "createdAtUtc", "startedAtUtc",
        "completedAtUtc", "artifactReference", "failure", "warnings"];
    private static readonly string[] ManifestProperties = [
        "artifactSchema", "schemaVersion", "executionId", "experimentFingerprint", "executionStatus", "createdAtUtc",
        "startedAtUtc", "completedAtUtc", "marketDataFingerprint", "outcomeSnapshotFingerprint", "instrumentId",
        "adjustmentPolicy", "sourceId", "datasetId", "datasetVersion", "outcomeSourceId", "outcomeDatasetId",
        "outcomeDatasetVersion", "outcomeAdjustmentMetadata", "calendarIdentifier", "calendarVersion",
        "calendarConfiguration", "sessionPolicyVersion", "walkForward", "evaluationPolicy", "evaluationAsOfUtc",
        "runtime", "models", "artifactInventory", "knownLimitations"];
    private static readonly string[] OptionalManifestProperties = [
        "providerAdjustmentDescription", "algorithmIdentities", "forecastSnapshotRetrievedAtUtc", "outcomeSnapshotRetrievedAtUtc"];
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal);
    private readonly string rootDirectory;
    private readonly SemaphoreSlim gate;

    public A1ResearchExecutionStore(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        if (!Path.IsPathFullyQualified(storageDirectory))
        {
            throw new ArgumentException("A1 storage directory must be an absolute path.", nameof(storageDirectory));
        }

        rootDirectory = Path.Combine(Path.GetFullPath(storageDirectory), "a1");
        gate = Gates.GetOrAdd(rootDirectory, static _ => new SemaphoreSlim(1, 1));
    }

    public async Task SaveAsync(A1ResearchExecutionRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Status != A1ResearchExecutionStatus.Created || record.Revision != 0)
        {
            throw new ArgumentException("Only a newly created A1 execution can be saved.", nameof(record));
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string path = GetExecutionPath(record.ExecutionId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path))
            {
                throw new A1ResearchStoreException("A1 execution ID already exists.");
            }

            await WriteAtomicAsync(path, SerializeExecution(record), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task UpdateAsync(A1ResearchExecutionRecord record, int expectedRevision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string path = GetExecutionPath(record.ExecutionId);
            A1ResearchExecutionRecord current = await ReadExecutionFileAsync(path, cancellationToken).ConfigureAwait(false);
            if (current.Revision != expectedRevision)
            {
                throw new A1ResearchStoreConcurrencyException("A1 execution revision changed before update.");
            }

            if (!record.IsValidTransitionFrom(current))
            {
                throw new A1ResearchStoreException("A1 execution update violates its lifecycle or identity contract.");
            }

            await WriteAtomicAsync(path, SerializeExecution(record), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<A1ResearchExecutionRecord> GetAsync(string executionId, CancellationToken cancellationToken)
    {
        ValidateExecutionId(executionId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReadExecutionFileAsync(GetExecutionPath(executionId), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<ImmutableArray<A1ResearchExecutionRecord>> ListAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string directory = Path.Combine(rootDirectory, "executions");
            if (!Directory.Exists(directory))
            {
                return [];
            }

            ImmutableArray<A1ResearchExecutionRecord>.Builder records = ImmutableArray.CreateBuilder<A1ResearchExecutionRecord>();
            foreach (string path in Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                records.Add(await ReadExecutionFileAsync(path, cancellationToken).ConfigureAwait(false));
            }

            return records.OrderBy(record => record.CreatedAtUtc).ThenBy(record => record.ExecutionId, StringComparer.Ordinal).ToImmutableArray();
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<string> PublishArtifactsAsync(
        A1ResearchExecutionRecord runningRecord,
        A1ResearchExperimentSpecification specification,
        WalkForwardResult forecasts,
        ForecastEvaluationResult evaluation,
        DateTimeOffset completedAtUtc,
        string runtimeDescription,
        string aetherionVersion,
        DateTimeOffset forecastSnapshotRetrievedAtUtc,
        DateTimeOffset outcomeSnapshotRetrievedAtUtc,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runningRecord);
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(forecasts);
        ArgumentNullException.ThrowIfNull(evaluation);
        if (runningRecord.Status != A1ResearchExecutionStatus.Running
            || runningRecord.ExperimentFingerprint != specification.Fingerprint
            || completedAtUtc < runningRecord.StartedAtUtc
            || forecastSnapshotRetrievedAtUtc == default
            || forecastSnapshotRetrievedAtUtc.Offset != TimeSpan.Zero
            || outcomeSnapshotRetrievedAtUtc == default
            || outcomeSnapshotRetrievedAtUtc.Offset != TimeSpan.Zero
            || forecastSnapshotRetrievedAtUtc > completedAtUtc
            || outcomeSnapshotRetrievedAtUtc > completedAtUtc)
        {
            throw new ArgumentException("Artifacts must correspond to the running A1 execution and its specification.", nameof(runningRecord));
        }

        bool forecastsMatchSpecification =
            forecasts.SnapshotContentFingerprint == specification.MarketDataFingerprint
            && string.Equals(forecasts.Instrument.InstrumentId, specification.InstrumentId, StringComparison.Ordinal)
            && forecasts.AdjustmentPolicy == specification.AdjustmentPolicy
            && forecasts.Specification.Equals(specification.WalkForward)
            && forecasts.CalendarIdentifier == specification.CalendarIdentifier
            && forecasts.CalendarVersion == specification.CalendarVersion
            && forecasts.ModelIdentities.SequenceEqual(specification.Models.Select(model => model.Identity));
        bool evaluationMatchesSpecification =
            evaluation.SnapshotContentFingerprint == specification.OutcomeSnapshotFingerprint
            && evaluation.EvaluationAsOfUtc == specification.EvaluationAsOfUtc
            && evaluation.EvaluationSpecification.Equals(specification.WalkForward.Evaluation)
            && evaluation.WalkForwardSnapshotId == forecasts.SnapshotId;
        if (!forecastsMatchSpecification || !evaluationMatchesSpecification)
        {
            throw new A1ResearchStoreException("A1 results do not match the fingerprinted forecast and evaluation inputs.");
        }

        foreach (A1ResearchModelSpecification model in specification.Models)
        {
            WalkForwardModelConfiguration? executed = forecasts.ModelConfigurations.SingleOrDefault(item => item.ModelIdentity.Equals(model.Identity));
            if (executed is null || !string.Equals(executed.Configuration.CanonicalJson, model.Configuration.CanonicalJson, StringComparison.Ordinal))
            {
                throw new A1ResearchStoreException("A1 forecast model configuration differs from the fingerprinted specification.");
            }
        }

        Dictionary<string, byte[]> files = new(StringComparer.Ordinal)
        {
            ["specification.json"] = A1ResearchArtifactSerializer.Specification(specification),
            ["forecasts.json"] = A1ResearchArtifactSerializer.Forecasts(runningRecord.ExecutionId, specification.Fingerprint, forecasts),
            ["evaluation.json"] = A1ResearchArtifactSerializer.Evaluation(runningRecord.ExecutionId, specification.Fingerprint, evaluation),
            ["metrics.json"] = A1ResearchArtifactSerializer.Metrics(runningRecord.ExecutionId, specification.Fingerprint, evaluation)
        };
        foreach (byte[] bytes in files.Values)
        {
            if (bytes.LongLength > MaximumArtifactBytes)
            {
                throw new A1ResearchStoreException($"A1 artifact exceeds the {MaximumArtifactBytes} byte size limit.");
            }

            using JsonDocument _ = JsonDocument.Parse(bytes);
        }

        foreach ((string name, byte[] bytes) in files)
        {
            ValidateArtifact(bytes, name, runningRecord.ExecutionId, specification.Fingerprint);
        }

        byte[] manifest = SerializeManifest(
            runningRecord,
            specification,
            files,
            completedAtUtc,
            runtimeDescription,
            aetherionVersion,
            forecastSnapshotRetrievedAtUtc,
            outcomeSnapshotRetrievedAtUtc);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? stagingDirectory = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string artifactsDirectory = Path.Combine(rootDirectory, "artifacts");
            Directory.CreateDirectory(artifactsDirectory);
            string destination = Path.Combine(artifactsDirectory, runningRecord.ExecutionId);
            if (Directory.Exists(destination))
            {
                throw new A1ResearchStoreException("A1 artifact bundle for this execution already exists.");
            }

            stagingDirectory = Path.Combine(artifactsDirectory, $".{runningRecord.ExecutionId}.{Guid.NewGuid():N}.tmp");
            Directory.CreateDirectory(stagingDirectory);
            foreach ((string name, byte[] bytes) in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await WriteNewFileAsync(Path.Combine(stagingDirectory, name), bytes, cancellationToken).ConfigureAwait(false);
            }

            await WriteNewFileAsync(Path.Combine(stagingDirectory, "manifest.json"), manifest, cancellationToken).ConfigureAwait(false);
            ValidateManifest(manifest, runningRecord.ExecutionId, specification.Fingerprint);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stagingDirectory, destination);
            stagingDirectory = null;
            return $"artifacts/{runningRecord.ExecutionId}";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (A1ResearchStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            throw new A1ResearchStoreException("A1 artifacts could not be published.", exception);
        }
        finally
        {
            if (stagingDirectory is not null && Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }

            gate.Release();
        }
    }

    public async Task<A1StoredResearchArtifacts> GetArtifactsAsync(A1ResearchExecutionRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Status != A1ResearchExecutionStatus.Completed
            || !string.Equals(record.ArtifactReference, $"artifacts/{record.ExecutionId}", StringComparison.Ordinal))
        {
            throw new A1ResearchStoreException("A1 execution has no completed artifact bundle.");
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string directory = Path.Combine(rootDirectory, "artifacts", record.ExecutionId);
            byte[] manifest = await ReadBoundedFileAsync(Path.Combine(directory, "manifest.json"), cancellationToken).ConfigureAwait(false);
            Dictionary<string, string> expectedChecksums = ValidateManifest(manifest, record.ExecutionId, record.ExperimentFingerprint);
            Dictionary<string, byte[]> artifacts = new(StringComparer.Ordinal);
            foreach (string name in ArtifactNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                byte[] content = await ReadBoundedFileAsync(Path.Combine(directory, name), cancellationToken).ConfigureAwait(false);
                string checksum = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
                if (!expectedChecksums.TryGetValue(name, out string? expected) || !string.Equals(checksum, expected, StringComparison.Ordinal))
                {
                    throw new CorruptA1ResearchArtifactException($"A1 artifact '{name}' failed its content checksum.");
                }

                ValidateArtifact(content, name, record.ExecutionId, record.ExperimentFingerprint);
                artifacts.Add(name, content);
            }

            A1ResearchArtifactConsistencyValidator.Validate(record, manifest, artifacts);
            return new A1StoredResearchArtifacts(record, artifacts.ToImmutableDictionary(StringComparer.Ordinal), manifest);
        }
        catch (FileNotFoundException exception)
        {
            throw new A1ResearchStoreException("A1 artifact bundle is missing or incomplete.", exception);
        }
        catch (DirectoryNotFoundException exception)
        {
            throw new A1ResearchStoreException("A1 artifact bundle is missing or incomplete.", exception);
        }
        finally
        {
            gate.Release();
        }
    }

    private string GetExecutionPath(string executionId) => Path.Combine(rootDirectory, "executions", $"{executionId}.json");

    private static void ValidateExecutionId(string executionId)
    {
        if (!Guid.TryParseExact(executionId, "N", out Guid value) || value == Guid.Empty)
        {
            throw new ArgumentException("Execution ID must be a nonempty 32-character GUID.", nameof(executionId));
        }
    }

    private async Task<A1ResearchExecutionRecord> ReadExecutionFileAsync(string path, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await ReadBoundedFileAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException exception)
        {
            throw new A1ResearchExecutionNotFoundException("A1 execution record was not found.", exception);
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            ValidateProperties(root, ExecutionProperties, "A1 execution record");
            if (GetString(root, "schemaId") != ExecutionSchema || GetInt(root, "schemaVersion") != 1)
            {
                throw new UnsupportedA1ResearchSchemaException("A1 execution", GetInt(root, "schemaVersion"));
            }

            return A1ResearchExecutionRecord.Restore(
                GetString(root, "executionId"),
                new A1ResearchExperimentFingerprint(GetString(root, "experimentFingerprint")),
                Enum.Parse<A1ResearchExecutionStatus>(GetString(root, "status"), false),
                GetInt(root, "revision"),
                GetString(root, "instrumentId"),
                GetArrayStrings(root, "modelIdentities"),
                ParseDate(GetString(root, "originStartSession")),
                ParseDate(GetString(root, "originEndSession")),
                ParseTimestamp(GetString(root, "evaluationAsOfUtc")),
                ParseTimestamp(GetString(root, "createdAtUtc")),
                GetNullableTimestamp(root, "startedAtUtc"),
                GetNullableTimestamp(root, "completedAtUtc"),
                GetNullableString(root, "artifactReference"),
                GetNullableString(root, "failure"),
                GetArrayStrings(root, "warnings"));
        }
        catch (A1ResearchStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException or InvalidOperationException or OverflowException)
        {
            throw new CorruptA1ResearchExecutionException("A1 execution record is malformed or violates its schema.", exception);
        }
    }

    private static byte[] SerializeExecution(A1ResearchExecutionRecord record) => A1ResearchArtifactSerializer.Write(writer =>
    {
        writer.WriteStartObject();
        writer.WriteString("schemaId", ExecutionSchema);
        writer.WriteNumber("schemaVersion", 1);
        writer.WriteString("executionId", record.ExecutionId);
        writer.WriteString("experimentFingerprint", record.ExperimentFingerprint.Value);
        writer.WriteString("status", record.Status.ToString());
        writer.WriteNumber("revision", record.Revision);
        writer.WriteString("instrumentId", record.InstrumentId);
        writer.WriteStartArray("modelIdentities");
        foreach (string identity in record.ModelIdentities) writer.WriteStringValue(identity);
        writer.WriteEndArray();
        writer.WriteString("originStartSession", A1ResearchArtifactSerializer.Date(record.OriginStartSession));
        writer.WriteString("originEndSession", A1ResearchArtifactSerializer.Date(record.OriginEndSession));
        writer.WriteString("evaluationAsOfUtc", A1ResearchArtifactSerializer.Timestamp(record.EvaluationAsOfUtc));
        writer.WriteString("createdAtUtc", A1ResearchArtifactSerializer.Timestamp(record.CreatedAtUtc));
        WriteNullableTimestamp(writer, "startedAtUtc", record.StartedAtUtc);
        WriteNullableTimestamp(writer, "completedAtUtc", record.CompletedAtUtc);
        WriteNullableString(writer, "artifactReference", record.ArtifactReference);
        WriteNullableString(writer, "failure", record.Failure);
        writer.WriteStartArray("warnings");
        foreach (string warning in record.Warnings) writer.WriteStringValue(warning);
        writer.WriteEndArray();
        writer.WriteEndObject();
    });

    private static byte[] SerializeManifest(
        A1ResearchExecutionRecord execution,
        A1ResearchExperimentSpecification specification,
        IReadOnlyDictionary<string, byte[]> artifacts,
        DateTimeOffset completedAtUtc,
        string runtimeDescription,
        string aetherionVersion,
        DateTimeOffset forecastSnapshotRetrievedAtUtc,
        DateTimeOffset outcomeSnapshotRetrievedAtUtc) => A1ResearchArtifactSerializer.Write(writer =>
    {
        A1ResearchArtifactSerializer.Header(writer, ManifestSchema, 1);
        writer.WriteString("executionId", execution.ExecutionId);
        writer.WriteString("experimentFingerprint", specification.Fingerprint.Value);
        writer.WriteString("executionStatus", A1ResearchExecutionStatus.Completed.ToString());
        writer.WriteString("createdAtUtc", A1ResearchArtifactSerializer.Timestamp(execution.CreatedAtUtc));
        writer.WriteString("startedAtUtc", A1ResearchArtifactSerializer.Timestamp(execution.StartedAtUtc!.Value));
        writer.WriteString("completedAtUtc", A1ResearchArtifactSerializer.Timestamp(completedAtUtc));
        writer.WriteString("forecastSnapshotRetrievedAtUtc", A1ResearchArtifactSerializer.Timestamp(forecastSnapshotRetrievedAtUtc));
        writer.WriteString("outcomeSnapshotRetrievedAtUtc", A1ResearchArtifactSerializer.Timestamp(outcomeSnapshotRetrievedAtUtc));
        writer.WriteString("marketDataFingerprint", specification.MarketDataFingerprint.Value);
        writer.WriteString("outcomeSnapshotFingerprint", specification.OutcomeSnapshotFingerprint.Value);
        writer.WriteString("instrumentId", specification.InstrumentId);
        writer.WriteString("adjustmentPolicy", specification.AdjustmentPolicy.ToString());
        WriteNullableString(writer, "providerAdjustmentDescription", specification.ProviderAdjustmentDescription);
        writer.WriteString("sourceId", specification.SourceId);
        WriteNullableString(writer, "datasetId", specification.DatasetId);
        writer.WriteString("datasetVersion", specification.DatasetVersion);
        writer.WriteString("outcomeSourceId", specification.OutcomeSourceId);
        WriteNullableString(writer, "outcomeDatasetId", specification.OutcomeDatasetId);
        writer.WriteString("outcomeDatasetVersion", specification.OutcomeDatasetVersion);
        WriteNullableString(writer, "outcomeAdjustmentMetadata", specification.OutcomeAdjustmentMetadata);
        writer.WriteString("calendarIdentifier", specification.CalendarIdentifier);
        writer.WriteString("calendarVersion", specification.CalendarVersion);
        A1ResearchArtifactSerializer.WriteConfiguration(writer, "calendarConfiguration", specification.CalendarConfiguration);
        writer.WriteString("sessionPolicyVersion", specification.SessionPolicyVersion);
        writer.WritePropertyName("algorithmIdentities");
        using (JsonDocument canonicalSpecification = JsonDocument.Parse(specification.CanonicalJson))
        {
            canonicalSpecification.RootElement.GetProperty("algorithmIdentities").WriteTo(writer);
        }

        writer.WritePropertyName("walkForward");
        using (JsonDocument walkForward = JsonDocument.Parse(specification.CanonicalJson))
        {
            walkForward.RootElement.GetProperty("walkForward").WriteTo(writer);
            writer.WritePropertyName("evaluationPolicy");
            walkForward.RootElement.GetProperty("evaluationPolicy").WriteTo(writer);
        }
        writer.WriteString("evaluationAsOfUtc", A1ResearchArtifactSerializer.Timestamp(specification.EvaluationAsOfUtc));
        writer.WriteStartObject("runtime");
        writer.WriteString("aetherionVersion", aetherionVersion);
        writer.WriteString("framework", runtimeDescription);
        writer.WriteString("os", System.Runtime.InteropServices.RuntimeInformation.OSDescription);
        writer.WriteString("architecture", System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString());
        writer.WriteEndObject();
        writer.WriteStartArray("models");
        foreach (A1ResearchModelSpecification model in specification.Models)
        {
            writer.WriteStartObject();
            writer.WriteString("modelIdentifier", model.Identity.ModelIdentifier);
            writer.WriteString("modelVersion", model.Identity.ModelVersion);
            if (model.Identity.ImplementationMetadata is null)
            {
                writer.WriteNull("implementationMetadata");
            }
            else
            {
                A1ResearchArtifactSerializer.WriteConfiguration(writer, "implementationMetadata", model.Identity.ImplementationMetadata);
            }

            A1ResearchArtifactSerializer.WriteConfiguration(writer, "configuration", model.Configuration);
            if (model.Seed.HasValue) writer.WriteNumber("seed", model.Seed.Value); else writer.WriteNull("seed");
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("artifactInventory");
        foreach (string name in ArtifactNames)
        {
            writer.WriteStartObject();
            writer.WriteString("name", name);
            (string schemaId, int schemaVersion) = ArtifactSchema(name);
            writer.WriteString("schemaId", schemaId);
            writer.WriteNumber("schemaVersion", schemaVersion);
            writer.WriteString("sha256", Checksum(artifacts[name]));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("knownLimitations");
        writer.WriteStringValue("Floating-point results are supported-runtime reproducible, not guaranteed bitwise identical across all platforms.");
        writer.WriteStringValue("Historical revisions and source availability truth are limited to the supplied snapshots and provenance.");
        writer.WriteStringValue("Local JSON publication is same-process coordinated and does not provide a multi-file transaction or cross-process locking.");
        writer.WriteEndArray();
        writer.WriteEndObject();
    });

    private static Dictionary<string, string> ValidateManifest(byte[] bytes, string executionId, A1ResearchExperimentFingerprint fingerprint)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            ValidateProperties(root, ManifestProperties, "A1 artifact manifest", OptionalManifestProperties);
            if (GetString(root, "artifactSchema") != ManifestSchema || GetInt(root, "schemaVersion") != 1)
            {
                throw new UnsupportedA1ResearchSchemaException("A1 artifact manifest", GetInt(root, "schemaVersion"));
            }

            if (GetString(root, "executionId") != executionId
                || GetString(root, "experimentFingerprint") != fingerprint.Value
                || GetString(root, "executionStatus") != A1ResearchExecutionStatus.Completed.ToString())
            {
                throw new CorruptA1ResearchArtifactException("A1 artifact manifest identity or completion status does not match the execution record.");
            }

            Dictionary<string, string> inventory = new(StringComparer.Ordinal);
            JsonElement rows = GetProperty(root, "artifactInventory");
            if (rows.ValueKind != JsonValueKind.Array)
            {
                throw new CorruptA1ResearchArtifactException("A1 artifact inventory must be an array.");
            }

            foreach (JsonElement row in rows.EnumerateArray())
            {
                ValidateProperties(row, ["name", "schemaId", "schemaVersion", "sha256"], "A1 artifact inventory row");
                (string expectedSchema, int expectedVersion) = ArtifactSchema(GetString(row, "name"));
                if (GetString(row, "schemaId") != expectedSchema || GetInt(row, "schemaVersion") != expectedVersion)
                {
                    throw new UnsupportedA1ResearchSchemaException(GetString(row, "name"), GetInt(row, "schemaVersion"));
                }

                if (!inventory.TryAdd(GetString(row, "name"), GetString(row, "sha256")))
                {
                    throw new CorruptA1ResearchArtifactException("A1 artifact inventory contains duplicate names.");
                }
            }

            if (!inventory.Keys.Order(StringComparer.Ordinal).SequenceEqual(ArtifactNames.Order(StringComparer.Ordinal), StringComparer.Ordinal))
            {
                throw new CorruptA1ResearchArtifactException("A1 artifact inventory is incomplete or contains unknown artifacts.");
            }

            return inventory;
        }
        catch (A1ResearchStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            throw new CorruptA1ResearchArtifactException("A1 artifact manifest is malformed.", exception);
        }
    }

    private static void ValidateArtifact(byte[] bytes, string name, string executionId, A1ResearchExperimentFingerprint fingerprint)
    {
        string[] properties = name switch
        {
            "specification.json" => ["artifactSchema", "schemaVersion", "experimentFingerprint", "specification"],
            "forecasts.json" => ["artifactSchema", "schemaVersion", "executionId", "experimentFingerprint", "snapshotContentFingerprint", "instrumentId", "rows"],
            "evaluation.json" => ["artifactSchema", "schemaVersion", "executionId", "experimentFingerprint", "evaluationAsOfUtc", "outcomeSnapshotContentFingerprint", "outcomeSnapshotContentIdenticalToForecastSnapshot", "evaluationStatus", "evaluationPolicy", "rows", "diagnostics"],
            "metrics.json" => ["artifactSchema", "schemaVersion", "executionId", "experimentFingerprint", "evaluationStatus", "groups", "diagnostics"],
            _ => throw new CorruptA1ResearchArtifactException($"Unknown A1 artifact '{name}'.")
        };
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            ValidateProperties(root, properties, name);
            (string expectedSchema, int expectedVersion) = ArtifactSchema(name);
            if (GetString(root, "artifactSchema") != expectedSchema || GetInt(root, "schemaVersion") != expectedVersion)
            {
                throw new UnsupportedA1ResearchSchemaException(name, GetInt(root, "schemaVersion"));
            }

            if (GetString(root, "experimentFingerprint") != fingerprint.Value
                || (name != "specification.json" && GetString(root, "executionId") != executionId))
            {
                throw new CorruptA1ResearchArtifactException($"A1 artifact '{name}' identity does not match the execution record.");
            }

            if (name == "specification.json")
            {
                JsonElement specification = root.GetProperty("specification");
                if (GetInt(specification, "specificationSchemaVersion") != 1
                    || GetString(specification, "fingerprintSchema") != A1ResearchExperimentFingerprint.SchemaIdentifier)
                {
                    throw new UnsupportedA1ResearchSchemaException("A1 research specification", GetInt(specification, "specificationSchemaVersion"));
                }
            }
        }
        catch (A1ResearchStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or FormatException)
        {
            throw new CorruptA1ResearchArtifactException($"A1 artifact '{name}' is malformed or violates its schema.", exception);
        }
    }

    private static (string SchemaId, int SchemaVersion) ArtifactSchema(string name) => name switch
    {
        "specification.json" => ("aetherion.a1.specification", 1),
        "forecasts.json" => ("aetherion.a1.forecasts", 1),
        "evaluation.json" => ("aetherion.a1.evaluation", 1),
        "metrics.json" => ("aetherion.a1.metrics", 1),
        _ => throw new CorruptA1ResearchArtifactException($"Unknown A1 artifact '{name}'.")
    };

    private static async Task WriteAtomicAsync(string destination, byte[] content, CancellationToken cancellationToken)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await WriteNewFileAsync(temporary, content, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static async Task WriteNewFileAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<byte[]> ReadBoundedFileAsync(string path, CancellationToken cancellationToken)
    {
        FileInfo info = new(path);
        if (!info.Exists)
        {
            throw new FileNotFoundException("A1 store file is missing.", path);
        }

        if (info.Length > MaximumArtifactBytes)
        {
            throw new CorruptA1ResearchArtifactException($"A1 file exceeds the {MaximumArtifactBytes} byte limit.");
        }

        return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
    }

    private static byte[] SerializeExecutionPlaceholder() => [];

    private static string Checksum(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void ValidateProperties(JsonElement element, string[] expected, string description, string[]? optional = null)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new CorruptA1ResearchExecutionException($"{description} must be a JSON object.");
        }

        HashSet<string> expectedSet = new(expected, StringComparer.Ordinal);
        HashSet<string> allowedSet = new(expected, StringComparer.Ordinal);
        if (optional is not null)
        {
            allowedSet.UnionWith(optional);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name) || !allowedSet.Contains(property.Name))
            {
                throw new CorruptA1ResearchExecutionException($"{description} contains duplicate or unknown property '{property.Name}'.");
            }
        }

        if (!expectedSet.IsSubsetOf(seen))
        {
            throw new CorruptA1ResearchExecutionException($"{description} is missing required properties.");
        }
    }

    private static JsonElement GetProperty(JsonElement parent, string name) => parent.TryGetProperty(name, out JsonElement value)
        ? value
        : throw new CorruptA1ResearchExecutionException($"A1 record is missing '{name}'.");

    private static string GetString(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new CorruptA1ResearchExecutionException($"A1 field '{name}' must be a nonempty string.");
    }

    private static string? GetNullableString(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : GetString(parent, name);
    }

    private static int GetInt(JsonElement parent, string name) => GetProperty(parent, name).TryGetInt32(out int value)
        ? value
        : throw new CorruptA1ResearchExecutionException($"A1 field '{name}' must be an integer.");

    private static DateOnly ParseDate(string value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
        && date != default ? date : throw new CorruptA1ResearchExecutionException("A1 execution date is not yyyy-MM-dd.");

    private static DateTimeOffset ParseTimestamp(string value) => DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset result)
        && result != default && result.Offset == TimeSpan.Zero ? result : throw new CorruptA1ResearchExecutionException("A1 execution timestamp is not canonical UTC.");

    private static DateTimeOffset? GetNullableTimestamp(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        return value.ValueKind == JsonValueKind.Null ? null : ParseTimestamp(GetString(parent, name));
    }

    private static ImmutableArray<string> GetArrayStrings(JsonElement parent, string name)
    {
        JsonElement value = GetProperty(parent, name);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new CorruptA1ResearchExecutionException($"A1 field '{name}' must be an array.");
        }

        ImmutableArray<string>.Builder items = ImmutableArray.CreateBuilder<string>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                throw new CorruptA1ResearchExecutionException($"A1 field '{name}' must contain nonempty strings.");
            }

            items.Add(item.GetString()!);
        }

        return items.ToImmutable();
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null) writer.WriteNull(name); else writer.WriteString(name, value);
    }

    private static void WriteNullableTimestamp(Utf8JsonWriter writer, string name, DateTimeOffset? value)
    {
        if (value.HasValue) writer.WriteString(name, A1ResearchArtifactSerializer.Timestamp(value.Value)); else writer.WriteNull(name);
    }

    private static string? GetNullableStringRaw(JsonElement parent, string name) => GetNullableString(parent, name);
}

public sealed record A1StoredResearchArtifacts(
    A1ResearchExecutionRecord Execution,
    ImmutableDictionary<string, byte[]> Artifacts,
    byte[] Manifest);

public class A1ResearchStoreException : IOException
{
    public A1ResearchStoreException(string message, Exception? innerException = null) : base(message, innerException) { }
}

public sealed class A1ResearchStoreConcurrencyException(string message) : A1ResearchStoreException(message);
public sealed class A1ResearchExecutionNotFoundException(string message, Exception? innerException = null) : A1ResearchStoreException(message, innerException);
public sealed class CorruptA1ResearchExecutionException(string message, Exception? innerException = null) : A1ResearchStoreException(message, innerException);
public sealed class CorruptA1ResearchArtifactException(string message, Exception? innerException = null) : A1ResearchStoreException(message, innerException);
public sealed class UnsupportedA1ResearchSchemaException(string artifact, int schemaVersion) : A1ResearchStoreException($"{artifact} schema version {schemaVersion} is not supported.");
