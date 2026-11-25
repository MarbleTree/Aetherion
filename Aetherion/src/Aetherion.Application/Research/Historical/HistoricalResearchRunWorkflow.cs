using Aetherion.Application.HistoricalData;

namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchRunOutcome(string RunId, HistoricalResearchExecution Execution);

public sealed class HistoricalResearchRunWorkflow
{
    public async Task<HistoricalResearchRunOutcome> RunAsync(string configurationPath, CancellationToken cancellationToken = default)
    {
        HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, cancellationToken).ConfigureAwait(false);
        HistoricalResearchDataset dataset = await new HistoricalResearchDatasetAdapter().LoadAsync(configuration, cancellationToken).ConfigureAwait(false);
        return await RunAsync(configuration, dataset, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<HistoricalResearchRunOutcome> RunAsync(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset dataset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(dataset);
        cancellationToken.ThrowIfCancellationRequested();
        HistoricalResearchDataset verifiedDataset = await ValidateAndReloadDatasetAsync(configuration, dataset, cancellationToken)
            .ConfigureAwait(false);
        HistoricalResearchExecution execution = await new HistoricalResearchExecutor()
            .ExecuteAsync(configuration, verifiedDataset, cancellationToken)
            .ConfigureAwait(false);
        string runId = await new HistoricalResearchArtifactStore(configuration.ResearchStore, configuration.HistoricalDataStore)
            .SaveAsync(execution, cancellationToken)
            .ConfigureAwait(false);
        return new HistoricalResearchRunOutcome(runId, execution);
    }

    private static async Task<HistoricalResearchDataset> ValidateAndReloadDatasetAsync(
        HistoricalResearchRunConfiguration configuration,
        HistoricalResearchDataset suppliedDataset,
        CancellationToken cancellationToken)
    {
        HistoricalDatasetStoredImport verifiedImport = await new HistoricalDatasetArtifactStore(configuration.HistoricalDataStore)
            .GetAsync(configuration.HistoricalImportId, cancellationToken)
            .ConfigureAwait(false);
        HistoricalResearchDataset expectedDataset = new HistoricalResearchDatasetAdapter()
            .Adapt(verifiedImport, configuration, cancellationToken);

        if (!string.Equals(suppliedDataset.Imported.ImportId, verifiedImport.ImportId, StringComparison.Ordinal)
            || suppliedDataset.ResearchMode != configuration.Mode
            || !string.Equals(
                suppliedDataset.Imported.Result.ResearchFingerprint.Value,
                verifiedImport.Result.ResearchFingerprint.Value,
                StringComparison.Ordinal)
            || !string.Equals(suppliedDataset.Imported.Result.SourceSha256, verifiedImport.Result.SourceSha256, StringComparison.Ordinal)
            || !string.Equals(suppliedDataset.Snapshot.SnapshotId, expectedDataset.Snapshot.SnapshotId, StringComparison.Ordinal)
            || !string.Equals(suppliedDataset.Snapshot.DatasetVersion, expectedDataset.Snapshot.DatasetVersion, StringComparison.Ordinal)
            || suppliedDataset.Snapshot.CreatedAtUtc != expectedDataset.Snapshot.CreatedAtUtc
            || !suppliedDataset.Snapshot.Instrument.Equals(expectedDataset.Snapshot.Instrument)
            || suppliedDataset.Snapshot.Provenance != expectedDataset.Snapshot.Provenance
            || !suppliedDataset.Snapshot.Bars.SequenceEqual(expectedDataset.Snapshot.Bars)
            || !CalendarsMatch(suppliedDataset, expectedDataset, configuration, cancellationToken))
        {
            throw new HistoricalResearchAdmissionException(
                "The supplied adapted dataset does not match the verified import, configured instrument, calendar, mode, or provenance.");
        }

        return expectedDataset;
    }

    private static bool CalendarsMatch(
        HistoricalResearchDataset suppliedDataset,
        HistoricalResearchDataset expectedDataset,
        HistoricalResearchRunConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (suppliedDataset.Calendar.FirstSupportedTradingSession != expectedDataset.Calendar.FirstSupportedTradingSession
            || suppliedDataset.Calendar.LastSupportedTradingSession != expectedDataset.Calendar.LastSupportedTradingSession)
        {
            return false;
        }

        DateOnly first = new[]
        {
            suppliedDataset.Snapshot.Bars[0].SessionDate,
            configuration.OriginStartSession,
            configuration.EvaluationStartSession
        }.Min();
        DateOnly last = new[]
        {
            suppliedDataset.Snapshot.Bars[^1].SessionDate,
            configuration.OriginEndSession,
            configuration.EvaluationEndSession
        }.Max();
        for (DateOnly date = first; date <= last; date = date.AddDays(1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (suppliedDataset.Calendar.IsTradingSession(date) != expectedDataset.Calendar.IsTradingSession(date))
            {
                return false;
            }
        }

        return true;
    }
}
