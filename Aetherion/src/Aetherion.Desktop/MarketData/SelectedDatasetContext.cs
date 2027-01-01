using Aetherion.Domain.Entities;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aetherion.Desktop.MarketData;

public sealed partial class SelectedDatasetContext : ObservableObject
{
    private Instrument? _selectedInstrument;
    private string? _selectedDatasetImportId;
    private string? _researchFingerprint;

    public Instrument? SelectedInstrument
    {
        get => _selectedInstrument;
        private set
        {
            if (SetProperty(ref _selectedInstrument, value))
            {
                OnPropertyChanged(nameof(HeaderText));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string? SelectedDatasetImportId
    {
        get => _selectedDatasetImportId;
        private set
        {
            if (SetProperty(ref _selectedDatasetImportId, value))
            {
                OnPropertyChanged(nameof(HeaderText));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string? ResearchFingerprint
    {
        get => _researchFingerprint;
        private set => SetProperty(ref _researchFingerprint, value);
    }

    public string HeaderText => SelectedInstrument is null
        ? "No dataset selected"
        : $"{SelectedInstrument.Symbol} | {SelectedDatasetImportId}";

    public string StatusText => SelectedInstrument is null
        ? "No market data loaded"
        : $"Verified dataset loaded: {SelectedInstrument.Symbol} | {SelectedDatasetImportId}";

    public void SetVerifiedDataset(Instrument instrument, string importId, string researchFingerprint)
    {
        SelectedInstrument = instrument;
        SelectedDatasetImportId = importId;
        ResearchFingerprint = researchFingerprint;
    }

    public void Clear()
    {
        SelectedInstrument = null;
        SelectedDatasetImportId = null;
        ResearchFingerprint = null;
    }
}
