using System.ComponentModel;
using System.Windows;
using Aetherion.Desktop.MarketData;

namespace Aetherion.Desktop.Views;

public partial class HistoricalImportWindow : Window
{
    private readonly HistoricalImportViewModel _viewModel;
    private bool _closeWhenImportStops;

    public HistoricalImportWindow(HistoricalImportViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _viewModel.CloseRequested += OnCloseRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        if (_viewModel.CanClose)
        {
            Close();
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_viewModel.IsImporting)
        {
            return;
        }

        e.Cancel = true;
        _closeWhenImportStops = true;
        _viewModel.ImportCancelCommand.Execute(null);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_closeWhenImportStops && e.PropertyName == nameof(HistoricalImportViewModel.IsImporting) && !_viewModel.IsImporting)
        {
            _closeWhenImportStops = false;
            Close();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        Closing -= OnWindowClosing;
        Closed -= OnWindowClosed;
    }
}
