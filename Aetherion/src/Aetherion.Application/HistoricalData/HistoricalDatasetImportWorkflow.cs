using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Calendars;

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

        return await ImportAsync(configuration, cancellationToken).ConfigureAwait(false);
    }

    public async Task<HistoricalDatasetImportOutcome> ImportAsync(
        HistoricalDatasetImportConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(configuration.SourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(configuration.StorageDirectory);
        ArgumentNullException.ThrowIfNull(configuration.Specification);
        ArgumentNullException.ThrowIfNull(configuration.Calendar);
        if (!string.Equals(
            Path.GetFileName(configuration.SourceFilePath),
            configuration.Specification.SourceFilename,
            StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "The configured source filename must match the selected CSV file.",
                nameof(configuration));
        }

        var canonicalCalendar = HistoricalImportCalendarResolver.Resolve(configuration.Specification);
        if (configuration.Calendar is not UsEquityTradingCalendar suppliedCalendar
            || canonicalCalendar is not UsEquityTradingCalendar specificationCalendar
            || !string.Equals(suppliedCalendar.Exchange, specificationCalendar.Exchange, StringComparison.Ordinal)
            || !suppliedCalendar.ExceptionalClosures.SetEquals(specificationCalendar.ExceptionalClosures))
        {
            throw new ArgumentException(
                "The supplied trading calendar must match the specification's supported calendar, exchange, and exceptional closures.",
                nameof(configuration));
        }

        FileInfo sourceFile = new(configuration.SourceFilePath);
        if (!sourceFile.Exists)
        {
            throw new FileNotFoundException(
                "Configured historical CSV source does not exist.",
                configuration.SourceFilePath);
        }

        if (sourceFile.Length > CsvHistoricalMarketDataImporter.MaximumSourceBytes)
        {
            throw new IOException(
                $"Source exceeds the {CsvHistoricalMarketDataImporter.MaximumSourceBytes}-byte import limit.");
        }

        byte[] sourceContent = await ReadBoundedSourceAsync(
            configuration.SourceFilePath,
            cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset importedAtUtc = DateTimeOffset.UtcNow;

        HistoricalDatasetImportResult result = importer.Import(
            configuration.Specification,
            canonicalCalendar,
            sourceContent,
            cancellationToken);

        string importId = HistoricalDatasetArtifactStore.CreateImportId();

        HistoricalDatasetStoredImport stored =
            await new HistoricalDatasetArtifactStore(configuration.StorageDirectory)
                .SaveAsync(
                    importId,
                    importedAtUtc,
                    sourceContent,
                    result,
                    cancellationToken)
                .ConfigureAwait(false);

        return new HistoricalDatasetImportOutcome(stored);
    }

    private static async Task<byte[]> ReadBoundedSourceAsync(string path, CancellationToken cancellationToken)
    {
        int maximumBytes = CsvHistoricalMarketDataImporter.MaximumSourceBytes;
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length > maximumBytes)
        {
            throw new IOException($"Source exceeds the {maximumBytes}-byte import limit.");
        }

        using MemoryStream content = new((int)stream.Length);
        byte[] buffer = new byte[81920];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (content.Length + read > maximumBytes)
            {
                content.SetLength(0);
                throw new IOException($"Source grew beyond the {maximumBytes}-byte import limit while being read.");
            }

            content.Write(buffer, 0, read);
        }

        return content.ToArray();
    }
}
