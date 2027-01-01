using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.MarketData.Historical;
using Aetherion.Desktop.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop.MarketData;

public sealed partial class MarketDataViewModel : ObservableObject, IDesktopPageViewModel, IDisposable
{
    private readonly IHistoricalDatasetWorkspaceReader _reader;
    private readonly IHistoricalImportDialogService? _importDialogService;
    private readonly SelectedDatasetContext _datasetContext;
    private readonly ILogger<MarketDataViewModel> _logger;
    private readonly ObservableCollection<HistoricalDatasetListItem> _datasets = [];
    private ICollectionView? _datasetsView;
    private CancellationTokenSource? _selectionCancellation;
    private long _selectionVersion;
    private bool _selectionChangedDuringRefresh;
    private bool _reconcilingDatasets;
    private bool _isRefreshing;
    private string _filterText = string.Empty;
    private HistoricalDatasetListItem? _selectedDataset;
    private HistoricalDatasetDetails? _selectedDetails;
    private HistoricalDatasetLoadState _loadState = HistoricalDatasetLoadState.NoSelection;
    private string _statusMessage = "No historical datasets have been loaded.";

    public MarketDataViewModel(
        IHistoricalDatasetWorkspaceReader reader,
        SelectedDatasetContext datasetContext,
        ILogger<MarketDataViewModel> logger,
        string? storageRoot = null,
        IHistoricalImportDialogService? importDialogService = null)
    {
        _reader = reader;
        _datasetContext = datasetContext;
        _logger = logger;
        _importDialogService = importDialogService;
        StorageRoot = storageRoot ?? HistoricalDatasetWorkspaceReader.GetDefaultStorageRoot();
    }

    public string Title => "Market Data";

    public string AvailabilityLabel => "AVAILABLE - LOCAL DATA";

    public string Description => "Browse locally stored, verified historical datasets.";

    public string StorageRoot { get; }

    public ObservableCollection<HistoricalDatasetListItem> Datasets => _datasets;

    public ICollectionView DatasetsView => _datasetsView ??= CreateDatasetsView();

    public ObservableCollection<HistoricalDatasetObservation> Observations { get; } = [];

