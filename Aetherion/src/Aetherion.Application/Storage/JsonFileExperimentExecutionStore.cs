using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Aetherion.Application.Contracts;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Storage;

public sealed class JsonFileExperimentExecutionStore : IExperimentExecutionStore
{
    public const int CurrentStoreSchemaVersion = 1;

    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private const long MaximumStoredRecordBytes = 64 * 1024 * 1024;
    private static readonly StringComparer DirectoryComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DirectoryGates = new(DirectoryComparer);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string storageDirectory;
    private readonly SemaphoreSlim directoryGate;

    public JsonFileExperimentExecutionStore(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        if (!Path.IsPathFullyQualified(storageDirectory))
        {
            throw new ArgumentException("Storage directory must be an absolute path.", nameof(storageDirectory));
        }

        this.storageDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storageDirectory));
        directoryGate = DirectoryGates.GetOrAdd(this.storageDirectory, static _ => new SemaphoreSlim(1, 1));
    }

    public async Task SaveAsync(ExperimentExecutionRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Status != ExperimentExecutionStatus.Created || record.Revision != 0)
        {
            throw new ArgumentException("Only a new Created execution at revision zero can be saved.", nameof(record));
        }

        byte[] content = Serialize(record);
        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(storageDirectory);
            string destination = GetRecordPath(record.ExecutionId);
            if (File.Exists(destination))
            {
                throw new DuplicateExperimentExecutionException(record.ExecutionId);
            }

            await WriteAtomicallyAsync(destination, content, overwrite: false, record.ExecutionId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            directoryGate.Release();
        }
    }

    public async Task<ExperimentExecutionRecord> GetAsync(
        ExperimentExecutionId executionId,
        CancellationToken cancellationToken)
    {
        EnsureValidExecutionId(executionId);
        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string path = GetRecordPath(executionId);
            byte[] content = await ReadExistingRecordAsync(path, executionId, cancellationToken).ConfigureAwait(false);
            return Deserialize(content, executionId);
        }
        finally
        {
            directoryGate.Release();
        }
    }

    public async Task<ImmutableArray<ExperimentExecutionRecord>> ListBySpecificationFingerprintAsync(
        ExperimentSpecificationFingerprint specificationFingerprint,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(specificationFingerprint);
        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] paths;
            try
            {
                paths = Directory.GetFiles(storageDirectory, "*.json", SearchOption.TopDirectoryOnly);
            }
            catch (DirectoryNotFoundException)
            {
                return [];
            }

            List<ExperimentExecutionRecord> matching = [];
            Array.Sort(paths, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string fileName = Path.GetFileNameWithoutExtension(path);
                ExperimentExecutionId executionId;
                try
                {
                    executionId = ExperimentExecutionId.Parse(fileName);
                }
                catch (FormatException exception)
                {
                    throw new CorruptExperimentStoreRecordException("Store contains a JSON file with an invalid execution ID filename.", exception);
                }

                byte[] content = await ReadExistingRecordAsync(path, executionId, cancellationToken).ConfigureAwait(false);
                ExperimentExecutionRecord record = Deserialize(content, executionId);
                if (record.SpecificationFingerprint == specificationFingerprint)
                {
                    matching.Add(record);
                }
            }

            matching.Sort(static (left, right) => StringComparer.Ordinal.Compare(
                left.ExecutionId.ToString(),
                right.ExecutionId.ToString()));
            return matching.ToImmutableArray();
        }
        finally
        {
            directoryGate.Release();
        }
    }

    public async Task UpdateAsync(
        ExperimentExecutionRecord record,
        int expectedRevision,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        EnsureValidExecutionId(record.ExecutionId);
        if (expectedRevision < 0 || expectedRevision == int.MaxValue || record.Revision != expectedRevision + 1)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedRevision), "Updated record revision must be exactly one greater than a nonnegative expected revision.");
        }

        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string destination = GetRecordPath(record.ExecutionId);
            byte[] existingContent = await ReadExistingRecordAsync(destination, record.ExecutionId, cancellationToken).ConfigureAwait(false);
            ExperimentExecutionRecord existing = Deserialize(existingContent, record.ExecutionId);
            if (existing.Revision != expectedRevision)
            {
                throw new ExperimentExecutionConcurrencyException(record.ExecutionId, expectedRevision, existing.Revision);
            }

            if (!record.IsValidTransitionFrom(existing))
            {
                throw new InvalidOperationException("Execution update must preserve identity and apply one valid lifecycle transition.");
            }

            byte[] updatedContent = Serialize(record);
            await WriteAtomicallyAsync(destination, updatedContent, overwrite: true, record.ExecutionId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            directoryGate.Release();
        }
    }

    private string GetRecordPath(ExperimentExecutionId executionId) =>
        Path.Combine(storageDirectory, $"{executionId}.json");

    private static async Task<byte[]> ReadExistingRecordAsync(
        string path,
        ExperimentExecutionId executionId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (new FileInfo(path).Length > MaximumStoredRecordBytes)
            {
                throw new CorruptExperimentStoreRecordException(
                    $"Stored execution record exceeds the maximum supported size of {MaximumStoredRecordBytes} bytes.");
            }

            return await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            throw new ExperimentExecutionNotFoundException(executionId);
        }
        catch (DirectoryNotFoundException)
        {
            throw new ExperimentExecutionNotFoundException(executionId);
        }
    }

    private static void EnsureValidExecutionId(ExperimentExecutionId executionId)
    {
        if (executionId.Value == Guid.Empty)
        {
            throw new ArgumentException("Execution ID cannot be empty.", nameof(executionId));
        }
    }

    private static byte[] Serialize(ExperimentExecutionRecord record)
    {
        StoredExecutionDto dto = new()
        {
            SchemaVersion = CurrentStoreSchemaVersion,
            ExecutionId = record.ExecutionId.ToString(),
            SpecificationFingerprint = record.SpecificationFingerprint.Value,
            Manifest = ToDto(record.Manifest),
            Status = GetStatusIdentifier(record.Status),
            StartedAtUtc = FormatOptionalTimestamp(record.StartedAtUtc),
            CompletedAtUtc = FormatOptionalTimestamp(record.CompletedAtUtc),
            Failure = record.FailureInformation is null
                ? null
                : new StoredFailureDto { Code = record.FailureInformation.Code, Message = record.FailureInformation.Message },
            Warnings = record.Warnings.ToArray(),
            ArtifactReferences = record.ArtifactReferences.ToArray(),
            Revision = record.Revision
        };
        return JsonSerializer.SerializeToUtf8Bytes(dto, SerializerOptions);
    }

    private static StoredManifestDto ToDto(ExperimentReproducibilityManifest manifest) => new()
    {
        SpecificationFingerprint = manifest.SpecificationFingerprint.Value,
        SnapshotContentFingerprint = manifest.SnapshotContentFingerprint.Value,
        ModelIdentifier = manifest.ModelIdentifier,
        ModelVersion = manifest.ModelVersion,
        SpecificationSchemaVersion = manifest.SpecificationSchemaVersion,
        ConfigurationSchemaVersion = manifest.ConfigurationSchemaVersion,
        RandomSeed = manifest.RandomSeed,
        AetherionVersion = manifest.AetherionVersion,
        TensorSpacePackageName = manifest.TensorSpacePackageName,
        TensorSpacePackageVersion = manifest.TensorSpacePackageVersion,
        CreatedAtUtc = CanonicalJsonTimestamp(manifest.CreatedAtUtc),
        RuntimeDescription = manifest.RuntimeDescription
    };

    private static ExperimentExecutionRecord Deserialize(byte[] content, ExperimentExecutionId expectedId)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content);
        }
        catch (JsonException exception)
        {
            throw new CorruptExperimentStoreRecordException("Stored experiment execution JSON is malformed.", exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("schemaVersion", out JsonElement schemaVersionElement)
                || !schemaVersionElement.TryGetInt32(out int schemaVersion))
            {
                throw new CorruptExperimentStoreRecordException("Stored execution record has no valid schemaVersion.");
            }

            if (schemaVersion != CurrentStoreSchemaVersion)
            {
                throw new UnsupportedExperimentStoreSchemaException(schemaVersion);
            }
        }

        try
        {
            StoredExecutionDto dto = JsonSerializer.Deserialize<StoredExecutionDto>(content, SerializerOptions)
                ?? throw new CorruptExperimentStoreRecordException("Stored execution record is empty.");
            if (dto.ExecutionId is null || ExperimentExecutionId.Parse(dto.ExecutionId) != expectedId)
            {
                throw new CorruptExperimentStoreRecordException("Stored execution ID does not match its filename.");
            }

            if (dto.Warnings is null || dto.ArtifactReferences is null)
            {
                throw new CorruptExperimentStoreRecordException("Stored execution record is missing warnings or artifactReferences.");
            }

            ExperimentSpecificationFingerprint specificationFingerprint = new(Require(dto.SpecificationFingerprint, "specificationFingerprint"));
            ExperimentReproducibilityManifest manifest = FromDto(dto.Manifest);
            return new ExperimentExecutionRecord(
                expectedId,
                specificationFingerprint,
                manifest,
                ParseStatus(Require(dto.Status, "status")),
                ParseOptionalTimestamp(dto.StartedAtUtc),
                ParseOptionalTimestamp(dto.CompletedAtUtc),
                dto.Failure is null ? null : new ExperimentFailureInformation(Require(dto.Failure.Code, "failure.code"), Require(dto.Failure.Message, "failure.message")),
                dto.Warnings,
                dto.ArtifactReferences,
                dto.Revision);
        }
        catch (CorruptExperimentStoreRecordException)
        {
            throw;
        }
        catch (UnsupportedExperimentStoreSchemaException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException or OverflowException or InvalidOperationException)
        {
            throw new CorruptExperimentStoreRecordException("Stored execution record violates the persisted schema or lifecycle contract.", exception);
        }
    }

    private static ExperimentReproducibilityManifest FromDto(StoredManifestDto? dto)
    {
        if (dto is null)
        {
            throw new CorruptExperimentStoreRecordException("Stored execution record has no reproducibility manifest.");
        }

        return new ExperimentReproducibilityManifest(
            new ExperimentSpecificationFingerprint(Require(dto.SpecificationFingerprint, "manifest.specificationFingerprint")),
            new SnapshotContentFingerprint(Require(dto.SnapshotContentFingerprint, "manifest.snapshotContentFingerprint")),
            Require(dto.ModelIdentifier, "manifest.modelIdentifier"),
            Require(dto.ModelVersion, "manifest.modelVersion"),
            dto.SpecificationSchemaVersion,
            dto.ConfigurationSchemaVersion,
            dto.RandomSeed,
            Require(dto.AetherionVersion, "manifest.aetherionVersion"),
            Require(dto.TensorSpacePackageName, "manifest.tensorSpacePackageName"),
            Require(dto.TensorSpacePackageVersion, "manifest.tensorSpacePackageVersion"),
            ParseTimestamp(Require(dto.CreatedAtUtc, "manifest.createdAtUtc")),
            dto.RuntimeDescription);
    }

    private static string Require(string? value, string fieldName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new CorruptExperimentStoreRecordException($"Stored execution record is missing '{fieldName}'.")
            : value;
    }

    private static string? FormatOptionalTimestamp(DateTimeOffset? timestamp) =>
        timestamp.HasValue ? CanonicalJsonTimestamp(timestamp.Value) : null;

    private static string CanonicalJsonTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset? ParseOptionalTimestamp(string? value) =>
        value is null ? null : ParseTimestamp(value);

    private static DateTimeOffset ParseTimestamp(string value)
    {
        if (!DateTimeOffset.TryParseExact(
            value,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset parsed))
        {
            throw new FormatException("Stored timestamp is not in canonical UTC format.");
        }

        return parsed;
    }

    private static string GetStatusIdentifier(ExperimentExecutionStatus status) => status switch
    {
        ExperimentExecutionStatus.Created => "created",
        ExperimentExecutionStatus.Running => "running",
        ExperimentExecutionStatus.Completed => "completed",
        ExperimentExecutionStatus.Failed => "failed",
        ExperimentExecutionStatus.Canceled => "canceled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported execution status.")
    };

    private static ExperimentExecutionStatus ParseStatus(string status) => status switch
    {
        "created" => ExperimentExecutionStatus.Created,
        "running" => ExperimentExecutionStatus.Running,
        "completed" => ExperimentExecutionStatus.Completed,
        "failed" => ExperimentExecutionStatus.Failed,
        "canceled" => ExperimentExecutionStatus.Canceled,
        _ => throw new FormatException("Stored execution status is not supported.")
    };

    private static async Task WriteAtomicallyAsync(
        string destination,
        byte[] content,
        bool overwrite,
        ExperimentExecutionId executionId,
        CancellationToken cancellationToken)
    {
        string directory = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (FileStream stream = new(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(temporaryPath, destination, overwrite);
            }
            catch (IOException exception) when (!overwrite && File.Exists(destination))
            {
                throw new DuplicateExperimentExecutionException(executionId, exception);
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private sealed class StoredExecutionDto
    {
        [JsonPropertyOrder(0)]
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonPropertyOrder(1)]
        [JsonPropertyName("executionId")]
        public string? ExecutionId { get; set; }

        [JsonPropertyOrder(2)]
        [JsonPropertyName("specificationFingerprint")]
        public string? SpecificationFingerprint { get; set; }

        [JsonPropertyOrder(3)]
        [JsonPropertyName("manifest")]
        public StoredManifestDto? Manifest { get; set; }

        [JsonPropertyOrder(4)]
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyOrder(5)]
        [JsonPropertyName("startedAtUtc")]
        public string? StartedAtUtc { get; set; }

        [JsonPropertyOrder(6)]
        [JsonPropertyName("completedAtUtc")]
        public string? CompletedAtUtc { get; set; }

        [JsonPropertyOrder(7)]
        [JsonPropertyName("failure")]
        public StoredFailureDto? Failure { get; set; }

        [JsonPropertyOrder(8)]
        [JsonPropertyName("warnings")]
        public string[]? Warnings { get; set; }

        [JsonPropertyOrder(9)]
        [JsonPropertyName("artifactReferences")]
        public string[]? ArtifactReferences { get; set; }

        [JsonPropertyOrder(10)]
        [JsonPropertyName("revision")]
        public int Revision { get; set; }
    }

    private sealed class StoredManifestDto
    {
        [JsonPropertyOrder(0)]
        [JsonPropertyName("specificationFingerprint")]
        public string? SpecificationFingerprint { get; set; }

        [JsonPropertyOrder(1)]
        [JsonPropertyName("snapshotContentFingerprint")]
        public string? SnapshotContentFingerprint { get; set; }

        [JsonPropertyOrder(2)]
        [JsonPropertyName("modelIdentifier")]
        public string? ModelIdentifier { get; set; }

        [JsonPropertyOrder(3)]
        [JsonPropertyName("modelVersion")]
        public string? ModelVersion { get; set; }

        [JsonPropertyOrder(4)]
        [JsonPropertyName("specificationSchemaVersion")]
        public int SpecificationSchemaVersion { get; set; }

        [JsonPropertyOrder(5)]
        [JsonPropertyName("configurationSchemaVersion")]
        public int ConfigurationSchemaVersion { get; set; }

        [JsonPropertyOrder(6)]
        [JsonPropertyName("randomSeed")]
        public long? RandomSeed { get; set; }

        [JsonPropertyOrder(7)]
        [JsonPropertyName("aetherionVersion")]
        public string? AetherionVersion { get; set; }

        [JsonPropertyOrder(8)]
        [JsonPropertyName("tensorSpacePackageName")]
        public string? TensorSpacePackageName { get; set; }

        [JsonPropertyOrder(9)]
        [JsonPropertyName("tensorSpacePackageVersion")]
        public string? TensorSpacePackageVersion { get; set; }

        [JsonPropertyOrder(10)]
        [JsonPropertyName("createdAtUtc")]
        public string? CreatedAtUtc { get; set; }

        [JsonPropertyOrder(11)]
        [JsonPropertyName("runtimeDescription")]
        public string? RuntimeDescription { get; set; }
    }

    private sealed class StoredFailureDto
    {
        [JsonPropertyOrder(0)]
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyOrder(1)]
        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}