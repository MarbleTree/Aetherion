using System.Collections.Immutable;

namespace Aetherion.MarketData.Historical;

public sealed class HistoricalDatasetImportResult
{
    public HistoricalDatasetImportResult(
        HistoricalDatasetImportSpecification specification,
        string sourceSha256,
        HistoricalImportFingerprint researchFingerprint,
        IEnumerable<HistoricalDatasetObservation> observations,
        HistoricalDataQualityReport qualityReport,
        HistoricalResearchReadinessAssessment readinessAssessment)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(researchFingerprint);
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(qualityReport);
        ArgumentNullException.ThrowIfNull(readinessAssessment);
        if (sourceSha256.Length != 64 || sourceSha256.Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("Source checksum must be lowercase SHA-256 hexadecimal.", nameof(sourceSha256));
        }

        Specification = specification;
        SourceSha256 = sourceSha256;
        ResearchFingerprint = researchFingerprint;
        Observations = observations.OrderBy(item => item.SessionDate).ThenBy(item => item.SourceRowNumber).ToImmutableArray();
        QualityReport = qualityReport;
        ReadinessAssessment = readinessAssessment;
    }

    public HistoricalDatasetImportSpecification Specification { get; }

    public string SourceSha256 { get; }

    public HistoricalImportFingerprint ResearchFingerprint { get; }

    public ImmutableArray<HistoricalDatasetObservation> Observations { get; }

    public HistoricalDataQualityReport QualityReport { get; }

    public HistoricalResearchReadinessAssessment ReadinessAssessment { get; }

    public bool Succeeded => ReadinessAssessment.Status != HistoricalResearchReadinessStatus.ImportRejected;

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}
