using MEC.Core;
using MEC.Sorters;
using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace MEC.Views;

public class TroubleViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand CancelPressedCommand { get; }
    public ICommand ConfirmPressedCommand { get; }
    public Window? Window { get; set; }

    private string _description = "Click 'Confirm' if this bag cannot be sorted because it is missing a tag and/or its destination cannot be determined. To dispatch using another method, click 'Cancel'.";
    public string Description
    {
        get => _description;
        set
        {
            if (_description != value)
            {
                _description = value;
                OnPropertyChanged(nameof(Description));
            }
        }
    }

    private readonly ILogger<TroubleViewModel> _logger;
    private readonly SorterService _sorterService;
    private readonly AppState _appState;
    private readonly string _pseudo;
    private bool _closed = false;

    public TroubleViewModel()
    {
        _logger = AppHost.shared.GetLogger<TroubleViewModel>();
        _sorterService = AppHost.shared.GetService<SorterService>();
        _appState = AppHost.shared.GetService<AppState>();

        // Remember which bag this dialog was opened for.
        _pseudo = _appState.Pseudo;
        _appState.PropertyChanged += AppState_PropertyChanged;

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
        if (Window == null)
            return;

        // The bag may have changed before the auto-close had a chance to run.
        if (_appState.Pseudo != _pseudo)
        {
            CancelPressed();
            return;
        }

        _appState.IATA = "";
        _appState.Destination = _sorterService.GetTroubleDestination();

        Window.DialogResult = true;
        Window.Close();
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}