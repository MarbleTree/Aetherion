using System.Collections.Immutable;
using System.Text;
using System.Windows;
using Aetherion.Application.HistoricalData;
using Aetherion.Desktop.MarketData;
using Aetherion.Desktop.Navigation;
using Aetherion.Desktop.Shell;
using Aetherion.Desktop.Views;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;
using Microsoft.Extensions.Logging.Abstractions;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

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
    public async Task ComboBoxAndPopupItemsUseReadableDarkThemeColors()
    {
        await RunOnStaThread(async () =>
        {
            var window = new Window { Width = 280, Height = 120 };
            AddDesktopThemeResources(window.Resources);
            var comboBox = new ComboBox { ItemsSource = new[] { "Equity", "ETF" }, SelectedIndex = 0 };
            window.Content = comboBox;
            window.Show();
            comboBox.IsDropDownOpen = true;
            window.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var primaryText = (System.Windows.Media.Brush)window.FindResource("PrimaryTextBrush");
            var secondaryText = (System.Windows.Media.Brush)window.FindResource("SecondaryTextBrush");
            var surface = (System.Windows.Media.Brush)window.FindResource("SurfaceBrush");
            var selection = (System.Windows.Media.Brush)window.FindResource("SelectionBrush");
            var item = Assert.IsType<ComboBoxItem>(comboBox.ItemContainerGenerator.ContainerFromIndex(0));

            Assert.Equal(primaryText, comboBox.Foreground);
            Assert.Equal(surface, comboBox.Background);
            Assert.Equal(primaryText, item.Foreground);
            Assert.Equal(selection, item.Background);

            comboBox.IsEnabled = false;
            Assert.Equal(secondaryText, comboBox.Foreground);
            Assert.Equal(secondaryText, item.Foreground);

            var itemStyle = Assert.IsType<Style>(window.FindResource(typeof(ComboBoxItem)));
            Assert.Contains(itemStyle.Triggers.OfType<Trigger>(), trigger =>
                trigger.Property == ComboBoxItem.IsHighlightedProperty && Equals(trigger.Value, true));
            window.Close();
        });
    }

    [Fact]
    public async Task DisabledButtonsAndSelectedObservationGridUseReadableDarkThemeColors()
    {
        await RunOnStaThread(async () =>
        {
            var window = new Window { Width = 480, Height = 260 };
            AddDesktopThemeResources(window.Resources);
            var button = new Button { Content = "Cancel", IsEnabled = false };
            var grid = new DataGrid
            {
                Height = 160,
                IsReadOnly = true,
                AutoGenerateColumns = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
            };
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = "Session",
                Binding = new Binding(nameof(TestObservation.Session)),
            });
            grid.ItemsSource = new[] { new TestObservation("2025-01-02") };

            var content = new StackPanel();
            content.Children.Add(button);
            content.Children.Add(grid);
            window.Content = content;
            window.Show();
            grid.SelectedIndex = 0;
            window.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

            var primaryText = (Brush)window.FindResource("PrimaryTextBrush");
            var secondaryText = (Brush)window.FindResource("SecondaryTextBrush");
            var surface = (Brush)window.FindResource("SurfaceBrush");
            var hover = (Brush)window.FindResource("SurfaceHoverBrush");
            var selection = (Brush)window.FindResource("SelectionBrush");
            var buttonBorder = Assert.IsType<Border>(button.Template.FindName("ButtonBorder", button));
            var buttonContent = Assert.IsType<ContentPresenter>(FindVisualChild<ContentPresenter>(buttonBorder));
            var header = Assert.IsType<DataGridColumnHeader>(FindVisualChild<DataGridColumnHeader>(grid));
            var row = Assert.IsType<DataGridRow>(FindVisualChild<DataGridRow>(grid));
            var cell = Assert.IsType<DataGridCell>(FindVisualChild<DataGridCell>(grid));

            Assert.Equal(secondaryText, button.Foreground);
            Assert.Equal(surface, buttonBorder.Background);
            Assert.Equal("Cancel", buttonContent.Content);
            Assert.Contains(button.Template.Triggers.OfType<Trigger>(), trigger => trigger.Property == UIElement.IsMouseOverProperty);
            Assert.Contains(button.Template.Triggers.OfType<Trigger>(), trigger => trigger.Property == ButtonBase.IsPressedProperty);
            Assert.Contains(button.Template.Triggers.OfType<Trigger>(), trigger =>
                trigger.Property == UIElement.IsEnabledProperty && Equals(trigger.Value, false));
            Assert.Equal(surface, grid.Background);
            Assert.Equal(primaryText, header.Foreground);
            Assert.Equal(hover, header.Background);
            Assert.True(row.IsSelected);
            Assert.Equal(selection, row.Background);
            Assert.Equal(primaryText, cell.Foreground);
            Assert.Equal(selection, cell.Background);

            window.Close();
        });
    }

    [Fact]
    public async Task ClosingProductionImportDialogRefreshesAndLoadsVerifiedDataset()
    {
        using var root = new TemporaryDirectory();
        var storageRoot = Path.Combine(root.Path, "local-market-data");
        var sourcePath = Path.Combine(root.Path, "synthetic-production-flow.csv");
        await File.WriteAllTextAsync(
            sourcePath,
            "Date,Open,High,Low,Close,Volume\n" +
            "2023-01-03,100,101,99,100,1000\n" +
            "2023-01-04,101,102,100,101,1100\n");

        var importViewModel = CreateConfiguredImportViewModel(sourcePath, storageRoot);
        var dialogService = new HistoricalImportDialogService(new FixedImportViewModelServiceProvider(importViewModel));
        var context = new SelectedDatasetContext();
        MarketDataViewModel? workspace = null;

        await RunOnStaThread(async () =>
        {
            workspace = CreateViewModel(
                new HistoricalDatasetWorkspaceReader(storageRoot),
                context,
                storageRoot,
                dialogService);
            var marketDataView = new MarketDataView { DataContext = workspace };
            var window = new Window { Content = marketDataView, Width = 1100, Height = 720 };
            AddDesktopThemeResources(window.Resources);
            window.Show();
            var dialogInteraction = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var interactionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            interactionTimer.Tick += async (_, _) =>
            {
                interactionTimer.Stop();
                try
                {
                    await importViewModel.ImportCommand.ExecuteAsync(null);
                    importViewModel.CloseCommand.Execute(null);
                    dialogInteraction.TrySetResult(true);
                }
                catch (Exception exception)
                {
                    dialogInteraction.TrySetException(exception);
                    importViewModel.CloseCommand.Execute(null);
                }
            };
            interactionTimer.Start();

            await workspace.ImportCsvCommand.ExecuteAsync(null);
            await dialogInteraction.Task;
            window.UpdateLayout();

            Assert.Equal(HistoricalDatasetLoadState.Loaded, workspace.LoadState);
            Assert.NotNull(importViewModel.DialogResult?.ImportId);
            Assert.Equal(importViewModel.DialogResult.ImportId, workspace.SelectedDataset?.ImportId);
            Assert.Equal(importViewModel.DialogResult.ImportId, workspace.SelectedDetails?.ImportId);
            Assert.Equal(2, workspace.Observations.Count);
            Assert.NotNull(workspace.SelectedDetails?.QualityDiagnostics);
            Assert.NotNull(workspace.SelectedDetails?.ProvenanceLimitations);
            Assert.Equal(importViewModel.DialogResult.ImportId, context.SelectedDatasetImportId);

            var listBox = FindVisualChild<ListBox>(marketDataView);
            Assert.NotNull(listBox);
            Assert.Equal(importViewModel.DialogResult.ImportId, (listBox.SelectedItem as HistoricalDatasetListItem)?.ImportId);
            window.Close();
        });

        Assert.NotNull(workspace);
        var stored = await new HistoricalDatasetArtifactStore(storageRoot)
            .GetAsync(importViewModel.DialogResult!.ImportId!, CancellationToken.None);
        Assert.Equal(importViewModel.DialogResult.ImportId, stored.ImportId);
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
    public async Task SelectedDatasetRemovedDuringRefreshIsReportedAsUnavailable()
    {
        using var root = new TemporaryDirectory();
        var removed = await CreateValidPackageAsync(root.Path, "fixture-removed-on-refresh");
        var remaining = await CreateValidPackageAsync(root.Path, "fixture-remains-on-refresh");
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(
            new HistoricalDatasetWorkspaceReader(root.Path),
            context,
            root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectedDataset = viewModel.Datasets.Single(dataset => dataset.ImportId == removed.ImportId);
        await viewModel.SelectionLoadTask;
        Assert.Equal(removed.ImportId, context.SelectedDatasetImportId);

        Directory.Delete(Path.Combine(root.Path, "historical-data", "imports", removed.ImportId), recursive: true);
        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(HistoricalDatasetLoadState.Unavailable, viewModel.LoadState);
        Assert.Contains("no longer available", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Null(viewModel.SelectedDataset);
        Assert.Null(viewModel.SelectedDetails);
        Assert.Empty(viewModel.Observations);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Equal(remaining.ImportId, Assert.Single(viewModel.Datasets).ImportId);
    }

    [Fact]
    public async Task CancelingDiscoveryClearsDisplayedDataWithoutReportingIntegrityFailure()
    {
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(new CancellableListReader(), context, Path.GetTempPath());

        var refresh = viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.RefreshCancelCommand.Execute(null);
        await refresh;

        Assert.Equal(HistoricalDatasetLoadState.Canceled, viewModel.LoadState);
        Assert.Contains("canceled", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("integrity", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Empty(viewModel.Datasets);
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
    public async Task WpfSelectionBindingPreservesVisibleSelectionAndClearsExcludedSelection()
    {
        using var root = new TemporaryDirectory();
        await CreateValidPackageAsync(root.Path, "fixture-filter-a");
        await CreateValidPackageAsync(root.Path, "fixture-filter-b");

        await RunOnStaThread(async () =>
        {
            var reader = new CountingStoreReader(new HistoricalDatasetArtifactStore(root.Path));
            var context = new SelectedDatasetContext();
            var viewModel = CreateViewModel(reader, context, root.Path);
            await viewModel.RefreshCommand.ExecuteAsync(null);

            var listBox = new ListBox { ItemsSource = viewModel.DatasetsView };
            BindingOperations.SetBinding(
                listBox,
                Selector.SelectedItemProperty,
                new System.Windows.Data.Binding(nameof(MarketDataViewModel.SelectedDataset))
                {
                    Source = viewModel,
                    Mode = System.Windows.Data.BindingMode.TwoWay,
                });
            var selected = viewModel.Datasets.Single(dataset => dataset.DatasetIdentifier == "fixture-filter-a");
            listBox.SelectedItem = selected;
            BindingOperations.GetBindingExpression(listBox, Selector.SelectedItemProperty)?.UpdateSource();
            await viewModel.SelectionLoadTask;

            Assert.Same(selected, viewModel.SelectedDataset);
            Assert.Equal(selected.ImportId, context.SelectedDatasetImportId);
            var retrievalCount = reader.GetCount;
            var details = viewModel.SelectedDetails;
            var observationClose = viewModel.Observations[0].Close;

            viewModel.FilterText = "fixture-filter-a";
            listBox.UpdateLayout();
            Assert.Same(selected, listBox.SelectedItem);
            Assert.Same(selected, viewModel.SelectedDataset);
            Assert.Same(details, viewModel.SelectedDetails);
            Assert.Equal(observationClose, viewModel.Observations[0].Close);
            Assert.Equal(selected.ImportId, context.SelectedDatasetImportId);
            Assert.Equal(retrievalCount, reader.GetCount);

            viewModel.FilterText = "fixture-filter-b";
            listBox.UpdateLayout();
            Assert.Null(listBox.SelectedItem);
            Assert.Null(viewModel.SelectedDataset);
            Assert.Null(context.SelectedDatasetImportId);
            Assert.Empty(viewModel.Observations);

            viewModel.FilterText = string.Empty;
            listBox.UpdateLayout();
            Assert.Null(listBox.SelectedItem);
            Assert.Null(viewModel.SelectedDataset);
            Assert.Equal(retrievalCount, reader.GetCount);
        });
    }

    [Fact]
    public async Task ShellNavigationPreservesLoadedWorkspaceAndDoesNotRefreshOnReturn()
    {
        using var root = new TemporaryDirectory();
        await CreateValidPackageAsync(root.Path, "fixture-navigation");
        var reader = new CountingStoreReader(new HistoricalDatasetArtifactStore(root.Path));
        var context = new SelectedDatasetContext();
        var workspace = CreateViewModel(reader, context, root.Path);
        var navigation = new NavigationService(NullLogger<NavigationService>.Instance, workspace);
        var shell = new MainWindowViewModel(
            navigation,
            NullLogger<MainWindowViewModel>.Instance,
            workspace,
            context);

        shell.NavigateCommand.Execute(DesktopDestination.MarketData);
        await workspace.RefreshCommand.ExecutionTask!;
        Assert.Equal(1, reader.ListCount);

        var selected = Assert.Single(workspace.Datasets);
        workspace.SelectedDataset = selected;
        await workspace.SelectionLoadTask;
        var getCount = reader.GetCount;
        var observationClose = workspace.Observations[0].Close;

        shell.NavigateCommand.Execute(DesktopDestination.Dashboard);
        shell.NavigateCommand.Execute(DesktopDestination.MarketData);

        Assert.Same(workspace, navigation.CurrentPage);
        Assert.Same(selected, workspace.SelectedDataset);
        Assert.Equal(HistoricalDatasetLoadState.Loaded, workspace.LoadState);
        Assert.Equal(selected.ImportId, context.SelectedDatasetImportId);
        Assert.Equal(observationClose, workspace.Observations[0].Close);
        Assert.Equal(1, reader.ListCount);
        Assert.Equal(getCount, reader.GetCount);

        await workspace.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(2, reader.ListCount);
        Assert.Equal(getCount + 1, reader.GetCount);
        Assert.Equal(HistoricalDatasetLoadState.Loaded, workspace.LoadState);
        Assert.Equal(selected.ImportId, context.SelectedDatasetImportId);
    }

    [Fact]
    public async Task DiscoveryFailureInvalidatesPendingSelectionAndSuccessfulRefreshRecovers()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-refresh-failure");
        var reader = new CountingStoreReader(new HistoricalDatasetArtifactStore(root.Path));
        var context = new SelectedDatasetContext();
        var viewModel = CreateViewModel(reader, context, root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        var selected = Assert.Single(viewModel.Datasets);
        viewModel.SelectedDataset = selected;
        await viewModel.SelectionLoadTask;
        Assert.Equal(stored.ImportId, context.SelectedDatasetImportId);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(2, reader.GetCount);
        Assert.Equal(HistoricalDatasetLoadState.Loaded, viewModel.LoadState);
        Assert.Equal(stored.ImportId, context.SelectedDatasetImportId);

        viewModel.SelectedDataset = null;
        var pendingSelection = new TaskCompletionSource<HistoricalDatasetStoredImport>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.DelayNextGet(pendingSelection.Task);
        viewModel.SelectedDataset = selected;
        var staleRequest = viewModel.SelectionLoadTask;

        var sourcePath = Path.Combine(root.Path, "historical-data", "imports", stored.ImportId, "source.csv");
        await File.AppendAllTextAsync(sourcePath, "tampered");
        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(HistoricalDatasetLoadState.Failed, viewModel.LoadState);
        Assert.Contains("discovery failed", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(viewModel.Datasets);
        Assert.Null(viewModel.SelectedDataset);
        Assert.Null(viewModel.SelectedDetails);
        Assert.Empty(viewModel.Observations);
        Assert.Null(context.SelectedDatasetImportId);

        pendingSelection.SetResult(stored);
        await staleRequest;
        Assert.Equal(HistoricalDatasetLoadState.Failed, viewModel.LoadState);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Empty(viewModel.Observations);

        Directory.Delete(Path.Combine(root.Path, "historical-data", "imports", stored.ImportId), recursive: true);
        var recovered = await CreateValidPackageAsync(root.Path, "fixture-refresh-recovery");
        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(HistoricalDatasetLoadState.NoSelection, viewModel.LoadState);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Equal(recovered.ImportId, Assert.Single(viewModel.Datasets).ImportId);

        viewModel.SelectedDataset = viewModel.Datasets.Single();
        await viewModel.SelectionLoadTask;
        Assert.Equal(HistoricalDatasetLoadState.Loaded, viewModel.LoadState);
        Assert.Equal(recovered.ImportId, context.SelectedDatasetImportId);
    }

    [Fact]
    public async Task PersistedImportIsRefreshedAndSelectedByExactImportId()
    {
        using var root = new TemporaryDirectory();
        var first = await CreateValidPackageAsync(root.Path, "fixture-import-selection-a");
        var second = await CreateValidPackageAsync(root.Path, "fixture-import-selection-b");
        var reader = new CountingStoreReader(new HistoricalDatasetArtifactStore(root.Path));
        var context = new SelectedDatasetContext();
        var importDialog = new StaticImportDialogService(new HistoricalImportDialogResult(true, second.ImportId, "Admitted."));
        var viewModel = CreateViewModel(reader, context, root.Path, importDialog);

        await viewModel.RefreshCommand.ExecuteAsync(null);
        viewModel.SelectedDataset = viewModel.Datasets.Single(dataset => dataset.ImportId == first.ImportId);
        await viewModel.SelectionLoadTask;
        viewModel.FilterText = "fixture-import-selection-a";

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.Equal(2, reader.ListCount);
        Assert.Equal(string.Empty, viewModel.FilterText);
        Assert.Equal(second.ImportId, viewModel.SelectedDataset?.ImportId);
        Assert.Equal(second.ImportId, viewModel.SelectedDetails?.ImportId);
        Assert.Equal(second.ImportId, context.SelectedDatasetImportId);
        Assert.Equal(HistoricalDatasetLoadState.Loaded, viewModel.LoadState);
        Assert.Contains("persisted, rediscovered, and verified", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersistedImportIsNotReportedAsLoadedWhenCatalogRefreshFails()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-import-refresh-failure");
        var context = new SelectedDatasetContext();
        var importDialog = new StaticImportDialogService(new HistoricalImportDialogResult(true, stored.ImportId, "Admitted."));
        var viewModel = CreateViewModel(new ThrowingListReader(), context, root.Path, importDialog);

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.Equal(HistoricalDatasetLoadState.Failed, viewModel.LoadState);
        Assert.Contains("was persisted, but catalog refresh failed", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("no newly imported dataset was loaded", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rediscovered, and verified", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Empty(viewModel.Observations);
    }

    [Fact]
    public async Task PersistedImportIsNotReportedAsLoadedWhenVerifiedRetrievalFails()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-import-retrieval-failure");
        var context = new SelectedDatasetContext();
        var importDialog = new StaticImportDialogService(new HistoricalImportDialogResult(true, stored.ImportId, "Admitted."));
        var viewModel = CreateViewModel(new ThrowingGetReader(new HistoricalDatasetArtifactStore(root.Path)), context, root.Path, importDialog);

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.Equal(HistoricalDatasetLoadState.Failed, viewModel.LoadState);
        Assert.Contains("was persisted, but verified retrieval did not complete", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Null(context.SelectedDatasetImportId);
        Assert.Empty(viewModel.Observations);
    }

    [Fact]
    public async Task RejectedImportDoesNotDiscardPreviouslyVerifiedSelection()
    {
        using var root = new TemporaryDirectory();
        var stored = await CreateValidPackageAsync(root.Path, "fixture-import-rejection-preserves-selection");
        var context = new SelectedDatasetContext();
        var importDialog = new StaticImportDialogService(new HistoricalImportDialogResult(false, "rejected-import", "Admission rejected."));
        var viewModel = CreateViewModel(new HistoricalDatasetWorkspaceReader(root.Path), context, root.Path, importDialog);
        await viewModel.RefreshCommand.ExecuteAsync(null);
        var selected = Assert.Single(viewModel.Datasets);
        viewModel.SelectedDataset = selected;
        await viewModel.SelectionLoadTask;
        var selectedClose = viewModel.Observations[0].Close;

        await viewModel.ImportCsvCommand.ExecuteAsync(null);

        Assert.Equal(stored.ImportId, viewModel.SelectedDataset?.ImportId);
        Assert.Equal(stored.ImportId, context.SelectedDatasetImportId);
        Assert.Equal(HistoricalDatasetLoadState.Loaded, viewModel.LoadState);
        Assert.Equal(selectedClose, viewModel.Observations[0].Close);
        Assert.Equal("Admission rejected.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task UnsuccessfulStoredImportsAreNotListedAsBrowseableDatasets()
    {
        using var root = new TemporaryDirectory();
        await CreateRejectedPackageAsync(root.Path);
        var viewModel = CreateViewModel(new HistoricalDatasetWorkspaceReader(root.Path), new SelectedDatasetContext(), root.Path);

        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Datasets);
        Assert.Null(viewModel.SelectedDataset);
        Assert.Equal(HistoricalDatasetLoadState.NoSelection, viewModel.LoadState);
    }

    private static MarketDataViewModel CreateViewModel(
        IHistoricalDatasetWorkspaceReader reader,
        SelectedDatasetContext context,
        string storageRoot,
        IHistoricalImportDialogService? importDialogService = null) =>
        new(reader, context, NullLogger<MarketDataViewModel>.Instance, storageRoot, importDialogService);

    private static HistoricalImportViewModel CreateConfiguredImportViewModel(string sourcePath, string storageRoot)
    {
        var viewModel = new HistoricalImportViewModel(
            new HistoricalDatasetImportWorkflow(),
            new StaticCsvFileSelectionService(sourcePath),
            NullLogger<HistoricalImportViewModel>.Instance,
            storageRoot);
        viewModel.BrowseForCsvCommand.Execute(null);
        viewModel.DatasetIdentifier = "production-dialog-flow";
        viewModel.InstrumentIdentifier = "US:NYSE:FLOW";
        viewModel.Symbol = "FLOW";
        viewModel.Exchange = "NYSE";
        viewModel.Currency = "USD";
        viewModel.SelectedAssetType = AssetType.Equity;
        viewModel.SourceIdentifier = "synthetic-test-data";
        viewModel.SelectedPriceAdjustmentPolicy = PriceAdjustmentPolicy.Unknown;
        viewModel.SelectedVolumeAdjustmentPolicy = HistoricalVolumeAdjustmentPolicy.Unknown;
        viewModel.ConfirmedUsEquityCalendar = true;
        return viewModel;
    }

    private static void AddDesktopThemeResources(ResourceDictionary resources)
    {
        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Aetherion.Desktop;component/Resources/Themes/DarkTheme.xaml", UriKind.Relative),
        });
        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Aetherion.Desktop;component/Resources/Styles/Controls.xaml", UriKind.Relative),
        });
    }

    private static T? FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T result)
            {
                return result;
            }

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private static Task RunOnStaThread(Func<Task> action)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(() => _ = ExecuteAsync()));
            Dispatcher.Run();

            async Task ExecuteAsync()
            {
                try
                {
                    await action();
                    completion.SetResult(true);
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private sealed class StaticCsvFileSelectionService(string path) : IHistoricalCsvFileSelectionService
    {
        public string? SelectCsvFile() => path;
    }

    private sealed class FixedImportViewModelServiceProvider(HistoricalImportViewModel viewModel) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(HistoricalImportViewModel) ? viewModel : null;
    }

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

    private static async Task<HistoricalDatasetStoredImport> CreateRejectedPackageAsync(string storageRoot)
    {
        var specification = new HistoricalDatasetImportSpecification(
            "fixture-rejected-import",
            new Instrument("US:NYSE:REJECT", "REJECT", "NYSE", "USD", AssetType.Equity),
            "fixture-source",
            "csv",
            "1",
            "fixture-rejected-import.csv",
            "NYSE",
            "America/New_York",
            PriceAdjustmentPolicy.SplitAdjusted,
            HistoricalVolumeAdjustmentPolicy.Raw,
            providerRevisionIdentifier: null,
            providerAdjustmentMethodology: null,
            providerVolumeAdjustmentMethodology: null,
            sourceRetrievedAtUtc: null,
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
            "2023-01-03,100,98,101,100,99,1000\n");
        var result = new CsvHistoricalMarketDataImporter().Import(
            specification,
            new UsEquityTradingCalendar("NYSE", []),
            source,
            CancellationToken.None);
        Assert.False(result.Succeeded);

        return await new HistoricalDatasetArtifactStore(storageRoot).SaveAsync(
            HistoricalDatasetArtifactStore.CreateImportId(),
            DateTimeOffset.UtcNow,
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

    private sealed class CountingStoreReader(HistoricalDatasetArtifactStore store) : IHistoricalDatasetWorkspaceReader
    {
        private Task<HistoricalDatasetStoredImport>? _nextGet;

        public int ListCount { get; private set; }

        public int GetCount { get; private set; }

        public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken)
        {
            ListCount++;
            return store.ListAsync(cancellationToken);
        }

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken)
        {
            GetCount++;
            var nextGet = _nextGet;
            _nextGet = null;
            return nextGet ?? store.GetAsync(importId, cancellationToken);
        }

        public void DelayNextGet(Task<HistoricalDatasetStoredImport> pendingGet) => _nextGet = pendingGet;
    }

    private sealed class CancellableListReader : IHistoricalDatasetWorkspaceReader
    {
        public async Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return ImmutableArray<HistoricalDatasetStoredImport>.Empty;
        }

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
            throw new NotSupportedException("No dataset retrieval is expected in the cancellation test.");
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

    private sealed record TestObservation(string Session);

    private sealed class ThrowingListReader : IHistoricalDatasetWorkspaceReader
    {
        public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromException<ImmutableArray<HistoricalDatasetStoredImport>>(new IOException("Catalog is unavailable."));

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
            throw new NotSupportedException("Catalog failure prevents retrieval.");
    }

    private sealed class ThrowingGetReader(HistoricalDatasetArtifactStore store) : IHistoricalDatasetWorkspaceReader
    {
        public Task<ImmutableArray<HistoricalDatasetStoredImport>> ListAsync(CancellationToken cancellationToken) =>
            store.ListAsync(cancellationToken);

        public Task<HistoricalDatasetStoredImport> GetAsync(string importId, CancellationToken cancellationToken) =>
            Task.FromException<HistoricalDatasetStoredImport>(new IOException("Verified retrieval failed."));
    }

    private sealed class StaticImportDialogService(HistoricalImportDialogResult? result) : IHistoricalImportDialogService
    {
        public HistoricalImportDialogResult? ShowDialog() => result;
    }
}
