using System.Collections.Immutable;
using Aetherion.Application.Research.Historical;

namespace Aetherion.Visualization;

public sealed record ForecastReplayObservation(
    int ObservationIndex,
    DateOnly SessionDate,
    decimal Value,
    string SourceObservationIdentity,
    string SourceIdentifier,
    string? DatasetIdentifier,
    string? ProviderRevisionIdentifier,
    DateTimeOffset? SourceRetrievedAtUtc,
    DateTimeOffset? DataAvailableAtUtc,
    DateTimeOffset? ResearchCutoffUtc,
    bool EligibleAtResearchCutoff);

public sealed class ForecastReplayObservationSequence
{
    private ForecastReplayObservationSequence(
        ImmutableArray<ForecastReplayObservation> observations,
        ImmutableArray<decimal> values,
        ImmutableArray<DateOnly> originalSessionDates,
        ImmutableArray<HistoricalForecastReplayMissingSession> missingExpectedSessions,
        string priceBasis,
        HistoricalResearchMode researchMode,
        DateTimeOffset? researchCutoffUtc,
        HistoricalForecastReplaySourceMetadata provenanceMetadata)
    {
        Observations = observations;
        Values = values;
        OriginalSessionDates = originalSessionDates;
        MissingExpectedSessions = missingExpectedSessions;
        PriceBasis = priceBasis;
        ResearchMode = researchMode;
        ResearchCutoffUtc = researchCutoffUtc;
        ProvenanceMetadata = provenanceMetadata;
    }

    public ImmutableArray<ForecastReplayObservation> Observations { get; }

    public ImmutableArray<decimal> Values { get; }

    public ImmutableArray<DateOnly> OriginalSessionDates { get; }

    public ImmutableArray<HistoricalForecastReplayMissingSession> MissingExpectedSessions { get; }

    public string PriceBasis { get; }

    public HistoricalResearchMode ResearchMode { get; }

    public DateTimeOffset? ResearchCutoffUtc { get; }

    public HistoricalForecastReplaySourceMetadata ProvenanceMetadata { get; }

    public static ForecastReplayObservationSequence FromReplay(
        HistoricalForecastReplayContent content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.HistoricalPriceSeries.IsDefaultOrEmpty)
        {
            throw new ForecastReplayChartDataException("chart.observation_sequence_empty", "The replay contains no eligible historical observations for chart preparation.");
        }

        ImmutableArray<HistoricalForecastReplayPricePoint> ordered = content.HistoricalPriceSeries
            .OrderBy(point => point.SessionDate)
            .ToImmutableArray();
        ImmutableArray<ForecastReplayObservation>.Builder observations = ImmutableArray.CreateBuilder<ForecastReplayObservation>(ordered.Length);
        ImmutableArray<decimal>.Builder values = ImmutableArray.CreateBuilder<decimal>(ordered.Length);
        ImmutableArray<DateOnly>.Builder dates = ImmutableArray.CreateBuilder<DateOnly>(ordered.Length);
        DateOnly? previousDate = null;
        for (int index = 0; index < ordered.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HistoricalForecastReplayPricePoint point = ordered[index];
            HistoricalForecastReplayObservationSourceMetadata source = point.SourceMetadata
                ?? throw new ForecastReplayChartDataException("chart.observation_provenance_missing", "Replay v4 historical observations require source identity and availability metadata.");
            if (point.NormalizedAdjustedClose <= 0
                || string.IsNullOrWhiteSpace(source.SourceObservationIdentity)
                || string.IsNullOrWhiteSpace(source.SourceIdentifier)
                || point.SessionDate > content.ForecastOrigin
                || (previousDate.HasValue && point.SessionDate <= previousDate.Value)
                || (content.ResearchMode == HistoricalResearchMode.StrictPointInTime
                    && (!content.OriginInformationCutoffUtc.HasValue
                        || !source.DataAvailableAtUtc.HasValue
                        || source.DataAvailableAtUtc.Value > content.OriginInformationCutoffUtc.Value)))
            {
                throw new ForecastReplayChartDataException("chart.observation_sequence_invalid", "Eligible observations must be positive, strictly ordered, and admitted at the replay cutoff.");
            }

            observations.Add(new ForecastReplayObservation(
                index,
                point.SessionDate,
                point.NormalizedAdjustedClose,
                source.SourceObservationIdentity,
                source.SourceIdentifier,
                source.DatasetIdentifier,
                source.ProviderRevisionIdentifier,
                source.SourceRetrievedAtUtc,
                source.DataAvailableAtUtc,
                content.OriginInformationCutoffUtc,
                EligibleAtResearchCutoff: true));
            values.Add(point.NormalizedAdjustedClose);
            dates.Add(point.SessionDate);
            previousDate = point.SessionDate;
        }

        if (content.DisplayContext.MissingHistoricalSessions.IsDefault)
        {
            throw new ForecastReplayChartDataException("chart.missing_session_metadata_missing", "Replay v4 requires explicit missing-session quality metadata.");
        }

        ImmutableArray<HistoricalForecastReplayMissingSession> missingSessions = content.DisplayContext.MissingHistoricalSessions;
        return new ForecastReplayObservationSequence(
            observations.ToImmutable(),
            values.ToImmutable(),
            dates.ToImmutable(),
            missingSessions,
            content.PriceBasis.ToString(),
            content.ResearchMode,
            content.OriginInformationCutoffUtc,
            content.SourceMetadata);
    }
}
