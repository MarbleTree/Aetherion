using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

public interface IResearchResultArtifactStore
{
    Task<string> SaveAsync(ResearchResultArtifact artifact, CancellationToken cancellationToken);

    Task<ResearchResultArtifact> GetAsync(
        string artifactReference,
        ExperimentExecutionId expectedExecutionId,
        CancellationToken cancellationToken);
}

public sealed class JsonResearchResultArtifactStore : IResearchResultArtifactStore
{
    private const long MaximumArtifactBytes = 64 * 1024 * 1024;
    private static readonly StringComparer DirectoryComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DirectoryGates = new(DirectoryComparer);
    private static readonly string[] ArtifactProperties =
    [
        "schemaVersion",
        "executionId",
        "specificationFingerprint",
        "snapshotContentFingerprint",
        "instrumentId",
        "specificationSchemaVersion",
        "configurationSchemaVersion",
        "modelIdentifier",
        "modelVersion",
        "modelConfiguration",
        "evaluationConfiguration",
        "randomSeed",
        "scaffoldDesignation",
        "isPredictiveModel",
        "originSession",
        "forecasts"
    ];
    private static readonly string[] ForecastProperties =
    [
        "horizonTradingSessions",
        "originSession",
        "targetSession",
        "predictedAdjustedClose"
    ];

    private readonly string storageDirectory;
    private readonly SemaphoreSlim directoryGate;

