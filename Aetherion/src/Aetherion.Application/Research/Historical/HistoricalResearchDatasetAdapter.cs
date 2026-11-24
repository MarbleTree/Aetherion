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
        cancellationToken.ThrowIfCancellationRequested();

        HistoricalDatasetImportResult result = imported.Result;
        HistoricalDatasetImportSpecification source = result.Specification;
        HistoricalResearchReadinessAssessment readiness = result.ReadinessAssessment;
        HistoricalDataQualityReport quality = result.QualityReport;
        if (!string.Equals(imported.ImportId, configuration.HistoricalImportId, StringComparison.Ordinal))
        {
            throw new HistoricalResearchAdmissionException("Verified import ID differs from the requested historical import.");
        }

        if (!result.Succeeded || !readiness.StructuralValidity || quality.ErrorCount > 0 || result.Observations.IsEmpty)
        {
            throw new HistoricalResearchAdmissionException("Historical import is rejected or structurally invalid and cannot enter research.");
        }

        if (!string.Equals(source.Instrument.InstrumentId, configuration.ExpectedInstrumentId, StringComparison.Ordinal))
        {
            throw new HistoricalResearchAdmissionException("Configured instrument identity does not match the verified historical import.");
        }

        if (!string.Equals(source.CalendarIdentifier, configuration.CalendarIdentifier, StringComparison.Ordinal)
            || !string.Equals(source.CalendarVersion, configuration.CalendarVersion, StringComparison.Ordinal))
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

        if (configuration.Mode == HistoricalResearchMode.StrictPointInTime
            && (source.AvailabilityPolicy != HistoricalAvailabilityPolicy.ExplicitPerObservation
                || !readiness.AvailabilityMetadataComplete
                || !readiness.ForecastingCompatible
                || result.Observations.Any(observation => !observation.DataAvailableAtUtc.HasValue)))
        {
            throw new HistoricalResearchAdmissionException(
                "StrictPointInTime mode requires complete explicit availability metadata and compatible forecast inputs.");
        }

        if (configuration.Mode == HistoricalResearchMode.Retrospective && !readiness.RetrospectiveResearchCompatible)
        {
            throw new HistoricalResearchAdmissionException("Retrospective mode requires a dataset assessed as retrospective research compatible.");
        }

        if ((quality.WarningCount > 0 || quality.MissingTradingSessions > 0) && !configuration.AcceptQualityWarnings)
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

        if (source.SourceIdentifier is null || !source.SourceRetrievedAtUtc.HasValue)
        {
            throw new HistoricalResearchAdmissionException("Source identity and actual source retrieval time are required for an auditable research run.");
        }

        MarketDataProvenance snapshotProvenance = new(
            source.SourceIdentifier,
            source.SourceRetrievedAtUtc.Value,
            source.PriceAdjustmentPolicy,
            datasetId: source.DatasetIdentifier,
            providerAdjustmentDescription: source.ProviderAdjustmentMethodology);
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
                source.SourceRetrievedAtUtc.Value,
                source.PriceAdjustmentPolicy,
                observation.DataAvailableAtUtc,
                source.DatasetIdentifier,
                observation.ProviderRevisionId,
                source.ProviderAdjustmentMethodology);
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
            source.SourceRetrievedAtUtc.Value,
            result.ResearchFingerprint.Value);
        return new HistoricalResearchDataset(imported, snapshot, calendar);
    }
}

public sealed record HistoricalResearchDataset(
    HistoricalDatasetStoredImport Imported,
    MarketDataSnapshot Snapshot,
    ITradingCalendar Calendar);

public sealed class HistoricalResearchAdmissionException(string message, Exception? innerException = null)
    : Exception(message, innerException);