    public Task SelectionLoadTask { get; private set; } = Task.CompletedTask;

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ApplyFilter();
            }
        }
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (SetProperty(ref _isRefreshing, value))
            {
                OnPropertyChanged(nameof(CanSelectDataset));
                OnPropertyChanged(nameof(CanImportCsv));
                ImportCsvCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanSelectDataset => !IsRefreshing;

    public bool CanImportCsv => !IsRefreshing;

    public HistoricalDatasetListItem? SelectedDataset
    {
        get => _selectedDataset;
        set
        {
            if (SetProperty(ref _selectedDataset, value))
            {
                OnSelectedDatasetChanged(value);
            }
        }
    }

    public HistoricalDatasetDetails? SelectedDetails
    {
        get => _selectedDetails;
        private set => SetProperty(ref _selectedDetails, value);
    }

    public HistoricalDatasetLoadState LoadState
    {
        get => _loadState;
        private set => SetProperty(ref _loadState, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    [RelayCommand(CanExecute = nameof(CanImportCsv))]
    private async Task ImportCsvAsync()
    {
        if (_importDialogService is null)
        {
            StatusMessage = "CSV import is not configured in this application instance.";
            return;
        }

        HistoricalImportDialogResult? importResult;
        try
        {
            importResult = _importDialogService.ShowDialog();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The historical CSV import dialog failed to open.");
            StatusMessage = "The import dialog could not be opened. See application logs for details.";
            return;
        }

        if (importResult is null)
        {
            return;
        }

        if (!importResult.ImportSucceeded || string.IsNullOrWhiteSpace(importResult.ImportId))
        {
            StatusMessage = importResult.StatusMessage;
            return;
        }

        FilterText = string.Empty;
        await RefreshAsync(CancellationToken.None);
        if (LoadState == HistoricalDatasetLoadState.Failed)
        {
            StatusMessage = $"Import {importResult.ImportId} was persisted, but catalog refresh failed; no newly imported dataset was loaded. {StatusMessage}";
            return;
        }

        if (LoadState == HistoricalDatasetLoadState.Canceled)
        {
            StatusMessage = $"Import {importResult.ImportId} was persisted, but catalog refresh was canceled; no newly imported dataset was loaded.";
            return;
        }

        var importedDataset = Datasets.FirstOrDefault(dataset =>
            string.Equals(dataset.ImportId, importResult.ImportId, StringComparison.Ordinal));
        if (importedDataset is null)
        {
            _logger.LogWarning(
                "Persisted historical import {ImportId} was not found in the refreshed verified catalog.",
                importResult.ImportId);
            StatusMessage = $"Import {importResult.ImportId} was persisted, but it was not found in the refreshed catalog and was not loaded.";
            return;
        }

        SelectedDataset = importedDataset;
        var selectionLoad = SelectionLoadTask;
        await selectionLoad;
        if (SelectedDataset is not null
            && string.Equals(SelectedDataset.ImportId, importResult.ImportId, StringComparison.Ordinal)
            && LoadState == HistoricalDatasetLoadState.Loaded)
        {
            StatusMessage = $"Import {importResult.ImportId} was persisted, rediscovered, and verified for browsing.";
            return;
        }

        if (SelectedDataset is not null
            && string.Equals(SelectedDataset.ImportId, importResult.ImportId, StringComparison.Ordinal))
        {
            StatusMessage = $"Import {importResult.ImportId} was persisted, but verified retrieval did not complete: {StatusMessage}";
            return;
        }

        StatusMessage = $"Import {importResult.ImportId} was persisted; the active selection changed before its verified retrieval completed.";
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (IsRefreshing)
        {
            return;
        }

        var selectedImportId = SelectedDataset?.ImportId;
        _selectionChangedDuringRefresh = false;
        IsRefreshing = true;
        InvalidateDatasetData();
        LoadState = HistoricalDatasetLoadState.Discovering;
        StatusMessage = "Refreshing and verifying locally stored datasets...";

        try
        {
            var storedDatasets = await _reader.ListAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            ReplaceDatasets(storedDatasets);
            var requestedImportId = _selectionChangedDuringRefresh
                ? SelectedDataset?.ImportId
                : selectedImportId;
            if (requestedImportId is null)
            {
                SelectedDataset = null;
                LoadState = HistoricalDatasetLoadState.NoSelection;
                StatusMessage = Datasets.Count == 0
                    ? "No historical datasets are available in local storage."
                    : $"Found {Datasets.Count} historical dataset(s). Select a dataset to verify and browse it.";
                return;
            }

            var refreshedSelection = Datasets.FirstOrDefault(
                dataset => string.Equals(dataset.ImportId, requestedImportId, StringComparison.Ordinal));
            if (refreshedSelection is null)
            {
                SelectedDataset = null;
                LoadState = HistoricalDatasetLoadState.Unavailable;
                StatusMessage = "The previously selected dataset is no longer available.";
                return;
            }

            SelectedDataset = refreshedSelection;
            _selectionChangedDuringRefresh = false;
            while (true)
            {
                await StartSelectionLoad(refreshedSelection, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (!_selectionChangedDuringRefresh)
                {
                    break;
                }

                var nextImportId = SelectedDataset?.ImportId;
                _selectionChangedDuringRefresh = false;
                if (nextImportId is null)
                {
                    InvalidateDatasetData();
                    LoadState = HistoricalDatasetLoadState.NoSelection;
                    StatusMessage = "No dataset selected.";
                    return;
                }

                var nextSelection = Datasets.FirstOrDefault(
                    dataset => string.Equals(dataset.ImportId, nextImportId, StringComparison.Ordinal));
                if (nextSelection is null)
                {
                    InvalidateDatasetData();
                    SelectedDataset = null;
                    LoadState = HistoricalDatasetLoadState.Unavailable;
                    StatusMessage = "The selected dataset is no longer available.";
                    return;
                }

                SelectedDataset = nextSelection;
                _selectionChangedDuringRefresh = false;
                refreshedSelection = nextSelection;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ClearCatalogAfterRefreshFailure();
            LoadState = HistoricalDatasetLoadState.Canceled;
            StatusMessage = "Dataset refresh was canceled; displayed dataset information and verified context were cleared.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to discover historical datasets in {StorageRoot}.", StorageRoot);
            ClearCatalogAfterRefreshFailure();
            LoadState = HistoricalDatasetLoadState.Failed;
            StatusMessage = "Dataset discovery failed; displayed dataset information and verified context were cleared. See application logs for details.";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private void OnSelectedDatasetChanged(HistoricalDatasetListItem? value)
    {
        if (IsRefreshing)
        {
            if (!_reconcilingDatasets)
            {
                _selectionChangedDuringRefresh = true;
                _selectionCancellation?.Cancel();
            }

            return;
        }

        _ = StartSelectionLoad(value);
    }

    private Task StartSelectionLoad(HistoricalDatasetListItem? value, CancellationToken refreshToken = default)
    {
        _selectionCancellation?.Cancel();
        _selectionCancellation?.Dispose();
        _selectionCancellation = null;
        var version = Interlocked.Increment(ref _selectionVersion);

        Observations.Clear();
        SelectedDetails = null;
        _datasetContext.Clear();

        if (value is null)
        {
            LoadState = HistoricalDatasetLoadState.NoSelection;
            StatusMessage = "No dataset selected.";
            SelectionLoadTask = Task.CompletedTask;
            return SelectionLoadTask;
        }

        _selectionCancellation = refreshToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(refreshToken)
            : new CancellationTokenSource();
        var cancellationToken = _selectionCancellation.Token;
        LoadState = HistoricalDatasetLoadState.Loading;
        StatusMessage = $"Verifying and loading {value.Instrument.Symbol} dataset {value.ImportId}...";
        SelectionLoadTask = LoadSelectionAsync(value, version, cancellationToken);
        return SelectionLoadTask;
    }

    private async Task LoadSelectionAsync(
        HistoricalDatasetListItem selection,
        long version,
        CancellationToken cancellationToken)
    {
        try
        {
            var storedDataset = await _reader.GetAsync(selection.ImportId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (!IsCurrentSelection(selection, version))
            {
                return;
            }

            if (!string.Equals(storedDataset.ImportId, selection.ImportId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("The retrieved dataset identity did not match the selected package.");
            }

            var result = storedDataset.Result;
            if (!result.Succeeded)
            {
                throw new InvalidDataException("The selected stored dataset is not a successful historical import.");
            }

            var specification = result.Specification;
            Observations.Clear();
            foreach (var observation in result.Observations)
            {
                Observations.Add(observation);
            }

            SelectedDetails = CreateDetails(storedDataset);
            _datasetContext.SetVerifiedDataset(
                specification.Instrument,
                storedDataset.ImportId,
                result.ResearchFingerprint.ToString());
            LoadState = HistoricalDatasetLoadState.Loaded;
            StatusMessage = $"Verified {Observations.Count} historical observation(s) for {specification.Instrument.Symbol}.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (IsCurrentSelection(selection, version))
            {
                LoadState = HistoricalDatasetLoadState.Canceled;
                StatusMessage = "Dataset retrieval was canceled.";
            }
        }
        catch (Exception exception)
        {
            if (!IsCurrentSelection(selection, version))
            {
                return;
            }

            var packageDirectory = Path.Combine(StorageRoot, "historical-data", "imports", selection.ImportId);
            if (!Directory.Exists(packageDirectory))
            {
                _logger.LogWarning(exception, "Selected historical dataset {ImportId} is no longer available.", selection.ImportId);
                LoadState = HistoricalDatasetLoadState.Unavailable;
                StatusMessage = "The selected dataset is unavailable. Refresh the dataset list and try again.";
                return;
            }

            _logger.LogError(exception, "Failed to retrieve or verify historical dataset {ImportId}.", selection.ImportId);
            Observations.Clear();
            SelectedDetails = null;
            _datasetContext.Clear();
            LoadState = HistoricalDatasetLoadState.Failed;
            StatusMessage = "Dataset retrieval or integrity verification failed. See application logs for details.";
        }
    }

    private void ApplyFilter()
    {
        _datasetsView?.Refresh();
        if (SelectedDataset is not null && !MatchesFilter(SelectedDataset, FilterText))
        {
            SelectedDataset = null;
            StatusMessage = "The filter hides the selected dataset; selection and verified context were cleared.";
        }
    }

    private bool IsDatasetVisible(object item) =>
        item is HistoricalDatasetListItem dataset && MatchesFilter(dataset, FilterText);

    private ICollectionView CreateDatasetsView()
    {
        var view = CollectionViewSource.GetDefaultView(Datasets);
        view.Filter = IsDatasetVisible;
        return view;
    }

    private static bool MatchesFilter(HistoricalDatasetListItem dataset, string filterText)
    {
        var filter = filterText.Trim();
        return string.IsNullOrEmpty(filter)
            || dataset.Instrument.Symbol.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || dataset.Instrument.InstrumentId.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || dataset.SourceIdentifier.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || dataset.DatasetIdentifier.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || dataset.ImportId.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void ReplaceDatasets(IEnumerable<HistoricalDatasetStoredImport> storedDatasets)
    {
        var existingById = Datasets.ToDictionary(dataset => dataset.ImportId, StringComparer.Ordinal);
        var desired = storedDatasets
            .Where(stored => stored.Result.Succeeded)
            .Select(stored => existingById.TryGetValue(stored.ImportId, out var existing)
                ? existing
                : CreateListItem(stored))
            .ToArray();
        var desiredIds = desired.Select(dataset => dataset.ImportId).ToHashSet(StringComparer.Ordinal);

        _reconcilingDatasets = true;
        try
        {
            for (var index = Datasets.Count - 1; index >= 0; index--)
            {
                if (!desiredIds.Contains(Datasets[index].ImportId))
                {
                    Datasets.RemoveAt(index);
                }
            }

            for (var targetIndex = 0; targetIndex < desired.Length; targetIndex++)
            {
                if (targetIndex < Datasets.Count
                    && string.Equals(Datasets[targetIndex].ImportId, desired[targetIndex].ImportId, StringComparison.Ordinal))
                {
                    continue;
                }

                var existingIndex = -1;
                for (var index = targetIndex + 1; index < Datasets.Count; index++)
                {
                    if (string.Equals(Datasets[index].ImportId, desired[targetIndex].ImportId, StringComparison.Ordinal))
                    {
                        existingIndex = index;
                        break;
                    }
                }

                if (existingIndex >= 0)
                {
                    Datasets.Move(existingIndex, targetIndex);
                }
                else
                {
                    Datasets.Insert(targetIndex, desired[targetIndex]);
                }
            }
        }
        finally
        {
            _reconcilingDatasets = false;
        }
    }

    private void InvalidateDatasetData()
    {
        _selectionCancellation?.Cancel();
        _selectionCancellation?.Dispose();
        _selectionCancellation = null;
        Interlocked.Increment(ref _selectionVersion);
        SelectionLoadTask = Task.CompletedTask;
        Observations.Clear();
        SelectedDetails = null;
        _datasetContext.Clear();
    }

    private void ClearCatalogAfterRefreshFailure()
    {
        InvalidateDatasetData();
        SelectedDataset = null;
        Datasets.Clear();
        _datasetsView?.Refresh();
    }

    private bool IsCurrentSelection(HistoricalDatasetListItem selection, long version) =>
        version == Volatile.Read(ref _selectionVersion)
        && SelectedDataset is not null
        && string.Equals(SelectedDataset.ImportId, selection.ImportId, StringComparison.Ordinal);

    private static HistoricalDatasetListItem CreateListItem(HistoricalDatasetStoredImport storedDataset)
    {
        var result = storedDataset.Result;
        var quality = result.QualityReport;
        return new HistoricalDatasetListItem(
            storedDataset.ImportId,
            result.Specification.DatasetIdentifier,
            result.Specification.SourceIdentifier ?? "Unavailable",
            result.Specification.Instrument,
            result.SourceSha256,
            result.ResearchFingerprint.ToString(),
            result.Observations.Length,
            quality.EarliestSession,
            quality.LatestSession,
            result.Specification.PriceAdjustmentPolicy,
            result.ReadinessAssessment.Status);
    }

    private static HistoricalDatasetDetails CreateDetails(HistoricalDatasetStoredImport storedDataset)
    {
        var result = storedDataset.Result;
        var specification = result.Specification;
        var quality = result.QualityReport;
        var readiness = result.ReadinessAssessment;
        var limitations = new List<string>();

        if (!readiness.AvailabilityMetadataComplete)
        {
            limitations.Add("Historical data-availability metadata is incomplete or unavailable.");
        }

        if (!readiness.RevisionMetadataComplete)
        {
            limitations.Add("Provider revision metadata is incomplete or unavailable.");
        }

        if (!readiness.AdjustmentSemanticsKnown)
        {
            limitations.Add("Price-adjustment semantics are unknown.");
        }

        return new HistoricalDatasetDetails(
            storedDataset.ImportId,
            specification.DatasetIdentifier,
            specification.SourceIdentifier ?? "Unavailable",
            specification.SourceFormat,
            specification.SourceFormatVersion,
            $"{specification.Instrument.Symbol} ({specification.Instrument.InstrumentId})",
            result.SourceSha256,
            result.ResearchFingerprint.ToString(),
            storedDataset.ImportedAtUtc,
            result.Observations.Length,
            FormatDate(quality.EarliestSession, quality.LatestSession),
            specification.PriceAdjustmentPolicy == Aetherion.Domain.MarketData.PriceAdjustmentPolicy.ProviderDefined
                ? $"{specification.PriceAdjustmentPolicy}: {specification.ProviderAdjustmentMethodology ?? "Unavailable"}"
                : specification.PriceAdjustmentPolicy.ToString(),
            specification.VolumeAdjustmentPolicy == HistoricalVolumeAdjustmentPolicy.ProviderDefined
                ? $"{specification.VolumeAdjustmentPolicy}: {specification.ProviderVolumeAdjustmentMethodology ?? "Unavailable"}"
                : specification.VolumeAdjustmentPolicy.ToString(),
            specification.ProviderRevisionIdentifier ?? "Unavailable",
            specification.AvailabilityPolicy.ToString(),
            specification.SourceRetrievedAtUtc,
            readiness.Status.ToString(),
            quality.MissingTradingSessions,
            quality.RejectedRows,
            quality.WarningCount,
            quality.ErrorCount,
            quality.Diagnostics.IsDefaultOrEmpty
                ? "No quality diagnostics reported."
                : string.Join(Environment.NewLine, quality.Diagnostics.Select(diagnostic => diagnostic.ToString())),
            readiness.Reasons.IsDefaultOrEmpty
                ? "No readiness limitations reported."
                : string.Join(Environment.NewLine, readiness.Reasons),
            limitations.Count == 0
                ? "Availability, revision, and adjustment metadata are reported complete by the existing readiness assessment; this does not establish suitability for every experiment."
                : string.Join(Environment.NewLine, limitations));
    }

    private static string FormatDate(DateOnly? first, DateOnly? last) =>
        first is null || last is null
            ? "Unavailable"
            : $"{first.Value:yyyy-MM-dd} to {last.Value:yyyy-MM-dd}";

    public void Dispose()
    {
        _selectionCancellation?.Cancel();
        _selectionCancellation?.Dispose();
    }
}
