using System.Data;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Desktop.Services;
using AirportManagement.Desktop.Views;

namespace AirportManagement.Desktop.ViewModels;

/// <summary>Sol menüdeki bir öğe. Roles boşsa tüm personel görür.</summary>
public class ModuleItem(string title, string glyph, string[] roles, Func<object> create)
{
    public string Title { get; } = title;
    public string Glyph { get; } = glyph;
    public string[] Roles { get; } = roles;
    public string Display => $"{Glyph}   {Title}";
    private object? _content;
    /// <summary>Ekran ilk açıldığında bir kez oluşturulur (sonraki açılışlarda aynı ViewModel kullanılır).</summary>
    public object Content => _content ??= create();
    public bool IsCreated => _content is not null;
}

public class ModuleGroup(string title, IReadOnlyList<ModuleItem> items)
{
    public string Title { get; } = title;
    public IReadOnlyList<ModuleItem> Items { get; } = items;
    public string Display => Title.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
}

/// <summary>
/// Uygulamanın tüm ekranları ve rol yetkileri tek yerde. Kullanıcı yalnızca rolünün izin verdiği
/// ekranları görür; API de aynı yetkiyi sunucu tarafında ayrıca denetler (çift katmanlı güvenlik).
/// </summary>
public static class ModuleCatalog
{
    private static readonly string[] Managers = [Roles.Administrator, Roles.AirportManager];
    private static readonly string[] FrontDesk = [.. Managers, Roles.CheckInOfficer];
    private static readonly string[] Baggage = [.. FrontDesk, Roles.BaggageOfficer];
    private static readonly string[] Security = [.. Managers, Roles.SecurityOfficer];
    private static readonly string[] LostDesk = [.. Baggage, Roles.SecurityOfficer];
    private static readonly string[] Hr = [.. Managers, Roles.HRManager];
    private static readonly string[] Finance = [.. Managers, Roles.FinanceOfficer];
    private static readonly string[] Reporting = [.. Managers, Roles.FinanceOfficer, Roles.HRManager];
    private static readonly string[] Admin = [Roles.Administrator];

