using System.Collections.ObjectModel;
using System.IO;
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
    private readonly SelectedDatasetContext _datasetContext;
    private readonly ILogger<MarketDataViewModel> _logger;
    private readonly List<HistoricalDatasetListItem> _allDatasets = [];
    private CancellationTokenSource? _selectionCancellation;
    private long _selectionVersion;
    private string _filterText = string.Empty;
    private HistoricalDatasetListItem? _selectedDataset;
    private HistoricalDatasetDetails? _selectedDetails;
    private HistoricalDatasetLoadState _loadState = HistoricalDatasetLoadState.NoSelection;
    private string _statusMessage = "No historical datasets have been loaded.";

    public MarketDataViewModel(
        IHistoricalDatasetWorkspaceReader reader,
        SelectedDatasetContext datasetContext,
        ILogger<MarketDataViewModel> logger,
        string? storageRoot = null)
    {
        _reader = reader;
        _datasetContext = datasetContext;
        _logger = logger;
        StorageRoot = storageRoot ?? HistoricalDatasetWorkspaceReader.GetDefaultStorageRoot();
    }

    public string Title => "Market Data";

    public string AvailabilityLabel => "AVAILABLE - LOCAL DATA";

    public string Description => "Browse locally stored, verified historical datasets.";

    public string StorageRoot { get; }

    public ObservableCollection<HistoricalDatasetListItem> Datasets { get; } = [];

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

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var storedDatasets = await _reader.ListAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var selectedImportId = SelectedDataset?.ImportId;
            _allDatasets.Clear();
            _allDatasets.AddRange(storedDatasets.Select(CreateListItem));
            ApplyFilter();

            if (selectedImportId is not null)
            {
                var refreshedSelection = _allDatasets.FirstOrDefault(
                    dataset => string.Equals(dataset.ImportId, selectedImportId, StringComparison.Ordinal));
                if (refreshedSelection is null)
                {
                    SelectedDataset = null;
                    LoadState = HistoricalDatasetLoadState.Unavailable;
                    StatusMessage = "The previously selected dataset is no longer available.";
                }
                else
                {
                    SelectedDataset = refreshedSelection;
                }
            }
            else
            {
                StatusMessage = _allDatasets.Count == 0
                    ? "No historical datasets are available in local storage."
                    : $"Found {_allDatasets.Count} historical dataset(s). Select a dataset to verify and browse it.";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusMessage = "Dataset discovery was canceled.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to discover historical datasets in {StorageRoot}.", StorageRoot);
            StatusMessage = "Dataset discovery failed. See application logs for details.";
        }
    }

    private void OnSelectedDatasetChanged(HistoricalDatasetListItem? value)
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
            return;
        }

        _selectionCancellation = new CancellationTokenSource();
        var cancellationToken = _selectionCancellation.Token;
        LoadState = HistoricalDatasetLoadState.Loading;
        StatusMessage = $"Verifying and loading {value.Instrument.Symbol} dataset {value.ImportId}...";
        SelectionLoadTask = LoadSelectionAsync(value, version, cancellationToken);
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
        var filter = FilterText.Trim();
        var visibleDatasets = string.IsNullOrEmpty(filter)
            ? _allDatasets
            : _allDatasets.Where(dataset =>
                dataset.Instrument.Symbol.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || dataset.Instrument.InstrumentId.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || dataset.DatasetIdentifier.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || dataset.ImportId.Contains(filter, StringComparison.OrdinalIgnoreCase));

        Datasets.Clear();
        foreach (var dataset in visibleDatasets)
        {
            Datasets.Add(dataset);
        }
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
