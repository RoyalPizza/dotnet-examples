using MEC.Core;
using MEC.Db;
using MEC.Sorters;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace MEC.Views;

public class PierViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public ObservableCollection<Pier> Piers { get; init; }
    public ICommand CancelPressedCommand { get; }
    public ICommand ConfirmPressedCommand { get; }
    public Window? Window { get; set; }

    private Pier? _selectedPier;
    public Pier? SelectedPier
    {
        get => _selectedPier;
        set
        {
            _selectedPier = value;
            OnPropertyChanged(nameof(SelectedPier));
            ConfirmEnabled = value != null;
        }
    }

    private bool _confirmEnabled = false;
    public bool ConfirmEnabled
    {
        get => _confirmEnabled;
        private set
        {
            if (_confirmEnabled != value)
            {
                _confirmEnabled = value;
                OnPropertyChanged(nameof(ConfirmEnabled));
            }
        }
    }

    private readonly ILogger<TroubleViewModel> _logger;
    private readonly SorterService _sorterService;
    private readonly AppState _appState;
    private readonly string _pseudo;
    private bool _closed = false;

    public PierViewModel()
    {
        _logger = AppHost.shared.GetLogger<TroubleViewModel>();
        _sorterService = AppHost.shared.GetService<SorterService>();
        _appState = AppHost.shared.GetService<AppState>();

        // Remember which bag this dialog was opened for.
        _pseudo = _appState.Pseudo;
        _appState.PropertyChanged += AppState_PropertyChanged;

        Piers = new ObservableCollection<Pier>();
        CancelPressedCommand = new RelayCommand(CancelPressed);
        ConfirmPressedCommand = new RelayCommand(ConfirmPressed);
    }

    public void Closed()
    {
        _closed = true;
        _appState.PropertyChanged -= AppState_PropertyChanged;
    }

    private void AppState_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AppState.Pseudo))
            return;

        // The bag changed while this dialog was open. Cancel so the choice isn't applied to the new bag.
        // PropertyChanged can be raised off the UI thread, so marshal the close.
        Window?.Dispatcher.InvokeAsync(() =>
        {
            if (!_closed)
                CancelPressed();
        });
    }


    private void CancelPressed()
    {
        if (Window == null)
            return;

        Window.DialogResult = false;
        Window.Close();
    }

    private void ConfirmPressed()
    {
        if (Window == null || SelectedPier == null)
            return;

        // The bag may have changed before the auto-close had a chance to run.
        if (_appState.Pseudo != _pseudo)
        {
            CancelPressed();
            return;
        }

        _appState.IATA = "";
        _appState.Destination = _sorterService.GetPierDestination(SelectedPier);

        Window.DialogResult = true;
        Window.Close();
    }

    public void Loaded()
    {
        Piers.Clear();
        foreach (var pier in _sorterService.GetPiers())
            Piers.Add(pier);
        OnPropertyChanged(nameof(Piers));

    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}