    public static IReadOnlyList<ModuleGroup> Build(ApiService api)
    {
        GridModuleViewModel Grid(string title, string sub, Func<string> url, params GridAction[] actions) => new(api, title, sub, url, actions);

        var groups = new List<ModuleGroup>
        {
            new("Genel bakış",
            [
                new("Gösterge paneli", "◈", [], () => new DashboardViewModel(api)),
                new("Bildirimler", "🔔", [], () => Grid("Bildirimler", "Uçuş, rezervasyon, değerlendirme, öneri/şikayet ve giriş bildirimleri", () => "api/notifications?pageSize=200",
                    new GridAction("Okundu işaretle", async (vm, r) => await api.PostAsync<object>($"api/notifications/{vm.RowId(r)}/read", null)),
                    new GridAction("Tümünü okundu say", async (_, _) => await api.PostAsync<object>("api/notifications/read-all", null), needsRow: false))),
                new("Canlı hava sahası", "📡", [], () => Grid("Canlı hava sahası", "OpenSky Network · İstanbul çevresindeki gerçek uçaklar (60 sn önbellek)", () => "api/live/airspace")),
            ]),
            new("Uçuş operasyonu",
            [
                new("Uçuşlar", "✈", [], () => Grid("Uçuşlar", "Bugünün tarifesi · durum ve gecikme yönetimi (F5 ile yenile)",
                    () => $"api/flights?date={DateTime.Today:yyyy-MM-dd}&pageSize=500",
                    new GridAction("Durum değiştir", ChangeFlightStatusAsync, true, Managers))),
                new("Check-in bankosu", "🛫", FrontDesk, () => new CheckInDeskViewModel(api)),
                new("Rezervasyonlar", "🎫", FrontDesk, () => Grid("Rezervasyonlar", "PNR, yolcu, tutar ve durum", () => "api/reservations?pageSize=500",
                    new GridAction("E-bilet PDF", ETicketAsync))),
                new("Yolcular", "👤", FrontDesk, () => Grid("Yolcular", "Kayıtlı yolcular", () => "api/passengers?pageSize=500")),
            ]),
            new("Yer hizmetleri",
            [
                new("Bagaj", "🧳", Baggage, () => Grid("Bagaj", "Bagaj takibi · durum ve konum güncelleme", () => "api/baggage?pageSize=500",
                    new GridAction("Durum güncelle", UpdateBaggageAsync))),
                new("Güvenlik kontrolleri", "🛡", Security, () => Grid("Güvenlik kontrolleri", "Yolcu ve bagaj kontrol kayıtları", () => "api/security?pageSize=500")),
                new("Kayıp eşya", "🔎", LostDesk, () => Grid("Kayıp eşya", "Kayıp/bulunan eşya kayıtları", () => "api/lost-items?pageSize=500",
                    new GridAction("Durum güncelle", UpdateLostItemAsync))),
            ]),
            new("İdari",
            [
                new("Personel", "👥", Hr, () => Grid("Personel", "Çalışanlar, departman ve pozisyonlar", () => "api/employees?pageSize=500")),
                new("Ödemeler", "💳", Finance, () => Grid("Ödemeler", "Tahsilat ve iadeler", () => "api/payments?pageSize=500",
                    new GridAction("İade et", RefundAsync, true, Finance))),
                new("Raporlar", "📊", Reporting, () => new ReportsViewModel(api)),
            ]),
            new("Müşteri deneyimi",
            [
                new("Değerlendirmeler", "★", Managers, () => Grid("Değerlendirmeler", "Yolcu yorumları · yayınla / reddet", () => "api/reviews?pageSize=500",
                    new GridAction("Yayınla", (vm, r) => ModerateAsync(vm, r, ReviewStatus.Approved)),
                    new GridAction("Reddet", (vm, r) => ModerateAsync(vm, r, ReviewStatus.Rejected)))),
                new("Öneri ve şikayet", "✉", Managers, () => Grid("Öneri ve şikayet", "Gelen talepler · yanıtla ve durumunu güncelle", () => "api/feedback?pageSize=500",
                    new GridAction("Yanıtla", RespondFeedbackAsync))),
                new("Ziyaret ve girişler", "👁", Managers, () => Grid("Ziyaret ve girişler", "Siteye giren ziyaretçiler, girişler ve hatalı giriş denemeleri (IP saklanmaz, KVKK)", () => "api/activity?pageSize=500")),
            ]),
            new("Sistem",
            [
                new("Kullanıcılar", "🔑", Admin, () => Grid("Kullanıcılar", "Hesaplar ve roller", () => "api/users",
                    new GridAction("Aktif / pasif yap", ToggleUserAsync))),
                new("Denetim kaydı", "📜", Admin, () => Grid("Denetim kaydı", "Veritabanındaki tüm değişiklikler (kim, ne zaman, ne yaptı)", () => "api/auditlogs?pageSize=500")),
            ]),
        };

        // Rol filtresi: izin verilmeyen ekranlar ve boş kalan gruplar gösterilmez
        return groups
            .Select(g => new ModuleGroup(g.Title, g.Items.Where(i => i.Roles.Length == 0 || api.IsInRole(i.Roles)).ToList()))
            .Where(g => g.Items.Count > 0).ToList();

        // ---- İşlemler ----
        async Task ChangeFlightStatusAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var map = Choices<FlightStatus>(("Planlandı", FlightStatus.Planned), ("Zamanında", FlightStatus.Scheduled), ("Biniş", FlightStatus.Boarding),
                ("Gecikmeli", FlightStatus.Delayed), ("Kalktı", FlightStatus.Departed), ("İndi", FlightStatus.Arrived), ("İptal", FlightStatus.Cancelled));
            var a = PromptWindow.Ask("Uçuş durumu", $"{JsonTable.Get(row, "flightNumber")} · {JsonTable.Get(row, "departureAirportCode")} → {JsonTable.Get(row, "arrivalAirportCode")}",
                map.Keys, "Yeni durum", JsonTable.Get(row, "status") as string, "Gecikme (dakika, yalnızca Gecikmeli için)", "", "Gecikme nedeni")
                ?? throw new OperationCanceledException();
            var status = map[a.Choice!];
            int? delay = status == FlightStatus.Delayed ? (int.TryParse(a.Text1, out var d) && d > 0 ? d : throw new InvalidOperationException("Gecikme dakikası girin.")) : null;
            await api.PatchAsync<object>($"api/flights/{vm.RowId(row)}/status", new UpdateFlightStatusRequest { Status = status, DelayMinutes = delay, DelayReason = a.Text2 is { Length: > 0 } t ? t : null });
        }

