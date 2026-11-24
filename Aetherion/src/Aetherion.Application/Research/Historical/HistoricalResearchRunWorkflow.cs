namespace Aetherion.Application.Research.Historical;

public sealed record HistoricalResearchRunOutcome(string RunId, HistoricalResearchExecution Execution);

public sealed class HistoricalResearchRunWorkflow
{
    public async Task<HistoricalResearchRunOutcome> RunAsync(string configurationPath, CancellationToken cancellationToken = default)
    {
        HistoricalResearchRunConfiguration configuration = await HistoricalResearchRunConfiguration.LoadAsync(configurationPath, cancellationToken).ConfigureAwait(false);
        HistoricalResearchDataset dataset = await new HistoricalResearchDatasetAdapter().LoadAsync(configuration, cancellationToken).ConfigureAwait(false);
        HistoricalResearchExecution execution = await new HistoricalResearchExecutor()
            .ExecuteAsync(configuration, dataset, cancellationToken)
            .ConfigureAwait(false);
        string runId = await new HistoricalResearchArtifactStore(configuration.ResearchStore, configuration.HistoricalDataStore)
            .SaveAsync(execution, cancellationToken)
            .ConfigureAwait(false);
        return new HistoricalResearchRunOutcome(runId, execution);
    }
}
