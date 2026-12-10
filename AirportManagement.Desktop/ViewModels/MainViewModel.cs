using System.Windows.Threading;
using AirportManagement.Core.DTOs;
using AirportManagement.Desktop.Services;
using DevExpress.Mvvm;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>
/// Ana pencere: rol bazlı menü, seçili ekran, okunmamış bildirim sayacı (her 30 sn API'den yoklanır),
/// yeni bildirim geldiğinde masaüstü uyarısı ve oturum kapatma.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly ApiService _api;
    private readonly DispatcherTimer _timer;
    private int _lastSeenId;

    public MainViewModel(ApiService api)
    {
        _api = api;
        Groups = ModuleCatalog.Build(api);
        LogoutCommand = new DelegateCommand(Logout);
        RefreshCommand = new AsyncCommand(RefreshCurrentAsync);
        OpenNotificationsCommand = new DelegateCommand(() => SelectedItem = Groups.SelectMany(g => g.Items).FirstOrDefault(i => i.Title == "Bildirimler"));
        SelectedItem = Groups.FirstOrDefault()?.Items.FirstOrDefault();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(App.PollSeconds) };
        _timer.Tick += async (_, _) => await PollAsync();
        _timer.Start();
        _ = PollAsync();
    }

    public IReadOnlyList<ModuleGroup> Groups { get; }
    public string UserName => _api.User?.FullName ?? _api.User?.Email ?? "";
    public string UserRoles => string.Join(", ", _api.User?.Roles.Select(RoleText) ?? []);
    public string Initials => string.Concat(UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    /// <summary>Accordion'da seçilen öğe (grup başlığı seçilirse yok sayılır).</summary>
    public object? SelectedItem
    {
        get => GetValue<object?>();
        set => SetValue(value, () => { if (value is ModuleItem m) Open(m); });
    }

    public object? CurrentContent { get => GetValue<object?>(); private set => SetValue(value); }
    public string CurrentTitle { get => GetValue<string?>() ?? ""; private set => SetValue(value); }
    public int Unread { get => GetValue<int>(); private set => SetValue(value, () => RaisePropertyChanged(nameof(HasUnread))); }
    public bool HasUnread => Unread > 0;
    public string? Toast { get => GetValue<string?>(); set => SetValue(value); }
    public string Clock => DateTime.Now.ToString("dd MMMM yyyy · HH:mm");

    public DelegateCommand LogoutCommand { get; }
    public AsyncCommand RefreshCommand { get; }
    public DelegateCommand OpenNotificationsCommand { get; }

    private async void Open(ModuleItem item)
    {
        var first = !item.IsCreated;
        CurrentTitle = item.Title;
        CurrentContent = item.Content;
        if (first) await LoadAsync(item.Content);
    }

    private static Task LoadAsync(object content) => content switch
    {
        GridModuleViewModel g => g.LoadAsync(),
        DashboardViewModel d => d.LoadAsync(),
        _ => Task.CompletedTask
    };

    private Task RefreshCurrentAsync() => CurrentContent is null ? Task.CompletedTask : LoadAsync(CurrentContent);

    /// <summary>Okunmamış bildirimleri yoklar; yeni gelen varsa ekranın altında uyarı gösterir.</summary>
    private async Task PollAsync()
    {
        if (_api.Session is null) return;
        RaisePropertyChanged(nameof(Clock));
        try
        {
            var list = await _api.GetListAsync<NotificationDto>("api/notifications?unreadOnly=true&pageSize=20");
            Unread = list.Count;
            var newest = list.OrderByDescending(n => n.Id).FirstOrDefault();
            if (newest is not null && newest.Id > _lastSeenId)
            {
                if (_lastSeenId != 0) Toast = $"🔔 {newest.Title} — {newest.Message}";
                _lastSeenId = newest.Id;
            }
        }
        catch (Exception) { /* bağlantı geçici olarak yoksa sessizce sonraki turu bekle */ }
    }

    private void Logout()
    {
        if (!Ui.Confirm("Oturum kapatılsın mı?")) return;
        _timer.Stop();
        _api.Logout();
        System.Windows.Application.Current.Windows.OfType<Views.MainWindow>().FirstOrDefault()?.Close();
    }

    public static string RoleText(string role) => role switch
    {
        "Administrator" => "Sistem Yöneticisi", "AirportManager" => "Havalimanı Müdürü", "CheckInOfficer" => "Check-in", "BaggageOfficer" => "Bagaj",
        "SecurityOfficer" => "Güvenlik", "HRManager" => "İnsan Kaynakları", "FinanceOfficer" => "Finans", "Passenger" => "Yolcu", _ => role
    };
}