        async Task ETicketAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var pnr = JsonTable.Get(row, "pnrCode") as string ?? throw new InvalidOperationException("PNR bulunamadı.");
            var name = (JsonTable.Get(row, "passengerName") as string ?? "").Trim();
            var lastName = name.Contains(' ') ? name[(name.LastIndexOf(' ') + 1)..] : name;
            var file = await api.GetFileAsync($"api/reservations/pnr/{Uri.EscapeDataString(pnr)}/eticket.pdf?lastName={Uri.EscapeDataString(lastName)}");
            Ui.SaveAndOpen(file.Content, file.FileName);
        }

        async Task UpdateBaggageAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var map = Choices<BaggageStatus>(("Kaydedildi", BaggageStatus.Registered), ("Check-in", BaggageStatus.CheckedIn), ("Güvenlikten geçti", BaggageStatus.SecurityChecked),
                ("Yüklendi", BaggageStatus.Loaded), ("Yolda", BaggageStatus.InTransit), ("Teslim edildi", BaggageStatus.Delivered), ("Kayıp", BaggageStatus.Lost), ("Hasarlı", BaggageStatus.Damaged));
            var a = PromptWindow.Ask("Bagaj durumu", $"Takip no: {JsonTable.Get(row, "trackingNumber")}", map.Keys, "Yeni durum", JsonTable.Get(row, "status") as string,
                "Konum", JsonTable.Get(row, "currentLocation") as string, "Not") ?? throw new OperationCanceledException();
            if (a.Text1.Length == 0) throw new InvalidOperationException("Konum zorunludur.");
            await api.PatchAsync<object>($"api/baggage/{vm.RowId(row)}/status", new UpdateBaggageStatusRequest { Status = map[a.Choice!], Location = a.Text1, Notes = a.Text2 is { Length: > 0 } n ? n : null });
        }

        async Task UpdateLostItemAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var map = Choices<LostItemStatus>(("Açık", LostItemStatus.Open), ("Eşleşti", LostItemStatus.Matched), ("Talep var", LostItemStatus.Claimed),
                ("Teslim edildi", LostItemStatus.Returned), ("İmha", LostItemStatus.Disposed));
            var a = PromptWindow.Ask("Kayıp eşya", $"Referans: {JsonTable.Get(row, "referenceCode")}", map.Keys, "Yeni durum", JsonTable.Get(row, "status") as string,
                "Depo konumu", JsonTable.Get(row, "storageLocation") as string) ?? throw new OperationCanceledException();
            await api.PatchAsync<object>($"api/lost-items/{vm.RowId(row)}/status", new UpdateLostItemStatusRequest { Status = map[a.Choice!], StorageLocation = a.Text1 is { Length: > 0 } s ? s : null });
        }

        async Task RefundAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var a = PromptWindow.Ask("İade", $"Ödeme no {vm.RowId(row)} · tutar {JsonTable.Get(row, "amount"):N2}", text1Label: "İade tutarı (boş = kalan tamamı)", text2Label: "Neden")
                ?? throw new OperationCanceledException();
            if (a.Text2.Length == 0) throw new InvalidOperationException("İade nedeni zorunludur.");
            decimal? amount = a.Text1.Length == 0 ? null : decimal.TryParse(a.Text1, out var m) && m > 0 ? m : throw new InvalidOperationException("Geçerli bir tutar girin.");
            if (!Ui.Confirm($"Ödeme no {vm.RowId(row)} için {(amount?.ToString("N2") ?? "kalan tutarın tamamı")} iade edilsin mi? Bu işlem geri alınamaz.")) throw new OperationCanceledException();
            await api.PostAsync<object>($"api/payments/{vm.RowId(row)}/refund", new RefundRequest { Amount = amount, Reason = a.Text2 });
        }

        async Task ModerateAsync(GridModuleViewModel vm, DataRowView? row, ReviewStatus status)
        {
            var a = PromptWindow.Ask(status == ReviewStatus.Approved ? "Değerlendirmeyi yayınla" : "Değerlendirmeyi reddet",
                $"{JsonTable.Get(row, "authorName")} · {JsonTable.Get(row, "rating")}★ · {JsonTable.Get(row, "title")}", text1Label: "Moderatör notu (isteğe bağlı)")
                ?? throw new OperationCanceledException();
            await api.PatchAsync<object>($"api/reviews/{vm.RowId(row)}", new ModerateReviewRequest { Status = status, Note = a.Text1 is { Length: > 0 } n ? n : null });
        }

        async Task RespondFeedbackAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var map = Choices<FeedbackStatus>(("İnceleniyor", FeedbackStatus.InProgress), ("Çözüldü", FeedbackStatus.Resolved), ("Kapandı", FeedbackStatus.Closed));
            var a = PromptWindow.Ask("Talebi yanıtla", $"{JsonTable.Get(row, "referenceNumber")} · {JsonTable.Get(row, "subject")}\n\n{JsonTable.Get(row, "message")}",
                map.Keys, "Durum", "Çözüldü", text2Label: "Yanıt (müşteri referans numarasıyla görür)", text2: JsonTable.Get(row, "response") as string)
                ?? throw new OperationCanceledException();
            await api.PatchAsync<object>($"api/feedback/{vm.RowId(row)}", new RespondFeedbackRequest { Status = map[a.Choice!], Response = a.Text2 is { Length: > 0 } r ? r : null });
        }

        async Task ToggleUserAsync(GridModuleViewModel vm, DataRowView? row)
        {
            var active = JsonTable.Get(row, "isActive") is true;
            if (!Ui.Confirm($"{JsonTable.Get(row, "email")} hesabı {(active ? "pasif" : "aktif")} yapılsın mı?")) throw new OperationCanceledException();
            await api.PutAsync<object>($"api/users/{vm.RowId(row)}/active", new SetUserActiveRequest { IsActive = !active });
        }
    }

    private static Dictionary<string, T> Choices<T>(params (string Text, T Value)[] items) where T : struct, Enum =>
        items.ToDictionary(i => i.Text, i => i.Value);
}
