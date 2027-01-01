using System.Collections.Immutable;
using System.Text;
using Aetherion.Application.HistoricalData;
using Aetherion.Desktop.Composition;
using Aetherion.Desktop.MarketData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aetherion.Desktop.Tests;

public sealed class MarketDataWorkspaceTests
{
    [Fact]
    public async Task EmptyStorageShowsEmptyStateWithoutSelectingADataset()
    {
        using var root = new TemporaryDirectory();
        var storageRoot = Path.Combine(root.Path, "not-created");
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(new HistoricalDatasetWorkspaceReader(storageRoot), context, storageRoot);

        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Datasets);
        Assert.Null(viewModel.SelectedDataset);
        Assert.Equal(HistoricalDatasetLoadState.NoSelection, viewModel.LoadState);
        Assert.Contains("No historical datasets", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal("No dataset selected", context.HeaderText);
    }

    [Fact]
    public async Task SameInstrumentDatasetsRemainDistinctAndExactSelectionLoadsSourceValues()
    {
        using var root = new TemporaryDirectory();
        var first = await CreateValidPackageAsync(root.Path, "fixture-dataset-a");
        var second = await CreateValidPackageAsync(root.Path, "fixture-dataset-b");
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(new HistoricalDatasetWorkspaceReader(root.Path), context, root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.FilterText = "DEMO";

        Assert.Equal(2, viewModel.Datasets.Count);
        Assert.Null(viewModel.SelectedDataset);
        Assert.Equal(2, viewModel.Datasets.Select(dataset => dataset.ImportId).Distinct(StringComparer.Ordinal).Count());
        Assert.All(viewModel.Datasets, dataset => Assert.Equal("DEMO", dataset.Instrument.Symbol));

        var selected = viewModel.Datasets.Single(dataset => dataset.ImportId == second.ImportId);
        viewModel.SelectedDataset = selected;
        await viewModel.SelectionLoadTask;

        Assert.Equal(HistoricalDatasetLoadState.Loaded, viewModel.LoadState);
        Assert.Equal(second.ImportId, context.SelectedDatasetImportId);
        Assert.Equal(second.Result.ResearchFingerprint.ToString(), context.ResearchFingerprint);
        Assert.Contains("DEMO", context.HeaderText, StringComparison.Ordinal);
        Assert.Contains(second.ImportId, context.StatusText, StringComparison.Ordinal);
        Assert.Equal(2, viewModel.Observations.Count);
        Assert.Equal(new DateOnly(2023, 1, 3), viewModel.Observations[0].SessionDate);
        Assert.Equal(new DateOnly(2023, 1, 4), viewModel.Observations[1].SessionDate);
        Assert.Equal(101m, Convert.ToDecimal(viewModel.Observations[1].Close));
        Assert.Equal(99m, Convert.ToDecimal(viewModel.Observations[1].ProviderAdjustedClose));
        Assert.Equal(second.ImportId, viewModel.SelectedDetails?.ImportId);
    }

    [Fact]
    public async Task MissingProvenanceMetadataIsPresentedAsUnavailable()
    {
        using var root = new TemporaryDirectory();
        await CreateValidPackageAsync(root.Path, "fixture-incomplete-provenance");
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(new HistoricalDatasetWorkspaceReader(root.Path), context, root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectedDataset = Assert.Single(viewModel.Datasets);
        await viewModel.SelectionLoadTask;

        Assert.Equal("Unavailable", viewModel.SelectedDetails?.ProviderRevisionIdentifier);
        Assert.Equal(HistoricalAvailabilityPolicy.UnknownHistoricalAvailability.ToString(), viewModel.SelectedDetails?.AvailabilityPolicy);
        Assert.Contains("incomplete or unavailable", viewModel.SelectedDetails?.ProvenanceLimitations, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.SelectedDetails?.SourceSha256));
    }

    [Fact]
    public async Task IntegrityFailureClearsDatasetContextAndObservations()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-integrity-failure");
        var store = new HistoricalDatasetArtifactStore(root.Path);
        var listedBeforeCorruption = await store.ListAsync(CancellationToken.None);
        var sourcePath = Path.Combine(root.Path, "historical-data", "imports", stored.ImportId, "source.csv");
        await File.AppendAllTextAsync(sourcePath, "tampered");
        var reader = new CachedListReader(listedBeforeCorruption, store);
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(reader, context, root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectedDataset = Assert.Single(viewModel.Datasets);
        await viewModel.SelectionLoadTask;

        Assert.Equal(HistoricalDatasetLoadState.Failed, viewModel.LoadState);
        Assert.Null(viewModel.SelectedDetails);
        Assert.Empty(viewModel.Observations);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Contains("integrity verification failed", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DatasetUnavailableAfterDiscoveryShowsUnavailableState()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-disappeared");
        var store = new HistoricalDatasetArtifactStore(root.Path);
        var listedBeforeRemoval = await store.ListAsync(CancellationToken.None);
        var packagePath = Path.Combine(root.Path, "historical-data", "imports", stored.ImportId);
        Directory.Delete(packagePath, recursive: true);
        var viewModel = CreateViewModel(
            new CachedListReader(listedBeforeRemoval, store),
            new SelectedDatasetContext(),
            root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectedDataset = Assert.Single(viewModel.Datasets);
        await viewModel.SelectionLoadTask;

        Assert.Equal(HistoricalDatasetLoadState.Unavailable, viewModel.LoadState);
        Assert.Empty(viewModel.Observations);
        Assert.Null(viewModel.SelectedDetails);
        Assert.Contains("unavailable", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SlowEarlierSelectionCannotReplaceNewerDatasetContext()
    {
        using var root = new TemporaryDirectory();
        var first = await CreateValidPackageAsync(root.Path, "fixture-slow-selection-a");
        var second = await CreateValidPackageAsync(root.Path, "fixture-slow-selection-b");
        var pendingFirst = new TaskCompletionSource<HistoricalDatasetStoredImport>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reader = new DelayedSelectionReader(first, second, pendingFirst.Task);
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(reader, context, root.Path);
        await viewModel.RefreshCommand.ExecuteAsync(null);

        viewModel.SelectedDataset = viewModel.Datasets.Single(dataset => dataset.ImportId == first.ImportId);
        var earlierLoad = viewModel.SelectionLoadTask;
        viewModel.SelectedDataset = viewModel.Datasets.Single(dataset => dataset.ImportId == second.ImportId);
        await viewModel.SelectionLoadTask;
        pendingFirst.SetResult(first);
        await earlierLoad;

        Assert.Equal(second.ImportId, context.SelectedDatasetImportId);
        Assert.Equal(second.ImportId, viewModel.SelectedDetails?.ImportId);
        Assert.Equal(101m, Convert.ToDecimal(viewModel.Observations[1].Close));
    }

    [Fact]
    public void NavigationPreservesTheMarketDataWorkspaceInstance()
    {
        using var services = DesktopCompositionRoot.CreateServiceProvider();
        var navigation = services.GetRequiredService<Aetherion.Desktop.Navigation.INavigationService>();
        var workspace = services.GetRequiredService<MarketDataViewModel>();

        navigation.NavigateTo(Aetherion.Desktop.Navigation.DesktopDestination.MarketData);
        Assert.Same(workspace, navigation.CurrentPage);
        navigation.NavigateTo(Aetherion.Desktop.Navigation.DesktopDestination.Dashboard);
        navigation.NavigateTo(Aetherion.Desktop.Navigation.DesktopDestination.MarketData);

        Assert.Same(workspace, navigation.CurrentPage);
    }

    private static MarketDataViewModel CreateViewModel(
        IHistoricalDatasetWorkspaceReader reader,
        SelectedDatasetContext context,
        string storageRoot) =>
        new(reader, context, NullLogger<MarketDataViewModel>.Instance, storageRoot);

    private static async Task<HistoricalDatasetStoredImport> CreateValidPackageAsync(string storageRoot, string datasetIdentifier)
    {
        var calendar = new UsEquityTradingCalendar("NYSE", []);
        var specification = new HistoricalDatasetImportSpecification(
            datasetIdentifier,
            new Instrument("US:NYSE:DEMO", "DEMO", "NYSE", "USD", AssetType.Equity),
            "fixture-source",
            "csv",
            "1",
            $"{datasetIdentifier}.csv",
            "NYSE",
            "America/New_York",
            PriceAdjustmentPolicy.SplitAdjusted,
            HistoricalVolumeAdjustmentPolicy.Raw,
            providerRevisionIdentifier: null,
            providerAdjustmentMethodology: null,
            providerVolumeAdjustmentMethodology: null,
            sourceRetrievedAtUtc: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            HistoricalAvailabilityPolicy.UnknownHistoricalAvailability,
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            HistoricalMissingSessionPolicy.RejectImport,
            HistoricalDuplicateSessionPolicy.RejectImport,
            HistoricalInvalidRowPolicy.RejectImport,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: false,
            importProviderRevisionColumn: false,
            closeEqualsAdjustedCloseDeclared: false,
            exceptionalCalendarClosures: []);
        var source = Encoding.UTF8.GetBytes(
            "Date,Open,High,Low,Close,AdjustedClose,Volume\n" +
            "2023-01-03,100,101,99,100,98,1000\n" +
            "2023-01-04,101,102,100,101,99,1000\n");
        var result = new CsvHistoricalMarketDataImporter().Import(
            specification,
            calendar,
            source,
            CancellationToken.None);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.QualityReport.Diagnostics));

        return await new HistoricalDatasetArtifactStore(storageRoot).SaveAsync(
            HistoricalDatasetArtifactStore.CreateImportId(),
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            source,
            result,
            CancellationToken.None);
    }

    private sealed class CachedListReader(
        ImmutableArray<HistoricalDatasetStoredImport> listedDatasets,
        HistoricalDatasetArtifactStore store) : IHistoricalDatasetWorkspaceReader
    {
        public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(listedDatasets);

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
            store.GetAsync(importId, cancellationToken);
    }

    private sealed class DelayedSelectionReader(
        HistoricalDatasetStoredImport first,
        HistoricalDatasetStoredImport second,
        Task<HistoricalDatasetStoredImport> pendingFirst) : IHistoricalDatasetWorkspaceReader
    {
        public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(ImmutableArray.Create(first, second));

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
            string.Equals(importId, first.ImportId, StringComparison.Ordinal)
                ? pendingFirst
                : Task.FromResult(second);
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
