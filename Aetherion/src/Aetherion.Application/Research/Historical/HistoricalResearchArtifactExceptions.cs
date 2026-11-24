namespace Aetherion.Application.Research.Historical;

public sealed class HistoricalResearchArtifactSchemaException(string schemaId, int schemaVersion)
    : IOException($"Unsupported historical research artifact schema '{schemaId}' version {schemaVersion}.");

public sealed class CorruptHistoricalResearchArtifactException(string message)
    : IOException(message);
