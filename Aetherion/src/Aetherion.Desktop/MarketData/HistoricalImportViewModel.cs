using System.Globalization;
using System.IO;
using System.Security;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace Aetherion.Desktop.MarketData;

public sealed partial class HistoricalImportViewModel : ObservableObject
{
    private readonly HistoricalDatasetImportWorkflow _workflow;
    private readonly IHistoricalCsvFileSelectionService _fileSelectionService;
    private readonly ILogger<HistoricalImportViewModel> _logger;
    private readonly string _storageRoot;
    private string _sourceFilePath = string.Empty;
    private string _datasetIdentifier = string.Empty;
    private string _instrumentIdentifier = string.Empty;
    private string _symbol = string.Empty;
    private string _exchange = string.Empty;
    private string _currency = string.Empty;
    private string _sourceIdentifier = string.Empty;
    private string _declaredMarket = string.Empty;
    private string _declaredTimeZoneId = string.Empty;
    private string _providerRevisionIdentifier = string.Empty;
    private string _providerAdjustmentMethodology = string.Empty;
    private string _providerVolumeAdjustmentMethodology = string.Empty;
    private string _sourceRetrievedAtUtc = string.Empty;
    private string _exceptionalCalendarClosures = string.Empty;
    private AssetType? _selectedAssetType;
    private PriceAdjustmentPolicy? _selectedPriceAdjustmentPolicy;
    private HistoricalVolumeAdjustmentPolicy? _selectedVolumeAdjustmentPolicy;
    private HistoricalAvailabilityPolicy _availabilityPolicy = HistoricalAvailabilityPolicy.UnknownHistoricalAvailability;
    private HistoricalMissingSessionPolicy _missingSessionPolicy = HistoricalMissingSessionPolicy.RejectImport;
    private HistoricalDuplicateSessionPolicy _duplicateSessionPolicy = HistoricalDuplicateSessionPolicy.RejectImport;
    private HistoricalInvalidRowPolicy _invalidRowPolicy = HistoricalInvalidRowPolicy.RejectImport;
    private bool _confirmedUsEquityCalendar;
    private bool _importAdjustedCloseColumn;
    private bool _importAvailabilityColumn;
    private bool _importProviderRevisionColumn;
    private bool _closeEqualsAdjustedCloseDeclared;
    private bool _isImporting;
    private bool _hasSuccessfulImport;
    private string _stateText = "Ready";
    private string _statusMessage = "Select a supported CSV file and enter its instrument and source metadata.";
    private string _validationMessage = string.Empty;
    private HistoricalDatasetStoredImport? _storedImport;
    private HistoricalImportDialogResult? _dialogResult;

    public HistoricalImportViewModel(
        HistoricalDatasetImportWorkflow workflow,
        IHistoricalCsvFileSelectionService fileSelectionService,
        ILogger<HistoricalImportViewModel> logger,
        string storageRoot)
    {
        _workflow = workflow;
        _fileSelectionService = fileSelectionService;
        _logger = logger;
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        _storageRoot = storageRoot;
    }

    public event EventHandler? CloseRequested;

    public IReadOnlyList<AssetType> AssetTypes { get; } = [AssetType.Equity, AssetType.Etf];

    public IReadOnlyList<PriceAdjustmentPolicy> PriceAdjustmentPolicies { get; } = Enum.GetValues<PriceAdjustmentPolicy>();

    public IReadOnlyList<HistoricalVolumeAdjustmentPolicy> VolumeAdjustmentPolicies { get; } = Enum.GetValues<HistoricalVolumeAdjustmentPolicy>();

    public IReadOnlyList<HistoricalAvailabilityPolicy> AvailabilityPolicies { get; } =
    [
        HistoricalAvailabilityPolicy.UnknownHistoricalAvailability,
        HistoricalAvailabilityPolicy.ExplicitPerObservation,
    ];

    public IReadOnlyList<HistoricalMissingSessionPolicy> MissingSessionPolicies { get; } = Enum.GetValues<HistoricalMissingSessionPolicy>();

    public IReadOnlyList<HistoricalDuplicateSessionPolicy> DuplicateSessionPolicies { get; } = Enum.GetValues<HistoricalDuplicateSessionPolicy>();

    public IReadOnlyList<HistoricalInvalidRowPolicy> InvalidRowPolicies { get; } = Enum.GetValues<HistoricalInvalidRowPolicy>();

