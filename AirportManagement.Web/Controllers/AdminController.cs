using System.Text.Json;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>
/// Web yönetim paneli (personel). Tablolar DevExtreme DataGrid ile; grafikler DevExtreme Chart ile çizilir.
/// Her sayfa API'deki ilgili uç noktayı çağırır; yetki kontrolü API'de rol bazlı yapılır.
/// Kapsamlı veri girişi (bilet kesme, check-in gişesi, bagaj kabul...) masaüstü uygulamasındadır.
/// </summary>
[Authorize(Roles = Roles.Administrator + "," + Roles.AirportManager + "," + Roles.CheckInOfficer + "," + Roles.BaggageOfficer + "," +
                   Roles.SecurityOfficer + "," + Roles.HRManager + "," + Roles.FinanceOfficer)]
[Route("admin")]
public class AdminController(ApiClient api) : BaseController(api)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dash = await Api.TryGetAsync<DashboardDto>("api/dashboard", ct);
        return View(dash ?? new DashboardDto());
    }

    [HttpGet("flights")]
    public Task<IActionResult> Flights(DateOnly? date, CancellationToken ct) => Grid(
        "Uçuşlar", "bi-airplane", $"{(date ?? DateOnly.FromDateTime(DateTime.Today)):dd.MM.yyyy} tarihli tüm kalkış ve varışlar",
        $"api/flights?date={(date ?? DateOnly.FromDateTime(DateTime.Today)):yyyy-MM-dd}&pageSize=100",
        [new("flightNumber", "Uçuş", Width: 90), new("airline", "Havayolu"), new("route", "Rota"), new("departureCity", "Kalkış"),
         new("arrivalCity", "Varış"), new("scheduledDeparture", "Kalkış saati", "datetime", "dd.MM HH:mm"), new("scheduledArrival", "Varış saati", "datetime", "dd.MM HH:mm"),
         new("gateNumber", "Kapı", Width: 70), new("status", "Durum"), new("delayMinutes", "Gecikme dk", "number", Width: 90),
         new("soldSeats", "Satılan", "number", Width: 80), new("capacity", "Kapasite", "number", Width: 80), new("basePrice", "Taban ₺", "number", "#,##0", 100)],
        ct, flightActions: true);

    [HttpPost("flights/{id:int}/status"), ValidateAntiForgeryToken]
    public async Task<IActionResult> FlightStatus(int id, FlightStatus status, int? delayMinutes, string? reason, CancellationToken ct)
    {
        try
        {
            await Api.SendAsync<FlightDto>(HttpMethod.Patch, $"api/flights/{id}/status",
                new UpdateFlightStatusRequest { Status = status, DelayMinutes = delayMinutes, DelayReason = reason }, ct);
            Toast("Uçuş durumu güncellendi. Etkilenen yolculara bildirim gönderildi.", "bi-check2-circle");
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { Toast(Friendly(ex), "bi-exclamation-triangle"); }
        return RedirectToAction(nameof(Flights));
    }

    [HttpGet("reservations")]
    public Task<IActionResult> Reservations(CancellationToken ct) => Grid("Rezervasyonlar", "bi-journal-check", "Son rezervasyonlar (PNR, uçuş, durum, tutar)",
        "api/reservations?pageSize=100",
        [new("pnrCode", "PNR", Width: 90), new("flightNumber", "Uçuş", Width: 90), new("route", "Rota"), new("scheduledDeparture", "Kalkış", "datetime", "dd.MM.yyyy HH:mm"),
         new("status", "Durum"), new("ticketCount", "Bilet", "number", Width: 70), new("totalAmount", "Tutar ₺", "number", "#,##0.00")], ct);

    [HttpGet("passengers")]
    public Task<IActionResult> Passengers(CancellationToken ct) => Grid("Yolcular", "bi-people", "Kayıtlı yolcular",
        "api/passengers?pageSize=100",
        [new("firstName", "Ad"), new("lastName", "Soyad"), new("email", "E-posta"), new("phoneNumber", "Telefon"), new("nationality", "Uyruk"),
         new("passportNumber", "Pasaport"), new("dateOfBirth", "Doğum", "date", "dd.MM.yyyy"), new("hasUserAccount", "Web hesabı", "boolean", Width: 100)], ct);

    [HttpGet("payments")]
    public Task<IActionResult> Payments(CancellationToken ct) => Grid("Ödemeler", "bi-credit-card", "Tahsilat ve iadeler",
        "api/payments?pageSize=100",
        [new("transactionReference", "İşlem ref."), new("pnrCode", "PNR", Width: 90), new("passengerName", "Yolcu"), new("method", "Yöntem"),
         new("status", "Durum"), new("amount", "Tutar ₺", "number", "#,##0.00"), new("refundedAmount", "İade ₺", "number", "#,##0.00"), new("paidAt", "Ödeme", "datetime", "dd.MM.yyyy HH:mm")], ct);

    [HttpGet("baggage")]
    public Task<IActionResult> Baggage(CancellationToken ct) => Grid("Bagaj", "bi-luggage", "Bagaj kayıtları ve anlık konumları",
        "api/baggage?pageSize=100",
        [new("trackingNumber", "Takip no"), new("passengerName", "Yolcu"), new("flightNumber", "Uçuş", Width: 90), new("route", "Rota"),
         new("weightKg", "Kg", "number", "#,##0.0", 70), new("status", "Durum"), new("currentLocation", "Konum")], ct);

    [HttpGet("employees")]
    public Task<IActionResult> Employees(CancellationToken ct) => Grid("Personel", "bi-person-badge", "Personel listesi",
        "api/employees?pageSize=100",
        [new("employeeNumber", "Sicil", Width: 100), new("fullName", "Ad soyad"), new("departmentName", "Departman"), new("position", "Pozisyon"),
         new("email", "E-posta"), new("hireDate", "İşe giriş", "date", "dd.MM.yyyy"), new("status", "Durum")], ct);

    [HttpGet("audit")]
    public Task<IActionResult> Audit(CancellationToken ct) => Grid("Denetim kaydı", "bi-shield-check", "Kim, ne zaman, neyi değiştirdi (AuditLogs)",
        "api/auditlogs?pageSize=100",
        [new("timestamp", "Zaman", "datetime", "dd.MM.yyyy HH:mm:ss"), new("userName", "Kullanıcı"), new("action", "İşlem"), new("entityName", "Tablo"),
         new("entityId", "Kayıt", Width: 80), new("details", "Ayrıntı"), new("ipAddress", "IP", Width: 110)], ct);

    [HttpGet("users")]
    public Task<IActionResult> Users(CancellationToken ct) => Grid("Kullanıcılar", "bi-person-gear", "Sistem kullanıcıları ve rolleri",
        "api/users",
        [new("fullName", "Ad soyad"), new("email", "E-posta"), new("roles", "Roller"), new("isActive", "Aktif", "boolean", Width: 80),
         new("lastLoginAt", "Son giriş", "datetime", "dd.MM.yyyy HH:mm"), new("createdAt", "Oluşturma", "date", "dd.MM.yyyy")], ct);

    [HttpGet("reports")]
    public IActionResult Reports() => View();

    /// <summary>Yönetim panelinin 30 sn'de bir yokladığı bildirim akışı (yeni ziyaretçi, giriş, şikayet...).</summary>
    [HttpGet("notifications/feed")]
    public async Task<IActionResult> NotificationFeed(CancellationToken ct) =>
        Json(await Api.TryGetAsync<IReadOnlyList<NotificationDto>>("api/notifications?unreadOnly=true", ct) ?? []);

    [HttpGet("reviews")]
    public Task<IActionResult> Reviews(CancellationToken ct) => Grid("Değerlendirmeler", "bi-star", "Yolcu değerlendirmeleri — onaylananlar sitede yayımlanır",
        "api/reviews?pageSize=100",
        [new("createdAt", "Tarih", "datetime", "dd.MM.yyyy HH:mm"), new("rating", "Puan", "number", Width: 70), new("title", "Başlık"), new("comment", "Yorum"),
         new("category", "Kategori"), new("authorName", "Yazan"), new("status", "Durum")], ct, kind: "reviews");

    [HttpPost("reviews/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Moderate(int id, ReviewStatus status, string? note, CancellationToken ct)
    {
        try { await Api.SendAsync<ReviewDto>(HttpMethod.Patch, $"api/reviews/{id}", new ModerateReviewRequest { Status = status, Note = note }, ct); Toast(status == ReviewStatus.Approved ? "Değerlendirme yayımlandı." : "Değerlendirme güncellendi.", "bi-check2-circle"); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { Toast(Friendly(ex), "bi-exclamation-triangle"); }
        return RedirectToAction(nameof(Reviews));
    }

    [HttpGet("feedback")]
    public Task<IActionResult> Feedback(CancellationToken ct) => Grid("Öneri & Şikayet", "bi-envelope-paper", "Gelen başvurular — yanıtınız başvuru sahibine takip sayfasında gösterilir",
        "api/feedback?pageSize=100",
        [new("referenceNumber", "Takip no", Width: 130), new("createdAt", "Tarih", "datetime", "dd.MM.yyyy HH:mm"), new("type", "Tür"), new("subject", "Konu"),
         new("name", "Ad soyad"), new("email", "E-posta"), new("pnrCode", "PNR", Width: 80), new("status", "Durum")], ct, kind: "feedback");

    [HttpPost("feedback/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int id, FeedbackStatus status, string? response, CancellationToken ct)
    {
        try { await Api.SendAsync<FeedbackDto>(HttpMethod.Patch, $"api/feedback/{id}", new RespondFeedbackRequest { Status = status, Response = response }, ct); Toast("Başvuru güncellendi.", "bi-check2-circle"); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { Toast(Friendly(ex), "bi-exclamation-triangle"); }
        return RedirectToAction(nameof(Feedback));
    }

    /// <summary>Ziyaretçiler ve oturum açanlar (kim girdi, kim giriş yaptı).</summary>
    [HttpGet("activity")]
    public async Task<IActionResult> Activity(CancellationToken ct)
    {
        ViewData["Stats"] = await Api.TryGetAsync<ActivityStatsDto>("api/activity/stats", ct);
        return await Grid("Ziyaretçiler ve girişler", "bi-person-walking", "Siteye kim girdi, kim giriş yaptı — IP adresleri KVKK gereği yalnızca özet (hash) olarak tutulur",
            "api/activity?pageSize=100",
            [new("timestamp", "Zaman", "datetime", "dd.MM.yyyy HH:mm:ss"), new("type", "Olay"), new("userName", "Kullanıcı"), new("userEmail", "E-posta"),
             new("path", "Sayfa"), new("language", "Dil", Width: 70), new("visitorHash", "Ziyaretçi", Width: 140), new("userAgent", "Tarayıcı")], ct, kind: "activity");
    }

    /// <summary>Gerçek hava trafiği (OpenSky Network).</summary>
    [HttpGet("live")]
    public IActionResult Live() => View();

    /// <summary>Rapor dosyasını (PDF / Excel) API'den indirir.</summary>
    [HttpGet("reports/{report}")]
    public async Task<IActionResult> Export(string report, string format = "pdf", DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default)
    {
        try
        {
            var q = $"api/reports/export/{Uri.EscapeDataString(report)}?format={format}" +
                    (from is null ? "" : $"&from={from:yyyy-MM-dd}") + (to is null ? "" : $"&to={to:yyyy-MM-dd}");
            var (content, type, name) = await Api.GetFileAsync(q, ct);
            return File(content, type, name);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction(nameof(Reports));
        }
    }

    private async Task<IActionResult> Grid(string title, string icon, string description, string url, GridColumn[] columns,
        CancellationToken ct, bool flightActions = false, string? kind = null)
    {
        var model = new GridPageViewModel { Title = title, Icon = icon, Description = description, Columns = columns, FlightActions = flightActions, Kind = kind };
        try
        {
            var json = await Api.GetAsync<JsonElement>(url, ct);
            model.Data = json.ValueKind == JsonValueKind.Object && json.TryGetProperty("items", out var items) ? items : json;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            model.Error = ex is ApiException { Status: System.Net.HttpStatusCode.Forbidden }
                ? "Bu sayfayı görüntüleme yetkiniz yok (rolünüz bu modüle erişemez)." : Friendly(ex);
        }
        return View("Grid", model);
    }
}
