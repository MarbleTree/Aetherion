using System.Text;
using Aetherion.Application.HistoricalData;
using Aetherion.Desktop.MarketData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Contracts;
using Aetherion.MarketData.Historical;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aetherion.Desktop.Tests;

public sealed class HistoricalImportViewModelTests
{
    [Fact]
    public async Task MissingRequiredMetadataIsReportedBeforeImportStarts()
    {
        using var root = new TemporaryDirectory();
        var sourcePath = Path.Combine(root.Path, "missing-metadata.csv");
        await File.WriteAllTextAsync(sourcePath, "Date,Open,High,Low,Close,Volume\n2023-01-03,100,101,99,100,1000\n");
        var storageRoot = Path.Combine(root.Path, "storage");
        var viewModel = CreateViewModel(sourcePath, storageRoot);
        viewModel.BrowseForCsvCommand.Execute(null);

        await viewModel.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Rejected", viewModel.StateText);
        Assert.Contains("Instrument identifier is required", viewModel.ValidationMessage, StringComparison.Ordinal);
        Assert.Null(viewModel.StoredImport);
        Assert.False(Directory.Exists(Path.Combine(storageRoot, "historical-data")));
    }

    [Fact]
    public async Task SuccessfulImportPersistsWarningDiagnosticsAndKeepsUnknownProvenanceExplicit()
    {
        using var root = new TemporaryDirectory();
        var sourcePath = Path.Combine(root.Path, "synthetic-warning.csv");
        await File.WriteAllTextAsync(
            sourcePath,
            "Date,Open,High,Low,Close,Volume\n" +
            "2023-01-03,100,101,99,100,1000\n" +
            "2023-01-05,102,103,101,102,1100\n");
        var storageRoot = Path.Combine(root.Path, "storage");
        var viewModel = CreateConfiguredViewModel(sourcePath, storageRoot);
        viewModel.MissingSessionPolicy = HistoricalMissingSessionPolicy.Warn;

        await viewModel.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Completed", viewModel.StateText);
        Assert.True(viewModel.DialogResult?.ImportSucceeded);
        Assert.NotNull(viewModel.ImportId);
        Assert.Equal(2, viewModel.SourceObservationCount);
        Assert.Equal(2, viewModel.AcceptedObservationCount);
        Assert.True(viewModel.WarningCount > 0);
        Assert.Contains("quality warnings", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(HistoricalAvailabilityPolicy.UnknownHistoricalAvailability, viewModel.StoredImport?.Result.Specification.AvailabilityPolicy);
        Assert.Null(viewModel.StoredImport?.Result.Specification.SourceRetrievedAtUtc);
        Assert.Equal(PriceAdjustmentPolicy.Unknown, viewModel.StoredImport?.Result.Specification.PriceAdjustmentPolicy);
        Assert.Equal(HistoricalVolumeAdjustmentPolicy.Unknown, viewModel.StoredImport?.Result.Specification.VolumeAdjustmentPolicy);

        var stored = await new HistoricalDatasetArtifactStore(storageRoot).GetAsync(viewModel.ImportId!, CancellationToken.None);
        Assert.Equal(viewModel.ImportId, stored.ImportId);
        Assert.Equal(viewModel.StoredImport?.Result.ResearchFingerprint, stored.Result.ResearchFingerprint);
    }

    [Fact]
    public async Task UnsupportedCsvHeaderFailsWithAnActionableImportError()
    {
        using var root = new TemporaryDirectory();
        var sourcePath = Path.Combine(root.Path, "unsupported.csv");
        await File.WriteAllTextAsync(
            sourcePath,
            "Date,Open,High,Low,Close,Adj Close,Volume\n" +
            "2023-01-03,100,101,99,100,98,1000\n");
        var storageRoot = Path.Combine(root.Path, "storage");
        var viewModel = CreateConfiguredViewModel(sourcePath, storageRoot);

        await viewModel.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Rejected", viewModel.StateText);
        Assert.False(viewModel.DialogResult?.ImportSucceeded);
        Assert.False(viewModel.StoredImport?.Result.Succeeded);
        Assert.Contains("Adj Close", viewModel.QualityDiagnostics, StringComparison.Ordinal);
        Assert.Contains("not supported by schema v1", viewModel.QualityDiagnostics, StringComparison.Ordinal);
        Assert.True(Directory.Exists(Path.Combine(storageRoot, "historical-data", "imports")));
    }

    [Fact]
    public async Task ActiveImportCanBeCanceledAndRejectsDuplicateExecution()
    {
        using var root = new TemporaryDirectory();
        var sourcePath = Path.Combine(root.Path, "cancel.csv");
        await File.WriteAllTextAsync(sourcePath, "Date,Open,High,Low,Close,Volume\n2023-01-03,100,101,99,100,1000\n");
        var importer = new BlockingImporter();
        var viewModel = CreateConfiguredViewModel(
            sourcePath,
            Path.Combine(root.Path, "storage"),
            importer);

        var importTask = viewModel.ImportCommand.ExecuteAsync(null);
        await importer.ImportStarted.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(viewModel.ImportCommand.CanExecute(null));
        Assert.True(viewModel.IsImporting);
        viewModel.ImportCancelCommand.Execute(null);
        await importTask;

        Assert.Equal("Canceled", viewModel.StateText);
        Assert.False(viewModel.IsImporting);
        Assert.Contains("any committed package remains stored", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    private static HistoricalImportViewModel CreateViewModel(
        string sourcePath,
        string storageRoot,
        IHistoricalMarketDataImporter? importer = null) =>
        new(
            new HistoricalDatasetImportWorkflow(importer),
            new StaticCsvFileSelectionService(sourcePath),
            NullLogger<HistoricalImportViewModel>.Instance,
            storageRoot);

    private static HistoricalImportViewModel CreateConfiguredViewModel(
        string sourcePath,
        string storageRoot,
        IHistoricalMarketDataImporter? importer = null)
    {
        var viewModel = CreateViewModel(sourcePath, storageRoot, importer);
        viewModel.BrowseForCsvCommand.Execute(null);
        viewModel.DatasetIdentifier = "synthetic-demo-2023";
        viewModel.InstrumentIdentifier = "US:NYSE:DEMO";
        viewModel.Symbol = "DEMO";
        viewModel.Exchange = "NYSE";
        viewModel.Currency = "USD";
        viewModel.SelectedAssetType = AssetType.Equity;
        viewModel.SourceIdentifier = "synthetic-test-data";
        viewModel.DeclaredMarket = "NYSE";
        viewModel.DeclaredTimeZoneId = "America/New_York";
        viewModel.SelectedPriceAdjustmentPolicy = PriceAdjustmentPolicy.Unknown;
        viewModel.SelectedVolumeAdjustmentPolicy = HistoricalVolumeAdjustmentPolicy.Unknown;
        viewModel.ConfirmedUsEquityCalendar = true;
        return viewModel;
    }

    private sealed class StaticCsvFileSelectionService(string path) : IHistoricalCsvFileSelectionService
    {
        public string? SelectCsvFile() => path;
    }

    private sealed class BlockingImporter : IHistoricalMarketDataImporter
    {
        private readonly TaskCompletionSource<bool> _importStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task ImportStarted => _importStarted.Task;

        public HistoricalDatasetImportResult Import(
            HistoricalDatasetImportSpecification specification,
            ITradingCalendar calendar,
            ReadOnlyMemory<byte> sourceContent,
            CancellationToken cancellationToken = default)
        {
            _importStarted.TrySetResult(true);
            cancellationToken.WaitHandle.WaitOne();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The blocked import should only finish through cancellation.");
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Aetherion.Desktop.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
