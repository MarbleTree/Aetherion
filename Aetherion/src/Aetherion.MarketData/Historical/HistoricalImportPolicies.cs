namespace Aetherion.MarketData.Historical;

public enum HistoricalAvailabilityPolicy
{
    UnknownHistoricalAvailability,
    ExplicitPerObservation,
    DocumentedProviderPolicy
}

public enum HistoricalVolumeAdjustmentPolicy
{
    Unknown,
    Raw,
    SplitAdjusted,
    ProviderDefined
}

public enum HistoricalMissingSessionPolicy
{
    Warn,
    RejectImport
}

public enum HistoricalDuplicateSessionPolicy
{
    RejectImport,
    ExcludeDuplicateRows
}

public enum HistoricalInvalidRowPolicy
{
    RejectImport,
    ExcludeInvalidRows
}

public enum HistoricalResearchReadinessStatus
{
    ImportRejected,
    ImportedWithWarnings,
    RetrospectiveResearchReady,
    PointInTimeResearchReady,
    InsufficientProvenance,
    PointInTimeEvidenceUnverified = 5
}
