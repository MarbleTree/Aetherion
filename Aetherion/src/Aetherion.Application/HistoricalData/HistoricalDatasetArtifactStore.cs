using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

public sealed class HistoricalDatasetArtifactStore
{
    private const long MaximumArtifactBytes = 128L * 1024 * 1024;
    private const int MaximumSourceBytes = CsvHistoricalMarketDataImporter.MaximumSourceBytes;
    private static readonly string[] ArtifactNames =
    [
        "source.csv",
        "specification.json",
        "normalized.json",
        "quality-report.json",
        "readiness.json"
    ];
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal);

    private readonly string importDirectory;
    private readonly string fullStorageDirectory;
    private readonly SemaphoreSlim gate;

    public HistoricalDatasetArtifactStore(string storageDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        if (!Path.IsPathFullyQualified(storageDirectory))
        {
            throw new ArgumentException("Historical-data storage directory must be an absolute path.", nameof(storageDirectory));
        }

        fullStorageDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storageDirectory));
        importDirectory = Path.Combine(fullStorageDirectory, "historical-data", "imports");
        gate = Gates.GetOrAdd(importDirectory, static _ => new SemaphoreSlim(1, 1));
    }

    public static string CreateImportId() => $"import-{Guid.NewGuid():N}";

    public async Task<HistoricalDatasetStoredImport> SaveAsync(
        string importId,
        DateTimeOffset importedAtUtc,
        ReadOnlyMemory<byte> sourceContent,
        HistoricalDatasetImportResult result,
        CancellationToken cancellationToken)
    {
        ValidateImportId(importId);
        ArgumentNullException.ThrowIfNull(result);
        ValidateUtc(importedAtUtc, nameof(importedAtUtc));
        if (sourceContent.Length > MaximumSourceBytes)
        {
            throw new HistoricalDatasetArtifactStoreException($"Source exceeds the {MaximumSourceBytes}-byte storage limit.");
        }

        string sourceSha256 = Hash(sourceContent.Span);
        if (!string.Equals(sourceSha256, result.SourceSha256, StringComparison.Ordinal))
        {
            throw new ArgumentException("Import result does not correspond to the supplied source bytes.", nameof(result));
        }

        Dictionary<string, byte[]> files = new(StringComparer.Ordinal)
        {
            ["source.csv"] = sourceContent.ToArray(),
            ["specification.json"] = HistoricalDatasetImportArtifactSerializer.SerializeSpecification(result.Specification),
            ["normalized.json"] = HistoricalDatasetImportArtifactSerializer.SerializeNormalized(result),
            ["quality-report.json"] = HistoricalDatasetImportArtifactSerializer.SerializeQuality(result),
            ["readiness.json"] = HistoricalDatasetImportArtifactSerializer.SerializeReadiness(result)
        };
        ImmutableArray<HistoricalArtifactChecksum> checksums = files
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => new HistoricalArtifactChecksum(item.Key, Hash(item.Value)))
            .ToImmutableArray();
        HistoricalImportManifest manifest = new(
            HistoricalDatasetImportArtifactSerializer.ManifestSchemaIdentifier,
            1,
            importId,
            importedAtUtc,
            CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
            sourceSha256,
            result.ResearchFingerprint.Value,
            checksums);
        byte[] manifestBytes = HistoricalDatasetImportArtifactSerializer.SerializeManifest(manifest);

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? stagingDirectory = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(importDirectory);
            string destination = Path.Combine(importDirectory, importId);
            if (Directory.Exists(destination) || File.Exists(destination))
            {
                throw new HistoricalDatasetArtifactStoreException($"Historical import '{importId}' already exists and is immutable.");
            }

            stagingDirectory = Path.Combine(importDirectory, $".{importId}.{Guid.NewGuid():N}.tmp");
            Directory.CreateDirectory(stagingDirectory);
            foreach ((string name, byte[] bytes) in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await WriteNewFileAsync(Path.Combine(stagingDirectory, name), bytes, cancellationToken).ConfigureAwait(false);
            }

            await WriteNewFileAsync(Path.Combine(stagingDirectory, "manifest.json"), manifestBytes, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stagingDirectory, destination);
            stagingDirectory = null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HistoricalDatasetArtifactStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new HistoricalDatasetArtifactStoreException("Historical import package could not be published.", exception);
        }
        finally
        {
            if (stagingDirectory is not null && Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }

            gate.Release();
        }

        return new HistoricalDatasetStoredImport(
            importId,
            importedAtUtc,
            result,
            files["normalized.json"].ToImmutableArray(),
            CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
            checksums);
    }

    public async Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken)
    {
        ValidateImportId(importId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string directory = Path.Combine(importDirectory, importId);
            byte[] manifestBytes = await ReadBoundedFileAsync(Path.Combine(directory, "manifest.json"), MaximumArtifactBytes, cancellationToken).ConfigureAwait(false);
            HistoricalImportManifest manifest = HistoricalDatasetImportArtifactSerializer.DeserializeManifest(manifestBytes);
            if (!string.Equals(manifest.ImportId, importId, StringComparison.Ordinal))
            {
                throw new CorruptHistoricalDatasetArtifactException("Manifest import ID does not match its directory.");
            }

            if (string.IsNullOrWhiteSpace(manifest.NormalizationAlgorithmId))
            {
                throw new CorruptHistoricalDatasetArtifactException("Manifest normalization algorithm identity is missing.");
            }

            if (!string.Equals(
                manifest.NormalizationAlgorithmId,
                CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier,
                StringComparison.Ordinal))
            {
                throw new UnsupportedHistoricalDatasetAlgorithmException(manifest.NormalizationAlgorithmId);
            }

            ValidateUtc(manifest.ImportedAtUtc, nameof(manifest.ImportedAtUtc));
            Dictionary<string, string> expectedChecksums = ValidateChecksums(manifest.ArtifactChecksums);
            Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
            foreach (string name in ArtifactNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                long limit = name == "source.csv" ? MaximumSourceBytes : MaximumArtifactBytes;
                byte[] content = await ReadBoundedFileAsync(Path.Combine(directory, name), limit, cancellationToken).ConfigureAwait(false);
                if (!expectedChecksums.TryGetValue(name, out string? expected)
                    || !string.Equals(Hash(content), expected, StringComparison.Ordinal))
                {
                    throw new CorruptHistoricalDatasetArtifactException($"Stored historical artifact '{name}' failed its checksum.");
                }

                files.Add(name, content);
            }

            HistoricalDatasetImportSpecification specification = HistoricalDatasetImportArtifactSerializer.DeserializeSpecification(files["specification.json"]);
            CsvHistoricalMarketDataImporter importer = new();
            HistoricalDatasetImportResult recomputed;
            try
            {
                recomputed = importer.Import(
                    specification,
                    HistoricalImportCalendarResolver.Resolve(specification),
                    files["source.csv"],
                    cancellationToken);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new CorruptHistoricalDatasetArtifactException("Stored import specification cannot be replayed.", exception);
            }

            HistoricalDatasetImportArtifactSerializer.ValidateNormalized(files["normalized.json"]);
            HistoricalDatasetImportArtifactSerializer.ValidateQuality(files["quality-report.json"]);
            HistoricalDatasetImportArtifactSerializer.ValidateAndMatchReadiness(files["readiness.json"], recomputed);
            EnsureArtifactMatches(files["specification.json"], HistoricalDatasetImportArtifactSerializer.SerializeSpecification(recomputed.Specification), "specification.json");
            EnsureArtifactMatches(files["normalized.json"], HistoricalDatasetImportArtifactSerializer.SerializeNormalized(recomputed), "normalized.json");
            EnsureArtifactMatches(files["quality-report.json"], HistoricalDatasetImportArtifactSerializer.SerializeQuality(recomputed), "quality-report.json");
            if (!string.Equals(manifest.SourceSha256, recomputed.SourceSha256, StringComparison.Ordinal)
                || !string.Equals(manifest.ResearchFingerprint, recomputed.ResearchFingerprint.Value, StringComparison.Ordinal))
            {
                throw new CorruptHistoricalDatasetArtifactException("Manifest source checksum or research fingerprint does not match replayed import content.");
            }

            return new HistoricalDatasetStoredImport(
                importId,
                manifest.ImportedAtUtc,
                recomputed,
                files["normalized.json"].ToImmutableArray(),
                manifest.NormalizationAlgorithmId,
                manifest.ArtifactChecksums.OrderBy(item => item.Name, StringComparer.Ordinal).ToImmutableArray());
        }
        catch (HistoricalDatasetArtifactStoreException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            throw new HistoricalDatasetArtifactStoreException($"Historical import '{importId}' could not be read or verified.", exception);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken)
    {
        string[] importIds;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!Directory.Exists(importDirectory))
            {
                return [];
            }

            importIds = Directory.EnumerateDirectories(importDirectory, "*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .Where(name => name is not null && IsImportId(name))
                .Select(name => name!)
                .Order(StringComparer.Ordinal)
                .ToArray();
        }
        finally
        {
            gate.Release();
        }

        ImmutableArray<HistoricalDatasetStoredImport>.Builder imports = ImmutableArray.CreateBuilder<HistoricalDatasetStoredImport>(importIds.Length);
        foreach (string id in importIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            imports.Add(await GetAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return imports
            .OrderBy(item => item.ImportedAtUtc)
            .ThenBy(item => item.ImportId, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public async Task ExportNormalizedAsync(
        string importId,
        string outputPath,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        string fullPath = Path.GetFullPath(outputPath);
        if (IsWithinStorage(fullPath))
        {
            throw new ArgumentException("Export path cannot modify the immutable historical-data store.", nameof(outputPath));
        }

        HistoricalDatasetStoredImport stored = await GetAsync(importId, cancellationToken).ConfigureAwait(false);
        string parent = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(parent);
        string temporaryPath = Path.Combine(parent, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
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
                await stream.WriteAsync(stored.NormalizedArtifact.ToArray(), cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullPath, overwrite);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public async Task<byte[]> GetVerifiedSourceCsvAsync(string importId, CancellationToken cancellationToken)
    {
        HistoricalDatasetStoredImport stored = await GetAsync(importId, cancellationToken).ConfigureAwait(false);
        string sourcePath = Path.Combine(importDirectory, importId, "source.csv");
        byte[] source = await ReadBoundedFileAsync(sourcePath, MaximumSourceBytes, cancellationToken).ConfigureAwait(false);
        string? expectedSha256 = stored.ArtifactChecksums
            .SingleOrDefault(item => string.Equals(item.Name, "source.csv", StringComparison.Ordinal))?.Sha256;
        if (expectedSha256 is null || !string.Equals(Hash(source), expectedSha256, StringComparison.Ordinal))
        {
            throw new CorruptHistoricalDatasetArtifactException("Stored original source CSV failed its checksum during export.");
        }

        return source;
    }

    private bool IsWithinStorage(string fullPath)
    {
        string relative = Path.GetRelativePath(fullStorageDirectory, fullPath);
        return !Path.IsPathRooted(relative)
            && relative != "."
            && relative != ".."
            && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static Dictionary<string, string> ValidateChecksums(ImmutableArray<HistoricalArtifactChecksum> checksums)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (HistoricalArtifactChecksum item in checksums)
        {
            if (item is null
                || string.IsNullOrEmpty(item.Name)
                || !ArtifactNames.Contains(item.Name, StringComparer.Ordinal)
                || string.IsNullOrEmpty(item.Sha256)
                || item.Sha256.Length != 64
                || item.Sha256.Any(character => !IsLowerHex(character))
                || !values.TryAdd(item.Name, item.Sha256))
            {
                throw new CorruptHistoricalDatasetArtifactException("Manifest has an invalid or duplicate artifact checksum entry.");
            }
        }

        if (!values.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(ArtifactNames))
        {
            throw new CorruptHistoricalDatasetArtifactException("Manifest does not checksum every required import artifact.");
        }

        return values;
    }

    private static async Task<byte[]> ReadBoundedFileAsync(string path, long maximumBytes, CancellationToken cancellationToken)
    {
        try
        {
            FileInfo file = new(path);
            if (!file.Exists)
            {
                throw new FileNotFoundException("Required historical import artifact is missing.", path);
            }

            if (file.Length > maximumBytes)
            {
                throw new CorruptHistoricalDatasetArtifactException($"Stored artifact exceeds the {maximumBytes}-byte size limit.");
            }

            byte[] content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            if (content.LongLength > maximumBytes)
            {
                throw new CorruptHistoricalDatasetArtifactException($"Stored artifact exceeds the {maximumBytes}-byte size limit.");
            }

            return content;
        }
        catch (CorruptHistoricalDatasetArtifactException)
        {
            throw;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        {
            throw new HistoricalDatasetArtifactStoreException("A required historical import artifact could not be read.", exception);
        }
    }

    private static async Task WriteNewFileAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void EnsureArtifactMatches(byte[] stored, byte[] expected, string name)
    {
        if (!stored.AsSpan().SequenceEqual(expected))
        {
            throw new CorruptHistoricalDatasetArtifactException($"Stored artifact '{name}' does not match deterministic replay.");
        }
    }

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static void ValidateImportId(string importId)
    {
        if (!IsImportId(importId))
        {
            throw new ArgumentException("Import ID must be an import-prefixed lowercase GUID.", nameof(importId));
        }
    }

    private static bool IsImportId(string? importId) => importId is not null
        && importId.StartsWith("import-", StringComparison.Ordinal)
        && Guid.TryParseExact(importId[7..], "N", out Guid value)
        && string.Equals(importId, $"import-{value:N}", StringComparison.Ordinal);

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default and UTC.", parameterName);
        }
    }

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}
