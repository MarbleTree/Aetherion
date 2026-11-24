using Aetherion.MarketData.Historical;

namespace Aetherion.Application.HistoricalData;

public sealed class HistoricalDatasetImportWorkflow(IHistoricalMarketDataImporter? importer = null)
{
    private readonly IHistoricalMarketDataImporter importer = importer ?? new CsvHistoricalMarketDataImporter();

    public async Task<HistoricalDatasetImportOutcome> ImportAsync(
        string configurationPath,
        CancellationToken cancellationToken)
    {
        HistoricalDatasetImportConfiguration configuration = await HistoricalDatasetImportConfigurationLoader
            .LoadAsync(configurationPath, cancellationToken)
            .ConfigureAwait(false);
        FileInfo sourceFile = new(configuration.SourceFilePath);
        if (!sourceFile.Exists)
        {
            throw new FileNotFoundException("Configured historical CSV source does not exist.", configuration.SourceFilePath);
        }

        if (sourceFile.Length > CsvHistoricalMarketDataImporter.MaximumSourceBytes)
        {
            throw new IOException($"Source exceeds the {CsvHistoricalMarketDataImporter.MaximumSourceBytes}-byte import limit.");
        }

        byte[] sourceContent = await File.ReadAllBytesAsync(configuration.SourceFilePath, cancellationToken).ConfigureAwait(false);
        if (sourceContent.Length > CsvHistoricalMarketDataImporter.MaximumSourceBytes)
        {
            throw new IOException($"Source exceeds the {CsvHistoricalMarketDataImporter.MaximumSourceBytes}-byte import limit.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset importedAtUtc = DateTimeOffset.UtcNow;
        HistoricalDatasetImportResult result = importer.Import(
            configuration.Specification,
            configuration.Calendar,
            sourceContent,
            cancellationToken);
        string importId = HistoricalDatasetArtifactStore.CreateImportId();
        HistoricalDatasetStoredImport stored = await new HistoricalDatasetArtifactStore(configuration.StorageDirectory)
            .SaveAsync(importId, importedAtUtc, sourceContent, result, cancellationToken)
            .ConfigureAwait(false);
        return new HistoricalDatasetImportOutcome(stored);
    }
}
