using System.Collections.Immutable;

namespace Aetherion.MarketData.Historical;

public sealed class HistoricalResearchReadinessAssessment
{
    public HistoricalResearchReadinessAssessment(
        HistoricalResearchReadinessStatus status,
        bool structuralValidity,
        bool calendarCoverageComplete,
        bool adjustmentSemanticsKnown,
        bool allRowsHaveUsableAdjustedClose,
        bool availabilityMetadataComplete,
        bool historicalEvidenceIndependentlyVerified,
        int providerRevisionRows,
        bool revisionMetadataComplete,
        int totalRows,
        bool forecastingCompatible,
        bool retrospectiveResearchCompatible,
        IEnumerable<string> reasons)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(reasons);
        if (providerRevisionRows < 0 || totalRows < 0 || providerRevisionRows > totalRows)
        {
            throw new ArgumentOutOfRangeException(nameof(providerRevisionRows));
        }

        if (historicalEvidenceIndependentlyVerified && (!availabilityMetadataComplete || !revisionMetadataComplete))
        {
            throw new ArgumentException("Historical evidence cannot be independently verified when availability or revision metadata is incomplete.", nameof(historicalEvidenceIndependentlyVerified));
        }

        if (status == HistoricalResearchReadinessStatus.PointInTimeResearchReady
            && (!structuralValidity
                || !calendarCoverageComplete
                || !adjustmentSemanticsKnown
                || !allRowsHaveUsableAdjustedClose
                || !availabilityMetadataComplete
                || !historicalEvidenceIndependentlyVerified
                || !revisionMetadataComplete
                || !forecastingCompatible
                || !retrospectiveResearchCompatible
                || totalRows == 0))
        {
            throw new ArgumentException("Point-in-time research readiness requires complete compatible inputs and independently verified historical evidence.", nameof(status));
        }

        if (status == HistoricalResearchReadinessStatus.PointInTimeEvidenceUnverified
            && (!availabilityMetadataComplete
                || historicalEvidenceIndependentlyVerified
                || !revisionMetadataComplete
                || !forecastingCompatible
                || !calendarCoverageComplete))
        {
            throw new ArgumentException("Unverified point-in-time status requires complete metadata and compatible inputs without independent verification.", nameof(status));
        }

        Status = status;
        StructuralValidity = structuralValidity;
        CalendarCoverageComplete = calendarCoverageComplete;
        AdjustmentSemanticsKnown = adjustmentSemanticsKnown;
        AllRowsHaveUsableAdjustedClose = allRowsHaveUsableAdjustedClose;
        AvailabilityMetadataComplete = availabilityMetadataComplete;
        HistoricalEvidenceIndependentlyVerified = historicalEvidenceIndependentlyVerified;
        ProviderRevisionRows = providerRevisionRows;
        RevisionMetadataComplete = revisionMetadataComplete;
        TotalRows = totalRows;
        ForecastingCompatible = forecastingCompatible;
        RetrospectiveResearchCompatible = retrospectiveResearchCompatible;
        Reasons = reasons.Select(reason =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
            return reason.Trim();
        }).ToImmutableArray();
    }

    public HistoricalResearchReadinessStatus Status { get; }

    public bool StructuralValidity { get; }

    public bool CalendarCoverageComplete { get; }

    public bool AdjustmentSemanticsKnown { get; }

    public bool AllRowsHaveUsableAdjustedClose { get; }

    public bool AvailabilityMetadataComplete { get; }

    public bool HistoricalEvidenceIndependentlyVerified { get; }

    public int ProviderRevisionRows { get; }

    public bool RevisionMetadataComplete { get; }

    public int TotalRows { get; }

    public bool ForecastingCompatible { get; }

    public bool RetrospectiveResearchCompatible { get; }

    public ImmutableArray<string> Reasons { get; }
}
