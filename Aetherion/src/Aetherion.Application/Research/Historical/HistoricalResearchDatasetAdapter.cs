using System.Collections.Immutable;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;

namespace Aetherion.Application.Research.Historical;

public sealed class HistoricalResearchDatasetAdapter
{
    public async Task<HistoricalResearchDataset> LoadAsync(
        HistoricalResearchRunConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        HistoricalDatasetStoredImport imported = await new HistoricalDatasetArtifactStore(configuration.HistoricalDataStore)
            .GetAsync(configuration.HistoricalImportId, cancellationToken)
            .ConfigureAwait(false);
        return Adapt(imported, configuration, cancellationToken);
    }

    public HistoricalResearchDataset Adapt(
        HistoricalDatasetStoredImport imported,
        HistoricalResearchRunConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imported);
        ArgumentNullException.ThrowIfNull(configuration);
        return AdaptCore(
            imported,
            configuration.HistoricalImportId,
            configuration.ExpectedInstrumentId,
            configuration.CalendarIdentifier,
            configuration.CalendarVersion,
            configuration.Mode,
            configuration.AcceptQualityWarnings,
            cancellationToken);
    }

    internal HistoricalResearchDataset AdaptForObservationDomain(
        HistoricalDatasetStoredImport imported,
        ObservationDomainPreparationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return AdaptCore(
            imported,
            request.HistoricalImportId,
            request.ExpectedInstrumentId,
            request.CalendarIdentifier,
            request.CalendarVersion,
            request.ResearchMode,
            request.AcceptQualityWarnings,
            cancellationToken);
    }

    private static HistoricalResearchDataset AdaptCore(
        HistoricalDatasetStoredImport imported,
        string expectedImportId,
        string expectedInstrumentId,
        string calendarIdentifier,
        string calendarVersion,
        HistoricalResearchMode researchMode,
        bool acceptQualityWarnings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imported);
        cancellationToken.ThrowIfCancellationRequested();

        HistoricalDatasetImportResult result = imported.Result;
        HistoricalDatasetImportSpecification source = result.Specification;
        HistoricalResearchReadinessAssessment readiness = result.ReadinessAssessment;
        HistoricalDataQualityReport quality = result.QualityReport;
        if (!string.Equals(imported.ImportId, expectedImportId, StringComparison.Ordinal))
        {
            throw new HistoricalResearchAdmissionException("Verified import ID differs from the requested historical import.");
        }

        if (!result.Succeeded || !readiness.StructuralValidity || quality.ErrorCount > 0 || result.Observations.IsEmpty)
        {
            throw new HistoricalResearchAdmissionException("Historical import is rejected or structurally invalid and cannot enter research.");
        }

        if (!string.Equals(source.Instrument.InstrumentId, expectedInstrumentId, StringComparison.Ordinal))
        {
            throw new HistoricalResearchAdmissionException("Configured instrument identity does not match the verified historical import.");
        }

        if (!string.Equals(source.CalendarIdentifier, calendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(source.CalendarVersion, calendarVersion, StringComparison.Ordinal))
        {
            throw new HistoricalResearchAdmissionException("Configured calendar identity does not match the verified historical import.");
        }

        if (source.PriceAdjustmentPolicy == PriceAdjustmentPolicy.Unknown
            || !readiness.AdjustmentSemanticsKnown
            || !readiness.AllRowsHaveUsableAdjustedClose
            || result.Observations.Any(observation => !observation.NormalizedAdjustedClose.HasValue))
        {
            throw new HistoricalResearchAdmissionException("Every research observation must have a semantically usable normalized adjusted close.");
        }

        if (researchMode == HistoricalResearchMode.StrictPointInTime
            && (source.AvailabilityPolicy != HistoricalAvailabilityPolicy.ExplicitPerObservation
                || !readiness.AvailabilityMetadataComplete
                || !readiness.ForecastingCompatible
                || !source.SourceRetrievedAtUtc.HasValue
                || result.Observations.Any(observation => !observation.DataAvailableAtUtc.HasValue)))
        {
            throw new HistoricalResearchAdmissionException(
                "StrictPointInTime mode requires source retrieval time, complete explicit availability metadata, and compatible forecast inputs.");
        }

        if (researchMode == HistoricalResearchMode.Retrospective
            && !readiness.RetrospectiveResearchCompatible
            && !IsCompatibleWithUnknownRetrievalTime(source, readiness))
        {
            throw new HistoricalResearchAdmissionException("Retrospective mode requires a compatible dataset; unknown source retrieval time is permitted only when it is the sole missing provenance field.");
        }

        if ((quality.WarningCount > 0 || quality.MissingTradingSessions > 0) && !acceptQualityWarnings)
        {
            throw new HistoricalResearchAdmissionException(
                "The import has data-quality warnings or missing sessions; set acceptQualityWarnings=true to explicitly include them.");
        }

        if (quality.RejectedRows > 0 || quality.DuplicateSessionRows > 0 || quality.NonTradingDates > 0)
        {
            throw new HistoricalResearchAdmissionException("Rejected, duplicate, or nontrading source observations cannot be used in a historical experiment.");
        }

        ITradingCalendar calendar;
        try
        {
            calendar = HistoricalImportCalendarResolver.Resolve(source);
        }
        catch (NotSupportedException exception)
        {
            throw new HistoricalResearchAdmissionException("The imported trading calendar is not supported by the historical research workflow.", exception);
        }

        if (source.SourceIdentifier is null)
        {
            throw new HistoricalResearchAdmissionException("Source identity is required for an auditable research run.");
        }

        MarketDataProvenance snapshotProvenance = new(
            source.SourceIdentifier,
            source.SourceRetrievedAtUtc,
            source.PriceAdjustmentPolicy,
            datasetId: source.DatasetIdentifier,
            providerAdjustmentDescription: source.ProviderAdjustmentMethodology,
            allowUnknownRetrievedAtForRetrospectiveResearch: researchMode == HistoricalResearchMode.Retrospective);
        ImmutableArray<MarketBar>.Builder bars = ImmutableArray.CreateBuilder<MarketBar>(result.Observations.Length);
        DateOnly? previousSession = null;
        foreach (HistoricalDatasetObservation observation in result.Observations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (previousSession.HasValue && observation.SessionDate <= previousSession.Value)
            {
                throw new HistoricalResearchAdmissionException("Verified import observations are not strictly ordered and unique.");
            }

            if (!calendar.IsTradingSession(observation.SessionDate))
            {
                throw new HistoricalResearchAdmissionException(
                    $"Imported observation {observation.SessionDate:yyyy-MM-dd} is not a session in the declared calendar.");
            }

            MarketDataProvenance barProvenance = new(
                source.SourceIdentifier,
                source.SourceRetrievedAtUtc,
                source.PriceAdjustmentPolicy,
                observation.DataAvailableAtUtc,
                source.DatasetIdentifier,
                observation.ProviderRevisionId,
                source.ProviderAdjustmentMethodology,
                allowUnknownRetrievedAtForRetrospectiveResearch: researchMode == HistoricalResearchMode.Retrospective);
            try
            {
                bars.Add(new MarketBar(
                    source.Instrument,
                    observation.SessionDate,
                    observation.Open,
                    observation.High,
                    observation.Low,
                    observation.Close,
                    observation.NormalizedAdjustedClose,
                    observation.Volume,
                    source.PriceAdjustmentPolicy,
                    barProvenance));
            }
            catch (ArgumentException exception)
            {
                throw new HistoricalResearchAdmissionException(
                    $"Normalized observation {observation.SessionDate:yyyy-MM-dd} violates the A0 market-bar contract.",
                    exception);
            }

            previousSession = observation.SessionDate;
        }

        string snapshotId = $"historical-{result.ResearchFingerprint.Value}";
        MarketDataSnapshot snapshot = new(
            snapshotId,
            source.Instrument,
            bars,
            snapshotProvenance,
            imported.ImportedAtUtc,
            result.ResearchFingerprint.Value);
        return new HistoricalResearchDataset(imported, snapshot, calendar, researchMode);
    }

    private static bool IsCompatibleWithUnknownRetrievalTime(
        HistoricalDatasetImportSpecification source,
        HistoricalResearchReadinessAssessment readiness) =>
        source.SourceRetrievedAtUtc is null
        && readiness.StructuralValidity
        && readiness.AdjustmentSemanticsKnown
        && readiness.AllRowsHaveUsableAdjustedClose
        && !string.IsNullOrWhiteSpace(source.SourceIdentifier)
        && !string.IsNullOrWhiteSpace(source.DeclaredMarket)
        && !string.IsNullOrWhiteSpace(source.DeclaredTimeZoneId)
        && !string.IsNullOrWhiteSpace(source.Instrument.Exchange)
        && !string.IsNullOrWhiteSpace(source.Instrument.Currency);
}

public sealed record HistoricalResearchDataset(
    HistoricalDatasetStoredImport Imported,
    MarketDataSnapshot Snapshot,
    ITradingCalendar Calendar,
    HistoricalResearchMode ResearchMode);

public sealed class HistoricalResearchAdmissionException(string message, Exception? innerException = null)
    : Exception(message, innerException);