    public string StorageRoot => _storageRoot;

    public string SourceFilePath
    {
        get => _sourceFilePath;
        set => SetConfigurationProperty(ref _sourceFilePath, value);
    }

    public string DatasetIdentifier
    {
        get => _datasetIdentifier;
        set => SetConfigurationProperty(ref _datasetIdentifier, value);
    }

    public string InstrumentIdentifier
    {
        get => _instrumentIdentifier;
        set => SetConfigurationProperty(ref _instrumentIdentifier, value);
    }

    public string Symbol
    {
        get => _symbol;
        set => SetConfigurationProperty(ref _symbol, value);
    }

    public string Exchange
    {
        get => _exchange;
        set => SetConfigurationProperty(ref _exchange, value);
    }

    public string Currency
    {
        get => _currency;
        set => SetConfigurationProperty(ref _currency, value);
    }

    public string SourceIdentifier
    {
        get => _sourceIdentifier;
        set => SetConfigurationProperty(ref _sourceIdentifier, value);
    }

    public string DeclaredMarket
    {
        get => _declaredMarket;
        set => SetConfigurationProperty(ref _declaredMarket, value);
    }

    public string DeclaredTimeZoneId
    {
        get => _declaredTimeZoneId;
        set => SetConfigurationProperty(ref _declaredTimeZoneId, value);
    }

    public string ProviderRevisionIdentifier
    {
        get => _providerRevisionIdentifier;
        set => SetConfigurationProperty(ref _providerRevisionIdentifier, value);
    }

    public string ProviderAdjustmentMethodology
    {
        get => _providerAdjustmentMethodology;
        set => SetConfigurationProperty(ref _providerAdjustmentMethodology, value);
    }

    public string ProviderVolumeAdjustmentMethodology
    {
        get => _providerVolumeAdjustmentMethodology;
        set => SetConfigurationProperty(ref _providerVolumeAdjustmentMethodology, value);
    }

    public string SourceRetrievedAtUtc
    {
        get => _sourceRetrievedAtUtc;
        set => SetConfigurationProperty(ref _sourceRetrievedAtUtc, value);
    }

    public string ExceptionalCalendarClosures
    {
        get => _exceptionalCalendarClosures;
        set => SetConfigurationProperty(ref _exceptionalCalendarClosures, value);
    }

    public AssetType? SelectedAssetType
    {
        get => _selectedAssetType;
        set => SetConfigurationProperty(ref _selectedAssetType, value);
    }

    public PriceAdjustmentPolicy? SelectedPriceAdjustmentPolicy
    {
        get => _selectedPriceAdjustmentPolicy;
        set => SetConfigurationProperty(ref _selectedPriceAdjustmentPolicy, value);
    }

    public HistoricalVolumeAdjustmentPolicy? SelectedVolumeAdjustmentPolicy
    {
        get => _selectedVolumeAdjustmentPolicy;
        set => SetConfigurationProperty(ref _selectedVolumeAdjustmentPolicy, value);
    }

    public HistoricalAvailabilityPolicy AvailabilityPolicy
    {
        get => _availabilityPolicy;
        set => SetConfigurationProperty(ref _availabilityPolicy, value);
    }

    public HistoricalMissingSessionPolicy MissingSessionPolicy
    {
        get => _missingSessionPolicy;
        set => SetConfigurationProperty(ref _missingSessionPolicy, value);
    }

    public HistoricalDuplicateSessionPolicy DuplicateSessionPolicy
    {
        get => _duplicateSessionPolicy;
        set => SetConfigurationProperty(ref _duplicateSessionPolicy, value);
    }

    public HistoricalInvalidRowPolicy InvalidRowPolicy
    {
        get => _invalidRowPolicy;
        set => SetConfigurationProperty(ref _invalidRowPolicy, value);
    }

    public bool ConfirmedUsEquityCalendar
    {
        get => _confirmedUsEquityCalendar;
        set => SetConfigurationProperty(ref _confirmedUsEquityCalendar, value);
    }

    public bool ImportAdjustedCloseColumn
    {
        get => _importAdjustedCloseColumn;
        set => SetConfigurationProperty(ref _importAdjustedCloseColumn, value);
    }

    public bool ImportAvailabilityColumn
    {
        get => _importAvailabilityColumn;
        set => SetConfigurationProperty(ref _importAvailabilityColumn, value);
    }

