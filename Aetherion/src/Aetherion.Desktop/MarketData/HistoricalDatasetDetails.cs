namespace Aetherion.Desktop.MarketData;

public sealed record HistoricalDatasetDetails(
    string ImportId,
    string DatasetIdentifier,
    string SourceIdentifier,
    string SourceFormat,
    string SourceFormatVersion,
    string Instrument,
    string SourceSha256,
    string ResearchFingerprint,
    DateTimeOffset ImportedAtUtc,
    int ObservationCount,
    string DateCoverage,
    string PriceSemantics,
    string VolumeSemantics,
    string ProviderRevisionIdentifier,
    string AvailabilityPolicy,
    DateTimeOffset? SourceRetrievedAtUtc,
    string ReadinessStatus,
    int MissingTradingSessions,
    int RejectedObservations,
    int WarningCount,
    int ErrorCount,
    string QualityDiagnostics,
    string ReadinessReasons,
    string ProvenanceLimitations)
{
    public string SourceFormatSummary => $"{SourceFormat} {SourceFormatVersion}";

    public string SourceRetrievedAtText => SourceRetrievedAtUtc?.ToString("u") ?? "Unavailable";
}
