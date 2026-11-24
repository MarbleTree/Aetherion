using System.Globalization;
using System.Text;
using System.Text.Json;
using Aetherion.Application.Contracts;
using Aetherion.Application.Storage;
using Aetherion.Research.Contracts;

namespace Aetherion.Application.Research;

public enum ResearchExportFormat
{
    Json,
    Csv
}

public sealed class ResearchExportService
{
    private const int ContentSchemaVersion = 1;
    private const int AuditSchemaVersion = 1;
    private readonly string storageDirectory;
    private readonly IExperimentExecutionStore executionStore;
    private readonly IResearchResultArtifactStore resultArtifactStore;

    public ResearchExportService(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        if (!Path.IsPathFullyQualified(storageDirectory))
        {
            throw new ArgumentException("Storage directory must be an absolute path.", nameof(storageDirectory));
        }

        this.storageDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storageDirectory));
        executionStore = new JsonFileExperimentExecutionStore(this.storageDirectory);
        resultArtifactStore = new JsonResearchResultArtifactStore(this.storageDirectory);
    }

    public async Task ExportContentAsync(
        ExperimentExecutionId executionId,
        ResearchExportFormat format,
        string outputPath,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format));
        }

        (ExperimentExecutionRecord record, ResearchResultArtifact artifact) =
            await LoadCompletedResultAsync(executionId, cancellationToken).ConfigureAwait(false);
        byte[] content = format switch
        {
            ResearchExportFormat.Json => SerializeContentJson(artifact),
            ResearchExportFormat.Csv => SerializeContentCsv(artifact),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        await PublishAsync(outputPath, content, overwrite, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExportAuditJsonAsync(
        ExperimentExecutionId executionId,
        string outputPath,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        ExperimentExecutionRecord record = await executionStore.GetAsync(executionId, cancellationToken).ConfigureAwait(false);
        ResearchResultArtifact? artifact = null;
        if (record.Status == ExperimentExecutionStatus.Completed)
        {
            artifact = await LoadResultArtifactAsync(record, cancellationToken).ConfigureAwait(false);
        }

        byte[] content = SerializeAuditJson(record, artifact);
        await PublishAsync(outputPath, content, overwrite, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(ExperimentExecutionRecord Record, ResearchResultArtifact Artifact)> LoadCompletedResultAsync(
        ExperimentExecutionId executionId,
        CancellationToken cancellationToken)
    {
        ExperimentExecutionRecord record = await executionStore.GetAsync(executionId, cancellationToken).ConfigureAwait(false);
        if (record.Status != ExperimentExecutionStatus.Completed)
        {
            throw new ResearchResultArtifactException($"Execution {executionId} is {record.Status}; only completed executions can be exported as research content.");
        }

        ResearchResultArtifact artifact = await LoadResultArtifactAsync(record, cancellationToken).ConfigureAwait(false);
        return (record, artifact);
    }

    private async Task<ResearchResultArtifact> LoadResultArtifactAsync(
        ExperimentExecutionRecord record,
        CancellationToken cancellationToken)
    {
        string[] references = record.ArtifactReferences.Where(value =>
            value.StartsWith("result-", StringComparison.Ordinal)
            && value.EndsWith(".json", StringComparison.Ordinal))
            .ToArray();
        if (references.Length != 1)
        {
            throw new ResearchResultArtifactException("Execution record does not reference exactly one result artifact.");
        }

        ResearchResultArtifact artifact = await resultArtifactStore.GetAsync(
            references[0],
            record.ExecutionId,
            cancellationToken).ConfigureAwait(false);
        if (artifact.SpecificationFingerprint != record.SpecificationFingerprint
            || artifact.SnapshotContentFingerprint != record.Manifest.SnapshotContentFingerprint
            || artifact.ModelIdentifier != record.Manifest.ModelIdentifier
            || artifact.ModelVersion != record.Manifest.ModelVersion)
        {
            throw new CorruptResearchResultArtifactException("Result artifact identities do not match the execution record.");
        }

        return artifact;
    }

    private static byte[] SerializeContentJson(ResearchResultArtifact artifact)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", ContentSchemaVersion);
            writer.WriteString("exportType", "research-content");
            writer.WriteString("specificationFingerprint", artifact.SpecificationFingerprint.Value);
            writer.WriteString("snapshotContentFingerprint", artifact.SnapshotContentFingerprint.Value);
            writer.WriteString("instrumentId", artifact.InstrumentId);
            writer.WriteNumber("specificationSchemaVersion", artifact.SpecificationSchemaVersion);
            writer.WriteNumber("configurationSchemaVersion", artifact.ConfigurationSchemaVersion);
            writer.WriteString("modelIdentifier", artifact.ModelIdentifier);
            writer.WriteString("modelVersion", artifact.ModelVersion);
            WriteConfiguration(writer, "modelConfiguration", artifact.ModelConfiguration.CanonicalJson);
            WriteConfiguration(writer, "evaluationConfiguration", artifact.EvaluationConfiguration.CanonicalJson);
            if (artifact.RandomSeed.HasValue)
            {
                writer.WriteNumber("randomSeed", artifact.RandomSeed.Value);
            }
            else
            {
                writer.WriteNull("randomSeed");
            }

            writer.WriteBoolean("isPredictiveModel", false);
            writer.WriteString("scaffoldDesignation", ResearchResultArtifact.ScaffoldDesignation);
            writer.WriteString("originSession", ResearchCanonicalFormat.FormatDate(artifact.OriginSession));
            writer.WriteStartArray("forecasts");
            foreach (ResearchResultForecast forecast in artifact.Forecasts.OrderBy(value => value.HorizonTradingSessions))
            {
                writer.WriteStartObject();
                writer.WriteNumber("horizonTradingSessions", forecast.HorizonTradingSessions);
                writer.WriteString("originSession", ResearchCanonicalFormat.FormatDate(forecast.OriginSession));
                writer.WriteString("targetSession", ResearchCanonicalFormat.FormatDate(forecast.TargetSession));
                writer.WritePropertyName("predictedAdjustedClose");
                writer.WriteRawValue(ResearchCanonicalFormat.FormatDecimal(forecast.PredictedAdjustedClose));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static byte[] SerializeContentCsv(ResearchResultArtifact artifact)
    {
        StringBuilder builder = new();
        AppendCsvRow(builder,
        [
            "specificationFingerprint",
            "snapshotContentFingerprint",
            "instrumentId",
            "modelIdentifier",
            "modelVersion",
            "horizonTradingSessions",
            "originSession",
            "targetSession",
            "predictedAdjustedClose",
            "isPredictiveModel"
        ]);
        foreach (ResearchResultForecast forecast in artifact.Forecasts.OrderBy(value => value.HorizonTradingSessions))
        {
            AppendCsvRow(builder,
            [
                artifact.SpecificationFingerprint.Value,
                artifact.SnapshotContentFingerprint.Value,
                artifact.InstrumentId,
                artifact.ModelIdentifier,
                artifact.ModelVersion,
                forecast.HorizonTradingSessions.ToString(CultureInfo.InvariantCulture),
                ResearchCanonicalFormat.FormatDate(forecast.OriginSession),
                ResearchCanonicalFormat.FormatDate(forecast.TargetSession),
                ResearchCanonicalFormat.FormatDecimal(forecast.PredictedAdjustedClose),
                "false"
            ]);
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(builder.ToString());
    }

    private static byte[] SerializeAuditJson(ExperimentExecutionRecord record, ResearchResultArtifact? artifact)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", AuditSchemaVersion);
            writer.WriteString("exportType", "execution-audit");
            writer.WriteString("executionId", record.ExecutionId.ToString());
            writer.WriteString("specificationFingerprint", record.SpecificationFingerprint.Value);
            writer.WriteString("snapshotContentFingerprint", record.Manifest.SnapshotContentFingerprint.Value);
            writer.WriteString("status", record.Status.ToString());
            writer.WriteString("modelIdentifier", record.Manifest.ModelIdentifier);
            writer.WriteString("modelVersion", record.Manifest.ModelVersion);
            WriteNullableString(writer, "createdAtUtc", ResearchCanonicalFormat.FormatTimestamp(record.Manifest.CreatedAtUtc));
            WriteNullableString(writer, "startedAtUtc", record.StartedAtUtc is { } started
                ? ResearchCanonicalFormat.FormatTimestamp(started)
                : null);
            WriteNullableString(writer, "completedAtUtc", record.CompletedAtUtc is { } completed
                ? ResearchCanonicalFormat.FormatTimestamp(completed)
                : null);
            writer.WriteNumber("revision", record.Revision);
            writer.WriteNumber("specificationSchemaVersion", record.Manifest.SpecificationSchemaVersion);
            writer.WriteNumber("configurationSchemaVersion", record.Manifest.ConfigurationSchemaVersion);
            writer.WriteString("aetherionVersion", record.Manifest.AetherionVersion);
            writer.WriteString("tensorSpacePackageName", record.Manifest.TensorSpacePackageName);
            writer.WriteString("tensorSpacePackageVersion", record.Manifest.TensorSpacePackageVersion);
            WriteNullableString(writer, "runtimeDescription", record.Manifest.RuntimeDescription);
            writer.WriteStartArray("warnings");
            foreach (string warning in record.Warnings)
            {
                writer.WriteStringValue(warning);
            }

            writer.WriteEndArray();
            if (record.FailureInformation is null)
            {
                writer.WriteNull("failure");
            }
            else
            {
                writer.WriteStartObject("failure");
                writer.WriteString("code", record.FailureInformation.Code);
                writer.WriteString("message", record.FailureInformation.Message);
                writer.WriteEndObject();
            }

            writer.WriteStartArray("artifactReferences");
            foreach (string reference in record.ArtifactReferences)
            {
                writer.WriteStringValue(reference);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("hasResultArtifact", artifact is not null);
            if (artifact is not null)
            {
                writer.WriteNumber("resultForecastCount", artifact.Forecasts.Length);
                writer.WriteBoolean("resultIsPredictiveModel", artifact.IsPredictiveModel);
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteConfiguration(Utf8JsonWriter writer, string name, string canonicalJson)
    {
        writer.WritePropertyName(name);
        using JsonDocument document = JsonDocument.Parse(canonicalJson);
        document.RootElement.WriteTo(writer);
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static void AppendCsvRow(StringBuilder builder, IEnumerable<string> values)
    {
        bool first = true;
        foreach (string value in values)
        {
            if (!first)
            {
                builder.Append(',');
            }

            first = false;
            if (value.IndexOfAny([',', '"', '\r', '\n']) >= 0)
            {
                builder.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
            else
            {
                builder.Append(value);
            }
        }

        builder.Append("\r\n");
    }

    private async Task PublishAsync(
        string outputPath,
        byte[] content,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(outputPath);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            throw new ResearchExportException("Export output path is invalid.", exception);
        }

        string relativeToStorage = Path.GetRelativePath(storageDirectory, fullPath);
        if (relativeToStorage == "."
            || (!Path.IsPathRooted(relativeToStorage)
                && relativeToStorage != ".."
                && !relativeToStorage.StartsWith($"..{Path.DirectorySeparatorChar}", PathComparison)))
        {
            throw new ResearchExportException("Export output cannot be placed inside the execution storage directory.");
        }

        string? parentDirectory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(parentDirectory) || string.IsNullOrEmpty(Path.GetFileName(fullPath)))
        {
            throw new ResearchExportException("Export output must identify a file path.");
        }

        string? temporaryPath = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(parentDirectory);
            if (!overwrite && File.Exists(fullPath))
            {
                throw new ResearchExportException("Export output already exists; pass --overwrite to replace it.");
            }

            temporaryPath = Path.Combine(parentDirectory, $".{Guid.NewGuid():N}.tmp");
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
            File.Move(temporaryPath, fullPath, overwrite);
            temporaryPath = null;
        }
        catch (ResearchExportException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ResearchExportException("Export could not be published to the requested path.", exception);
        }
        finally
        {
            if (temporaryPath is not null && File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static StringComparison PathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;
}

public sealed class ResearchExportException : IOException
{
    public ResearchExportException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