    public bool ImportProviderRevisionColumn
    {
        get => _importProviderRevisionColumn;
        set => SetConfigurationProperty(ref _importProviderRevisionColumn, value);
    }

    public bool CloseEqualsAdjustedCloseDeclared
    {
        get => _closeEqualsAdjustedCloseDeclared;
        set => SetConfigurationProperty(ref _closeEqualsAdjustedCloseDeclared, value);
    }

    public bool IsImporting
    {
        get => _isImporting;
        private set
        {
            if (SetProperty(ref _isImporting, value))
            {
                OnPropertyChanged(nameof(CanClose));
                OnPropertyChanged(nameof(CanEditConfiguration));
                ImportCommand.NotifyCanExecuteChanged();
                BrowseForCsvCommand.NotifyCanExecuteChanged();
                CloseCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanClose => !IsImporting;

    public bool CanEditConfiguration => !IsImporting && !_hasSuccessfulImport;

    public bool HasSuccessfulImport => _hasSuccessfulImport;

    public string StateText
    {
        get => _stateText;
        private set => SetProperty(ref _stateText, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string ValidationMessage
    {
        get => _validationMessage;
        private set => SetProperty(ref _validationMessage, value);
    }

    public HistoricalDatasetStoredImport? StoredImport
    {
        get => _storedImport;
        private set
        {
            if (SetProperty(ref _storedImport, value))
            {
                OnPropertyChanged(nameof(HasResult));
                OnPropertyChanged(nameof(ImportId));
                OnPropertyChanged(nameof(ResearchFingerprint));
                OnPropertyChanged(nameof(SourceChecksum));
                OnPropertyChanged(nameof(SourceObservationCount));
                OnPropertyChanged(nameof(AcceptedObservationCount));
                OnPropertyChanged(nameof(RejectedObservationCount));
                OnPropertyChanged(nameof(FirstObservationDate));
                OnPropertyChanged(nameof(LastObservationDate));
                OnPropertyChanged(nameof(MissingTradingSessions));
                OnPropertyChanged(nameof(WarningCount));
                OnPropertyChanged(nameof(ErrorCount));
                OnPropertyChanged(nameof(ReadinessStatus));
                OnPropertyChanged(nameof(ReadinessReasons));
                OnPropertyChanged(nameof(QualityDiagnostics));
                OnPropertyChanged(nameof(ProvenanceLimitations));
                OnPropertyChanged(nameof(PriceSemantics));
                OnPropertyChanged(nameof(VolumeSemantics));
                OnPropertyChanged(nameof(ObservationCountsText));
                OnPropertyChanged(nameof(SessionCoverageText));
                OnPropertyChanged(nameof(QualitySummaryText));
            }
        }
    }

    public bool HasResult => StoredImport is not null;

    public string? ImportId => StoredImport?.ImportId;

    public string? ResearchFingerprint => StoredImport?.Result.ResearchFingerprint.ToString();

    public string? SourceChecksum => StoredImport?.Result.SourceSha256;

    public int? SourceObservationCount => StoredImport?.Result.QualityReport.TotalInputRows;

    public int? AcceptedObservationCount => StoredImport?.Result.Observations.Length;

    public int? RejectedObservationCount => StoredImport?.Result.QualityReport.RejectedRows;

    public DateOnly? FirstObservationDate => StoredImport?.Result.QualityReport.EarliestSession;

    public DateOnly? LastObservationDate => StoredImport?.Result.QualityReport.LatestSession;

    public int? MissingTradingSessions => StoredImport?.Result.QualityReport.MissingTradingSessions;

    public int? WarningCount => StoredImport?.Result.QualityReport.WarningCount;

    public int? ErrorCount => StoredImport?.Result.QualityReport.ErrorCount;

    public string ObservationCountsText => StoredImport is null
        ? "Unavailable"
        : $"{StoredImport.Result.QualityReport.TotalInputRows} / {StoredImport.Result.Observations.Length} / {StoredImport.Result.QualityReport.RejectedRows}";

    public string SessionCoverageText => StoredImport is null
        ? "Unavailable"
        : $"{StoredImport.Result.QualityReport.EarliestSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Unavailable"} to {StoredImport.Result.QualityReport.LatestSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Unavailable"}";

    public string QualitySummaryText => StoredImport is null
        ? "Unavailable"
        : $"{StoredImport.Result.QualityReport.MissingTradingSessions} / {StoredImport.Result.QualityReport.WarningCount} / {StoredImport.Result.QualityReport.ErrorCount}";

    public string? ReadinessStatus => StoredImport?.Result.ReadinessAssessment.Status.ToString();

    public string ReadinessReasons => StoredImport is null
        ? string.Empty
        : StoredImport.Result.ReadinessAssessment.Reasons.IsDefaultOrEmpty
            ? "No readiness limitations reported."
            : string.Join(Environment.NewLine, StoredImport.Result.ReadinessAssessment.Reasons);

    public string QualityDiagnostics => StoredImport is null
        ? string.Empty
        : StoredImport.Result.QualityReport.Diagnostics.IsDefaultOrEmpty
            ? "No quality diagnostics reported."
            : string.Join(Environment.NewLine, StoredImport.Result.QualityReport.Diagnostics.Select(diagnostic => diagnostic.ToString()));

    public string ProvenanceLimitations
    {
        get
        {
            if (StoredImport is null)
            {
                return string.Empty;
            }

            var readiness = StoredImport.Result.ReadinessAssessment;
            var limitations = new List<string>();
            if (!readiness.AvailabilityMetadataComplete)
            {
                limitations.Add("Historical availability metadata is explicitly unknown or incomplete.");
            }

            if (!readiness.RevisionMetadataComplete)
            {
                limitations.Add("Provider revision metadata is explicitly unknown or incomplete.");
            }

            if (!readiness.AdjustmentSemanticsKnown)
            {
                limitations.Add("Price-adjustment semantics are unknown or incomplete.");
            }

            return limitations.Count == 0
                ? "The existing readiness assessment reports these provenance fields complete; this does not establish suitability for every experiment."
                : string.Join(Environment.NewLine, limitations);
        }
    }

    public string? PriceSemantics => StoredImport is null
        ? null
        : StoredImport.Result.Specification.PriceAdjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined
            ? $"ProviderDefined: {StoredImport.Result.Specification.ProviderAdjustmentMethodology ?? "Unavailable"}"
            : StoredImport.Result.Specification.PriceAdjustmentPolicy.ToString();

    public string? VolumeSemantics => StoredImport is null
        ? null
        : StoredImport.Result.Specification.VolumeAdjustmentPolicy == HistoricalVolumeAdjustmentPolicy.ProviderDefined
            ? $"ProviderDefined: {StoredImport.Result.Specification.ProviderVolumeAdjustmentMethodology ?? "Unavailable"}"
            : StoredImport.Result.Specification.VolumeAdjustmentPolicy.ToString();

    [RelayCommand(CanExecute = nameof(CanEditConfiguration))]
    private void BrowseForCsv()
    {
        var selectedFile = _fileSelectionService.SelectCsvFile();
        if (string.IsNullOrWhiteSpace(selectedFile))
        {
            return;
        }

        SourceFilePath = selectedFile;
        if (string.IsNullOrWhiteSpace(DatasetIdentifier))
        {
            DatasetIdentifier = Path.GetFileNameWithoutExtension(selectedFile);
        }

        ValidationMessage = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanEditConfiguration), IncludeCancelCommand = true)]
    private async Task ImportAsync(CancellationToken cancellationToken)
    {
        if (!CanEditConfiguration)
        {
            return;
        }

        IsImporting = true;
        StoredImport = null;
        _dialogResult = null;
        OnPropertyChanged(nameof(DialogResult));
        StateText = "Validating configuration";
        StatusMessage = "Validating the selected source and import metadata...";
        ValidationMessage = string.Empty;

        try
        {
            if (!TryCreateConfiguration(out var configuration, out var validationErrors))
            {
                ValidationMessage = string.Join(Environment.NewLine, validationErrors);
                StateText = "Rejected";
                StatusMessage = "Import was not started. Correct the validation issues and retry.";
                _dialogResult = new HistoricalImportDialogResult(false, null, StatusMessage);
                OnPropertyChanged(nameof(DialogResult));
                return;
            }

            StateText = "Importing";
            StatusMessage = "Running the existing historical CSV admission workflow...";
            var outcome = await Task.Run(
                () => _workflow.ImportAsync(configuration, cancellationToken),
                cancellationToken);
            StoredImport = outcome.StoredImport;

            if (outcome.StoredImport.Result.Succeeded)
            {
                _hasSuccessfulImport = true;
                OnPropertyChanged(nameof(HasSuccessfulImport));
                OnPropertyChanged(nameof(CanEditConfiguration));
                ImportCommand.NotifyCanExecuteChanged();
                BrowseForCsvCommand.NotifyCanExecuteChanged();
                StateText = "Completed";
                StatusMessage = outcome.StoredImport.Result.QualityReport.WarningCount > 0
                    ? "Import was admitted and persisted with quality warnings. Review the diagnostics and readiness limitations; close this read-only dialog to return to Market Data."
                    : "Import was admitted and persisted. Review its quality, readiness, and provenance details; close this read-only dialog to return to Market Data.";
                _dialogResult = new HistoricalImportDialogResult(
                    true,
                    outcome.StoredImport.ImportId,
                    StatusMessage);
            }
            else
            {
                StateText = "Rejected";
                StatusMessage = "The existing admission workflow rejected this import. Its diagnostic artifact was persisted but is not available for browsing.";
                _dialogResult = new HistoricalImportDialogResult(
                    false,
                    outcome.StoredImport.ImportId,
                    StatusMessage);
            }

            OnPropertyChanged(nameof(DialogResult));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StateText = "Canceled";
            StatusMessage = "Import canceled. If cancellation occurred during package persistence, any committed package remains stored; refresh the catalog to verify.";
            _dialogResult = new HistoricalImportDialogResult(false, null, StatusMessage);
            OnPropertyChanged(nameof(DialogResult));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Historical CSV import failed for {SourceFilePath}.", SourceFilePath);
            StateText = "Failed";
            StatusMessage = $"Import failed: {exception.Message}";
            _dialogResult = new HistoricalImportDialogResult(false, null, StatusMessage);
            OnPropertyChanged(nameof(DialogResult));
        }
        finally
        {
            IsImporting = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close()
    {
        if (CanClose)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public HistoricalImportDialogResult? DialogResult => _dialogResult;

    private bool SetConfigurationProperty<T>(ref T field, T value) =>
        CanEditConfiguration && SetProperty(ref field, value);

    private bool TryCreateConfiguration(
        out HistoricalDatasetImportConfiguration configuration,
        out List<string> errors)
    {
        configuration = null!;
        errors = [];

        if (string.IsNullOrWhiteSpace(SourceFilePath))
        {
            errors.Add("Select a CSV source file.");
        }
        else
        {
            TryValidateSourceFile(SourceFilePath, errors);
        }

        if (string.IsNullOrWhiteSpace(DatasetIdentifier))
        {
            errors.Add("Dataset identifier is required.");
        }

        if (string.IsNullOrWhiteSpace(InstrumentIdentifier))
        {
            errors.Add("Instrument identifier is required.");
        }

        if (string.IsNullOrWhiteSpace(Symbol))
        {
            errors.Add("Instrument symbol is required.");
        }

        if (string.IsNullOrWhiteSpace(Exchange))
        {
            errors.Add("Exchange or market identifier is required.");
        }

        if (string.IsNullOrWhiteSpace(Currency))
        {
            errors.Add("Currency is required; it is not inferred from the instrument or provider.");
        }

        if (SelectedAssetType is null)
        {
            errors.Add("Select an instrument or asset type.");
        }

        if (SelectedPriceAdjustmentPolicy is null)
        {
            errors.Add("Select a price-adjustment policy. Choose Unknown when the source semantics are not known.");
        }

        if (SelectedVolumeAdjustmentPolicy is null)
        {
            errors.Add("Select a volume-adjustment policy. Choose Unknown when the source semantics are not known.");
        }

        if (!ConfirmedUsEquityCalendar)
        {
            errors.Add("Confirm that the instrument uses the supported us-equity 1.0 trading calendar.");
        }

        if (SelectedPriceAdjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined
            && string.IsNullOrWhiteSpace(ProviderAdjustmentMethodology))
        {
            errors.Add("Provider adjustment methodology is required when price adjustment is ProviderDefined.");
        }

        if (SelectedVolumeAdjustmentPolicy == HistoricalVolumeAdjustmentPolicy.ProviderDefined
            && string.IsNullOrWhiteSpace(ProviderVolumeAdjustmentMethodology))
        {
            errors.Add("Provider volume-adjustment methodology is required when volume adjustment is ProviderDefined.");
        }

        if (AvailabilityPolicy == HistoricalAvailabilityPolicy.ExplicitPerObservation && !ImportAvailabilityColumn)
        {
            errors.Add("ExplicitPerObservation requires importing the DataAvailableAtUtc CSV column.");
        }

        if (AvailabilityPolicy != HistoricalAvailabilityPolicy.ExplicitPerObservation && ImportAvailabilityColumn)
        {
            errors.Add("The DataAvailableAtUtc column requires the ExplicitPerObservation availability policy.");
        }

        DateTimeOffset? sourceRetrievedAtUtc = ParseSourceRetrievedAtUtc(errors);
        DateOnly[] closures = ParseExceptionalClosures(errors);

        if (errors.Count > 0)
        {
            return false;
        }

        try
        {
            var instrument = new Instrument(
                InstrumentIdentifier.Trim(),
                Symbol.Trim(),
                Exchange.Trim(),
                Currency.Trim(),
                SelectedAssetType!.Value);
            var specification = new HistoricalDatasetImportSpecification(
                DatasetIdentifier.Trim(),
                instrument,
                string.IsNullOrWhiteSpace(SourceIdentifier) ? null : SourceIdentifier.Trim(),
                "csv",
                "1",
                Path.GetFileName(SourceFilePath),
                NullIfWhiteSpace(DeclaredMarket),
                NullIfWhiteSpace(DeclaredTimeZoneId),
                SelectedPriceAdjustmentPolicy!.Value,
                SelectedVolumeAdjustmentPolicy!.Value,
                NullIfWhiteSpace(ProviderRevisionIdentifier),
                NullIfWhiteSpace(ProviderAdjustmentMethodology),
                NullIfWhiteSpace(ProviderVolumeAdjustmentMethodology),
                sourceRetrievedAtUtc,
                AvailabilityPolicy,
                HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                MissingSessionPolicy,
                DuplicateSessionPolicy,
                InvalidRowPolicy,
                ImportAdjustedCloseColumn,
                ImportAvailabilityColumn,
                ImportProviderRevisionColumn,
                CloseEqualsAdjustedCloseDeclared,
                closures);
            var calendar = HistoricalImportCalendarResolver.Resolve(specification);
            configuration = new HistoricalDatasetImportConfiguration(
                SourceFilePath,
                _storageRoot,
                specification,
                calendar);
            return true;
        }
        catch (ArgumentException exception)
        {
            errors.Add($"Import metadata is invalid: {exception.Message}");
        }
        catch (NotSupportedException exception)
        {
            errors.Add($"The selected import configuration is unsupported: {exception.Message}");
        }

        return false;
    }

    private static bool TryValidateSourceFile(string sourceFilePath, List<string> errors)
    {
        try
        {
            var file = new FileInfo(sourceFilePath);
            if (!file.Exists)
            {
                errors.Add("The selected source file does not exist.");
                return false;
            }

            if (file.Length == 0)
            {
                errors.Add("The selected source file is empty.");
                return false;
            }

            using var stream = File.Open(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return stream.CanRead;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or SecurityException)
        {
            errors.Add($"The selected source file cannot be read: {exception.Message}");
            return false;
        }
    }

    private DateTimeOffset? ParseSourceRetrievedAtUtc(List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(SourceRetrievedAtUtc))
        {
            return null;
        }

        if (!SourceRetrievedAtUtc.EndsWith('Z')
            || !DateTimeOffset.TryParse(
                SourceRetrievedAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed)
            || parsed.Offset != TimeSpan.Zero)
        {
            errors.Add("Source retrieval time must be a UTC timestamp ending in Z, or remain blank when unknown.");
            return null;
        }

        return parsed;
    }

    private DateOnly[] ParseExceptionalClosures(List<string> errors)
    {
        var values = ExceptionalCalendarClosures.Split(
            [',', ';', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var closures = new List<DateOnly>();
        foreach (var value in values)
        {
            if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var closure))
            {
                errors.Add($"Exceptional calendar closure '{value}' must use yyyy-MM-dd.");
                continue;
            }

            if (!closures.Contains(closure))
            {
                closures.Add(closure);
            }
            else
            {
                errors.Add($"Exceptional calendar closure '{value}' is duplicated.");
            }
        }

        return closures.ToArray();
    }

    private static string? NullIfWhiteSpace(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record HistoricalImportDialogResult(
    bool ImportSucceeded,
    string? ImportId,
    string StatusMessage);