    public JsonResearchResultArtifactStore(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        if (!Path.IsPathFullyQualified(storageDirectory))
        {
            throw new ArgumentException("Storage directory must be an absolute path.", nameof(storageDirectory));
        }

        this.storageDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storageDirectory));
        directoryGate = DirectoryGates.GetOrAdd(this.storageDirectory, static _ => new SemaphoreSlim(1, 1));
    }

    public async Task<string> SaveAsync(ResearchResultArtifact artifact, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        byte[] content = Serialize(artifact);
        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string destination = GetPath(artifact.ArtifactReference);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            if (File.Exists(destination))
            {
                throw new ResearchResultArtifactException("A result artifact for this execution already exists.");
            }

            await WriteAtomicallyAsync(destination, content, artifact.ArtifactReference, cancellationToken).ConfigureAwait(false);
            return artifact.ArtifactReference;
        }
        finally
        {
            directoryGate.Release();
        }
    }

    public async Task<ResearchResultArtifact> GetAsync(
        string artifactReference,
        ExperimentExecutionId expectedExecutionId,
        CancellationToken cancellationToken)
    {
        string expectedReference = $"result-{expectedExecutionId}.json";
        if (!string.Equals(artifactReference, expectedReference, StringComparison.Ordinal)
            || !string.Equals(Path.GetFileName(artifactReference), artifactReference, StringComparison.Ordinal))
        {
            throw new CorruptResearchResultArtifactException("Execution record contains an invalid result-artifact reference.");
        }

        await directoryGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] content;
            try
            {
                string path = GetPath(artifactReference);
                if (new FileInfo(path).Length > MaximumArtifactBytes)
                {
                    throw new CorruptResearchResultArtifactException(
                        $"Stored result artifact exceeds the maximum supported size of {MaximumArtifactBytes} bytes.");
                }

                content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            }
            catch (FileNotFoundException exception)
            {
                throw new ResearchResultArtifactException("The completed execution's result artifact is missing.", exception);
            }
            catch (DirectoryNotFoundException exception)
            {
                throw new ResearchResultArtifactException("The completed execution's result artifact is missing.", exception);
            }

            return Deserialize(content, expectedExecutionId);
        }
        finally
        {
            directoryGate.Release();
        }
    }

    private string GetPath(string reference) => Path.Combine(storageDirectory, "results", reference);

    private static byte[] Serialize(ResearchResultArtifact artifact)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", artifact.SchemaVersion);
            writer.WriteString("executionId", artifact.ExecutionId.ToString());
            writer.WriteString("specificationFingerprint", artifact.SpecificationFingerprint.Value);
            writer.WriteString("snapshotContentFingerprint", artifact.SnapshotContentFingerprint.Value);
            writer.WriteString("instrumentId", artifact.InstrumentId);
            writer.WriteNumber("specificationSchemaVersion", artifact.SpecificationSchemaVersion);
            writer.WriteNumber("configurationSchemaVersion", artifact.ConfigurationSchemaVersion);
            writer.WriteString("modelIdentifier", artifact.ModelIdentifier);
            writer.WriteString("modelVersion", artifact.ModelVersion);
            WriteConfiguration(writer, "modelConfiguration", artifact.ModelConfiguration);
            WriteConfiguration(writer, "evaluationConfiguration", artifact.EvaluationConfiguration);
            WriteNullableNumber(writer, "randomSeed", artifact.RandomSeed);
            writer.WriteString("scaffoldDesignation", ResearchResultArtifact.ScaffoldDesignation);
            writer.WriteBoolean("isPredictiveModel", false);
            writer.WriteString("originSession", FormatDate(artifact.OriginSession));
            writer.WriteStartArray("forecasts");
            foreach (ResearchResultForecast forecast in artifact.Forecasts)
            {
                writer.WriteStartObject();
                writer.WriteNumber("horizonTradingSessions", forecast.HorizonTradingSessions);
                writer.WriteString("originSession", FormatDate(forecast.OriginSession));
                writer.WriteString("targetSession", FormatDate(forecast.TargetSession));
                writer.WritePropertyName("predictedAdjustedClose");
                writer.WriteRawValue(FormatDecimal(forecast.PredictedAdjustedClose));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static ResearchResultArtifact Deserialize(byte[] content, ExperimentExecutionId expectedExecutionId)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content);
        }
        catch (JsonException exception)
        {
            throw new CorruptResearchResultArtifactException("Stored result artifact is malformed JSON.", exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("schemaVersion", out JsonElement schemaElement)
                || !schemaElement.TryGetInt32(out int schemaVersion))
            {
                throw new CorruptResearchResultArtifactException("Stored result artifact must have an integer schemaVersion.");
            }

            if (schemaVersion != ResearchResultArtifact.CurrentSchemaVersion)
            {
                throw new UnsupportedResearchResultArtifactSchemaException(schemaVersion);
            }

            ValidateProperties(root, ArtifactProperties, "result artifact");

            try
            {
                ExperimentExecutionId executionId = ExperimentExecutionId.Parse(GetString(root, "executionId"));
                if (executionId != expectedExecutionId)
                {
                    throw new CorruptResearchResultArtifactException("Result artifact execution ID does not match its stored filename.");
                }

                if (!string.Equals(GetString(root, "scaffoldDesignation"), ResearchResultArtifact.ScaffoldDesignation, StringComparison.Ordinal)
                    || GetBoolean(root, "isPredictiveModel"))
                {
                    throw new CorruptResearchResultArtifactException("Result artifact does not carry the required non-predictive scaffold designation.");
                }

                CanonicalJsonConfiguration modelConfiguration = new(GetProperty(root, "modelConfiguration").GetRawText());
                CanonicalJsonConfiguration evaluationConfiguration = new(GetProperty(root, "evaluationConfiguration").GetRawText());
                ImmutableArray<ResearchResultForecast>.Builder forecasts = ImmutableArray.CreateBuilder<ResearchResultForecast>();
                JsonElement forecastsElement = GetProperty(root, "forecasts");
                if (forecastsElement.ValueKind != JsonValueKind.Array)
                {
                    throw new CorruptResearchResultArtifactException("Result artifact forecasts must be an array.");
                }

                foreach (JsonElement forecast in forecastsElement.EnumerateArray())
                {
                    ValidateProperties(forecast, ForecastProperties, "forecast row");
                    if (!GetProperty(forecast, "predictedAdjustedClose").TryGetDecimal(out decimal value))
                    {
                        throw new CorruptResearchResultArtifactException("Forecast value is not a decimal.");
                    }

                    forecasts.Add(new ResearchResultForecast(
                        GetInt32(forecast, "horizonTradingSessions"),
                        ParseDate(GetString(forecast, "originSession")),
                        ParseDate(GetString(forecast, "targetSession")),
                        value));
                }

                return new ResearchResultArtifact(
                    executionId,
                    new ExperimentSpecificationFingerprint(GetString(root, "specificationFingerprint")),
                    new SnapshotContentFingerprint(GetString(root, "snapshotContentFingerprint")),
                    GetString(root, "instrumentId"),
                    GetInt32(root, "specificationSchemaVersion"),
                    GetInt32(root, "configurationSchemaVersion"),
                    GetString(root, "modelIdentifier"),
                    GetString(root, "modelVersion"),
                    modelConfiguration,
                    evaluationConfiguration,
                    GetOptionalInt64(root, "randomSeed"),
                    ParseDate(GetString(root, "originSession")),
                    forecasts.ToImmutable());
            }
            catch (ResearchResultArtifactException)
            {
                throw;
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException or InvalidOperationException or OverflowException)
            {
                throw new CorruptResearchResultArtifactException("Stored result artifact violates its versioned schema.", exception);
            }
        }
    }

    private static void WriteConfiguration(Utf8JsonWriter writer, string propertyName, CanonicalJsonConfiguration configuration)
    {
        writer.WritePropertyName(propertyName);
        using JsonDocument document = JsonDocument.Parse(configuration.CanonicalJson);
        document.RootElement.WriteTo(writer);
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string propertyName, long? value)
    {
        if (value.HasValue)
        {
            writer.WriteNumber(propertyName, value.Value);
        }
        else
        {
            writer.WriteNull(propertyName);
        }
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatDecimal(decimal value)
    {
        return ResearchCanonicalFormat.FormatDecimal(value);
    }

    private static DateOnly ParseDate(string value)
    {
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            || date == default)
        {
            throw new FormatException("Stored date is not in yyyy-MM-dd format.");
        }

        return date;
    }

    private static void ValidateProperties(JsonElement element, string[] expected, string objectName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new CorruptResearchResultArtifactException($"Stored {objectName} must be an object.");
        }

        HashSet<string> expectedSet = new(expected, StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name) || !expectedSet.Contains(property.Name))
            {
                throw new CorruptResearchResultArtifactException($"Stored {objectName} has duplicate or unknown property '{property.Name}'.");
            }
        }

        if (!seen.SetEquals(expectedSet))
        {
            throw new CorruptResearchResultArtifactException($"Stored {objectName} is missing required properties.");
        }
    }

    private static JsonElement GetProperty(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement value))
        {
            throw new CorruptResearchResultArtifactException($"Stored result artifact is missing '{name}'.");
        }

        return value;
    }

    private static string GetString(JsonElement parent, string name)
    {
        JsonElement element = GetProperty(parent, name);
        return element.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(element.GetString())
            ? element.GetString()!
            : throw new CorruptResearchResultArtifactException($"Stored result artifact field '{name}' must be a nonempty string.");
    }

    private static int GetInt32(JsonElement parent, string name)
    {
        return GetProperty(parent, name).TryGetInt32(out int value)
            ? value
            : throw new CorruptResearchResultArtifactException($"Stored result artifact field '{name}' must be an integer.");
    }

    private static long? GetOptionalInt64(JsonElement parent, string name)
    {
        JsonElement element = GetProperty(parent, name);
        return element.ValueKind == JsonValueKind.Null
            ? null
            : element.TryGetInt64(out long value)
                ? value
                : throw new CorruptResearchResultArtifactException($"Stored result artifact field '{name}' must be an integer or null.");
    }

    private static bool GetBoolean(JsonElement parent, string name)
    {
        JsonElement element = GetProperty(parent, name);
        return element.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? element.GetBoolean()
            : throw new CorruptResearchResultArtifactException($"Stored result artifact field '{name}' must be a boolean.");
    }

    private static async Task WriteAtomicallyAsync(
        string destination,
        byte[] content,
        string reference,
        CancellationToken cancellationToken)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.tmp");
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
                File.Move(temporaryPath, destination, overwrite: false);
            }
            catch (IOException exception) when (File.Exists(destination))
            {
                throw new ResearchResultArtifactException($"Result artifact '{reference}' already exists.", exception);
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
}

public static class ResearchCanonicalFormat
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public static string FormatDecimal(decimal value)
    {
        string formatted = value.ToString(CultureInfo.InvariantCulture);
        int decimalPoint = formatted.IndexOf('.');
        if (decimalPoint < 0)
        {
            return formatted;
        }

        formatted = formatted.TrimEnd('0').TrimEnd('.');
        return formatted == "-0" ? "0" : formatted;
    }

    public static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture);
}

public class ResearchResultArtifactException : IOException
{
    public ResearchResultArtifactException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class CorruptResearchResultArtifactException : ResearchResultArtifactException
{
    public CorruptResearchResultArtifactException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class UnsupportedResearchResultArtifactSchemaException : ResearchResultArtifactException
{
    public UnsupportedResearchResultArtifactSchemaException(int schemaVersion)
        : base($"Research result artifact schema version {schemaVersion} is not supported.")
    {
        SchemaVersion = schemaVersion;
    }

    public int SchemaVersion { get; }
}
