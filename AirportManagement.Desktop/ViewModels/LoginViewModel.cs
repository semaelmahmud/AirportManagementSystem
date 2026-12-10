using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>Giriş ekranı. Yolcu hesapları masaüstü uygulamasına giremez (personel uygulamasıdır).</summary>
public class LoginViewModel(ApiService api) : ViewModelBase
{
    public string Email { get => GetValue<string>() ?? "admin@airport.local"; set => SetValue(value); }
    public string? Error { get => GetValue<string?>(); set => SetValue(value); }
    public bool IsBusy { get => GetValue<bool>(); set => SetValue(value); }
    public string ApiUrl => api.BaseUrl;

    public IReadOnlyList<DemoAccount> DemoAccounts { get; } =
    [
        new("admin@airport.local", "Sistem Yöneticisi"), new("manager@airport.local", "Havalimanı Müdürü"), new("checkin@airport.local", "Check-in"),
        new("baggage@airport.local", "Bagaj"), new("security@airport.local", "Güvenlik"), new("hr@airport.local", "İK"), new("finance@airport.local", "Finans")
    ];

    public async Task<bool> LoginAsync(string password)
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrEmpty(password)) { Error = "E-posta ve parola zorunludur."; return false; }
        IsBusy = true;
        try
        {
            await api.LoginAsync(Email.Trim(), password);
            if (api.User!.Roles.All(r => r == "Passenger"))
            {
                api.Logout();
                Error = "Bu uygulama personel içindir. Yolcular web sitesini veya mobil uygulamayı kullanır.";
                return false;
            }
            return true;
        }
        catch (Exception ex) { Error = Ui.Friendly(ex); return false; }
        finally { IsBusy = false; }
    }
}

public record DemoAccount(string Email, string Role);
