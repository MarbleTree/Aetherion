using System.Collections.Immutable;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

public sealed record HistoricalDatasetStoredImport(
    string ImportId,
    DateTimeOffset ImportedAtUtc,
    HistoricalDatasetImportResult Result,
    ImmutableArray<byte> NormalizedArtifact,
    string NormalizationAlgorithmId,
    ImmutableArray<HistoricalArtifactChecksum> ArtifactChecksums);

public sealed record HistoricalArtifactChecksum(string Name, string Sha256);

public class HistoricalDatasetArtifactStoreException : IOException
{
    public HistoricalDatasetArtifactStoreException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class CorruptHistoricalDatasetArtifactException : HistoricalDatasetArtifactStoreException
{
    public CorruptHistoricalDatasetArtifactException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

public sealed class UnsupportedHistoricalDatasetArtifactSchemaException : HistoricalDatasetArtifactStoreException
{
    public UnsupportedHistoricalDatasetArtifactSchemaException(string schemaId, int schemaVersion)
        : base($"Historical data artifact schema '{schemaId}' version {schemaVersion} is not supported.")
    {
        SchemaId = schemaId;
        SchemaVersion = schemaVersion;
    }

    public string SchemaId { get; }

    public int SchemaVersion { get; }
}

public sealed class UnsupportedHistoricalDatasetAlgorithmException : HistoricalDatasetArtifactStoreException
{
    public UnsupportedHistoricalDatasetAlgorithmException(string algorithmId)
        : base($"Historical data normalization algorithm '{algorithmId}' is not supported.")
    {
        AlgorithmId = algorithmId;
    }

    public string AlgorithmId { get; }
}
