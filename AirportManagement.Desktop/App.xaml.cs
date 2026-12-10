using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using AirportManagement.Desktop.Services;
using AirportManagement.Desktop.ViewModels;
using AirportManagement.Desktop.Views;
using DevExpress.Xpf.Core;

namespace AirportManagement.Desktop;

/// <summary>
/// Uygulamanın giriş noktası:
///  1) appsettings.json'dan API adresi okunur
///  2) DevExpress teması (Win11Dark) uygulanır
///  3) Giriş penceresi açılır; başarılı girişte ana pencere gösterilir
/// </summary>
public partial class App : System.Windows.Application
{
    public static ApiService Api { get; private set; } = null!;
    public static int PollSeconds { get; private set; } = 30;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("tr-TR");
        DispatcherUnhandledException += OnUnhandled;

        var (baseUrl, acceptDev, theme, poll) = ReadSettings();
        PollSeconds = poll;
        try { ApplicationThemeHelper.ApplicationThemeName = theme; }
        catch (Exception) { /* tema paketi yoksa varsayılan tema kullanılır */ }

        Api = new ApiService(baseUrl, acceptDev);
        ShowLogin();
    }

    public void ShowLogin()
    {
        var login = new LoginWindow { DataContext = new LoginViewModel(Api) };
        if (login.ShowDialog() == true)
        {
            var main = new MainWindow { DataContext = new MainViewModel(Api) };
            MainWindow = main;
            main.Closed += (_, _) => { if (Api.Session is null) ShowLogin(); else Shutdown(); };
            main.Show();
        }
        else Shutdown();
    }

    private static (string BaseUrl, bool AcceptDev, string Theme, int Poll) ReadSettings()
    {
        var url = "https://localhost:7001/"; var accept = true; var theme = "Win11Dark"; var poll = 30;
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                if (root.TryGetProperty("Api", out var api))
                {
                    if (api.TryGetProperty("BaseUrl", out var u) && u.GetString() is { Length: > 0 } s) url = s;
                    if (api.TryGetProperty("AcceptDevelopmentCertificate", out var a)) accept = a.GetBoolean();
                }
                if (root.TryGetProperty("Ui", out var ui))
                {
                    if (ui.TryGetProperty("Theme", out var t) && t.GetString() is { Length: > 0 } th) theme = th;
                    if (ui.TryGetProperty("NotificationPollSeconds", out var p) && p.TryGetInt32(out var sec)) poll = Math.Max(10, sec);
                }
            }
        }
        catch (Exception) { /* hatalı ayar dosyasında varsayılanlar kullanılır */ }
        return (url, accept, theme, poll);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Ui.Error(e.Exception);
        e.Handled = true;
    }
}
