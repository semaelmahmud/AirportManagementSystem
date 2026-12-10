using AirportManagement.Core.DTOs;
using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>Gösterge paneli: KPI kartları + DevExpress grafikleri + yaklaşan uçuşlar + son bildirimler.</summary>
public class DashboardViewModel : ViewModelBase
{
    private readonly ApiService _api;
    public DashboardViewModel(ApiService api) { _api = api; RefreshCommand = new AsyncCommand(LoadAsync); }

    public DashboardDto? Data { get => GetValue<DashboardDto?>(); private set => SetValue(value); }
    public string? Error { get => GetValue<string?>(); private set => SetValue(value); }
    public bool IsBusy { get => GetValue<bool>(); private set => SetValue(value); }
    public string Greeting => $"Hoş geldiniz, {_api.User?.FullName ?? _api.User?.Email}";
    public AsyncCommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true; Error = null;
        try { Data = await _api.GetAsync<DashboardDto>("api/dashboard"); }
        catch (Exception ex) { Error = Ui.Friendly(ex); }
        finally { IsBusy = false; }
    }
}
