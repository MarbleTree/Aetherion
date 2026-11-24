using System.Collections.Immutable;

namespace Aetherion.Application.HistoricalData;

internal sealed record HistoricalImportManifest(
    string SchemaId,
    int SchemaVersion,
    string ImportId,
    DateTimeOffset ImportedAtUtc,
    string NormalizationAlgorithmId,
    string SourceSha256,
    string ResearchFingerprint,
    ImmutableArray<HistoricalArtifactChecksum> ArtifactChecksums);
