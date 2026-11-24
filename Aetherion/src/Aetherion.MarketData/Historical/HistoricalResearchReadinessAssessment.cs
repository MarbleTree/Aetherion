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
        bool historicalAvailabilityVerified,
        int providerRevisionRows,
        bool providerRevisionCoverageComplete,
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

        Status = status;
        StructuralValidity = structuralValidity;
        CalendarCoverageComplete = calendarCoverageComplete;
        AdjustmentSemanticsKnown = adjustmentSemanticsKnown;
        AllRowsHaveUsableAdjustedClose = allRowsHaveUsableAdjustedClose;
        HistoricalAvailabilityVerified = historicalAvailabilityVerified;
        ProviderRevisionRows = providerRevisionRows;
        ProviderRevisionCoverageComplete = providerRevisionCoverageComplete;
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

    public bool HistoricalAvailabilityVerified { get; }

    public int ProviderRevisionRows { get; }

    public bool ProviderRevisionCoverageComplete { get; }

    public int TotalRows { get; }

    public bool ForecastingCompatible { get; }

    public bool RetrospectiveResearchCompatible { get; }

    public ImmutableArray<string> Reasons { get; }
}
