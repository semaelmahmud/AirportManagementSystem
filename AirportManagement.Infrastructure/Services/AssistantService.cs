using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// YARDIM ASİSTANI (yapay zekâ)
///  • appsettings "Ai:ApiKey" (Anthropic Claude API anahtarı) tanımlıysa yanıtları Claude üretir.
///    Modele havalimanı kuralları ve — soruda uçuş numarası geçiyorsa — o uçuşun güncel durumu bağlam olarak verilir.
///  • Anahtar yoksa veya servis yanıt vermezse yerleşik bilgi bankası (SSS) yanıtlar; site her durumda çalışır.
/// Güvenlik: asistan kişisel veri (PNR sahibinin bilgileri vb.) paylaşmaz, ödeme/kimlik bilgisi istemez;
/// rezervasyon işlemleri için ilgili sayfaya yönlendirir.
/// </summary>
public partial class AssistantService(
    IHttpClientFactory httpFactory,
    IConfiguration configuration,
    AirportDbContext db,
    ILogger<AssistantService> logger) : IAssistantService
{
    public const string HttpClientName = "anthropic";

    public async Task<AssistantReplyDto> ChatAsync(AssistantRequest request, CancellationToken ct = default)
    {
        var last = request.Messages.LastOrDefault(m => m.Role == "user")?.Content?.Trim() ?? "";
        var flightContext = await FlightContextAsync(last, ct);
        var key = configuration["Ai:ApiKey"];
        if (!string.IsNullOrWhiteSpace(key))
        {
            try
            {
                var reply = await AskClaudeAsync(key, request, flightContext, ct);
                if (!string.IsNullOrWhiteSpace(reply))
                    return new AssistantReplyDto { Reply = reply, Source = "ai", Links = LinksFor(last), Suggestions = Suggestions(request.Language) };
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                logger.LogWarning("Yapay zekâ servisine ulaşılamadı, bilgi bankası kullanılacak: {Message}", ex.Message);
            }
        }
        return Faq(last, request.Language, flightContext);
    }

    // ------------------------------------------------------------------ Claude (Anthropic Messages API)

    private string SystemPrompt(string language, string? flightContext)
    {
        var name = configuration["Airport:Name"] ?? "İstanbul Havalimanı";
        var phone = configuration["Airport:SupportPhone"] ?? "";
        var sb = new StringBuilder();
        sb.AppendLine($"Sen {name} (IATA: IST) web sitesinin ve mobil uygulamasının yardım asistanısın. Kısa, net ve nazik yanıt ver (en fazla 5-6 cümle).");
        sb.AppendLine($"Kullanıcının yazdığı dilde yanıt ver; dil kodu: {language}.");
        sb.AppendLine("Kurallar ve bilgiler:");
        sb.AppendLine("- Online check-in kalkıştan 24 saat önce açılır, 45 dakika önce kapanır. Banko check-in 3 saat önce açılır, 60 dk önce kapanır. Biniş kapısı kalkıştan 20 dk önce kapanır.");
        sb.AppendLine("- Bagaj hakkı: Ekonomi 1×23 kg + 8 kg kabin; Business/First 2×32 kg + 8 kg kabin.");
        sb.AppendLine("- Dış hatlar Terminal 1, iç hatlar Terminal 2. Kayıp eşya ofisi: Terminal 1 varış katı, 7/24.");
        sb.AppendLine("- Bilet satın alma: Uçuş Ara → koltuk seçimi → ödeme → e-bilet PDF. Rezervasyonum sayfası: PNR + soyad ile bilet görüntüleme ve e-bilet indirme.");
        sb.AppendLine("- Online check-in sayfası: PNR + soyad → biniş kartı (QR kodlu PDF). Bagaj takibi: takip numarası (AMS + 7 rakam).");
        sb.AppendLine("- İptal: Hesabım → Rezervasyonlarım → İptal; ödeme iade edilir. Fiyatlar TRY tahsil edilir; site 22 para biriminde ve 10 dilde gösterir (TCMB kuru).");
        sb.AppendLine("- Öneri ve şikayetler için 'Öneri & Şikayet' sayfası (takip numarası verilir); değerlendirmeler için 'Değerlendirmeler' sayfası.");
        sb.AppendLine($"- Çağrı merkezi: {phone} (7/24).");
        sb.AppendLine("Asla kart numarası, parola veya kimlik bilgisi isteme; başka yolcuların kişisel bilgilerini paylaşma. Bilmediğin bir şeyi uydurma, çağrı merkezine yönlendir.");
        if (flightContext is not null) { sb.AppendLine("Sorulan uçuşun sistemdeki güncel bilgisi:"); sb.AppendLine(flightContext); }
        return sb.ToString();
    }

    private async Task<string?> AskClaudeAsync(string key, AssistantRequest request, string? flightContext, CancellationToken ct)
    {
        var client = httpFactory.CreateClient(HttpClientName);
        using var msg = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        msg.Headers.Add("x-api-key", key);
        msg.Headers.Add("anthropic-version", "2023-06-01");
        msg.Content = JsonContent.Create(new
        {
            model = configuration["Ai:Model"] ?? "claude-haiku-5-5",
            max_tokens = 600,
            system = SystemPrompt(request.Language, flightContext),
            messages = request.Messages.TakeLast(12).Select(m => new { role = m.Role == "assistant" ? "assistant" : "user", content = m.Content })
        });
        using var res = await client.SendAsync(msg, ct);
        if (!res.IsSuccessStatusCode)
        {
            logger.LogWarning("Claude API yanıtı: {Status}", res.StatusCode);
            return null;
        }
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var text = string.Concat(doc.RootElement.GetProperty("content").EnumerateArray()
            .Where(b => b.GetProperty("type").GetString() == "text").Select(b => b.GetProperty("text").GetString()));
        return text.Trim();
    }

    // ------------------------------------------------------------------ Uçuş bağlamı

    [GeneratedRegex(@"\b(TK|PC|VF|XQ|LH|AF|BA|KL|AZ|LX|OS|IB|SU|J2|KC|HY|EK|QR|SV|MS|ET|KE|SQ|AC)\s?(\d{2,4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex FlightNo();

    private async Task<string?> FlightContextAsync(string text, CancellationToken ct)
    {
        var m = FlightNo().Match(text);
        if (!m.Success) return null;
        var number = $"{m.Groups[1].Value.ToUpperInvariant()} {int.Parse(m.Groups[2].Value)}";
        var from = DateTime.Today.AddDays(-1);
        var f = await db.Flights.AsNoTracking().Where(x => x.FlightNumber == number && x.ScheduledDeparture >= from)
            .OrderBy(x => x.ScheduledDeparture)
            .Select(x => new { x.FlightNumber, x.Airline, From = x.DepartureAirport.City, FromCode = x.DepartureAirport.IataCode, To = x.ArrivalAirport.City, ToCode = x.ArrivalAirport.IataCode,
                x.ScheduledDeparture, x.ScheduledArrival, x.Status, x.DelayMinutes, x.DelayReason, Gate = x.Gate != null ? x.Gate.GateNumber : null, Terminal = x.Gate != null ? x.Gate.Terminal.Code : null })
            .FirstOrDefaultAsync(ct);
        if (f is null) return $"{number} numaralı uçuş önümüzdeki günlerin tarifesinde bulunamadı.";
        return $"{f.FlightNumber} ({f.Airline}) {f.From} ({f.FromCode}) → {f.To} ({f.ToCode}); kalkış {f.ScheduledDeparture:dd.MM.yyyy HH:mm}, varış {f.ScheduledArrival:HH:mm}; " +
               $"durum: {StatusText(f.Status)}{(f.DelayMinutes > 0 ? $", {f.DelayMinutes} dk gecikme ({f.DelayReason})" : "")}; " +
               $"terminal/kapı: {f.Terminal ?? "henüz atanmadı"} {f.Gate}";
    }

    private static string StatusText(FlightStatus s) => s switch
    {
        FlightStatus.Planned => "planlandı", FlightStatus.Scheduled => "zamanında", FlightStatus.Boarding => "biniş başladı",
        FlightStatus.Departed => "kalktı", FlightStatus.Arrived => "indi", FlightStatus.Delayed => "gecikmeli", _ => "iptal"
    };

    // ------------------------------------------------------------------ Yerleşik bilgi bankası (anahtarsız çalışır)

    private static readonly (string[] Keys, string Tr, string En, string? Url, string? UrlText)[] Kb =
    [
        (new[] { "check-in", "checkin", "check in", "çekin" }, "Online check-in kalkıştan 24 saat önce açılır, 45 dakika önce kapanır. PNR kodunuz ve soyadınızla 'Check-in' sayfasından yapabilir, QR kodlu biniş kartınızı PDF olarak indirebilirsiniz. Havalimanında bankolar 3 saat önce açılır.",
            "Online check-in opens 24 hours and closes 45 minutes before departure. Use the Check-in page with your PNR and surname to get your QR boarding pass as a PDF. Airport desks open 3 hours before.", "/checkin", "Online check-in"),
        (new[] { "bagaj", "valiz", "kg", "baggage", "luggage", "suitcase" }, "Bagaj hakkı: Ekonomi 1×23 kg + 8 kg kabin; Business/First 2×32 kg + 8 kg kabin. Bagajınızı takip numarasıyla (AMS + 7 rakam) 'Bagaj Takibi' sayfasından izleyebilirsiniz.",
            "Baggage allowance: Economy 1×23 kg + 8 kg cabin; Business/First 2×32 kg + 8 kg cabin. Track your bag with its tracking number (AMS + 7 digits) on the Baggage Tracking page.", "/baggage", "Bagaj takibi"),
        (new[] { "kayıp", "kaybol", "lost", "unuttum", "found" }, "Kayıp eşya ofisi Terminal 1 varış katında, 7/24 açıktır. Bagajınız kaybolduysa 'Bagaj Takibi' sayfasında durumunu görebilir, 'Öneri & Şikayet' formundan başvuru açabilirsiniz.",
            "The lost & found office is on the Terminal 1 arrivals level, open 24/7. You can also open a request from the Feedback page.", "/feedback", "Başvuru aç"),
        (new[] { "iptal", "iade", "cancel", "refund" }, "Rezervasyonunuzu Hesabım → Rezervasyonlarım sayfasından kalkıştan 2 saat öncesine kadar iptal edebilirsiniz; ödeme yaptıysanız iade otomatik başlatılır.",
            "You can cancel from My account → My bookings up to 2 hours before departure; any payment is refunded automatically.", "/account", "Rezervasyonlarım"),
        (new[] { "bilet", "rezervasyon", "satın", "ticket", "book", "buy" }, "Bilet almak için ana sayfada 'Nereden / Nereye / Tarih' seçip Uçuş Ara'ya basın; uçuşu seçin, koltuğunuzu belirleyin ve ödemeyi tamamlayın. E-biletiniz PDF olarak hazırlanır. Satın alma için yolcu hesabıyla giriş gerekir.",
            "To buy a ticket, choose From / To / Date and press Search, pick a flight and seat, then pay. Your e-ticket is generated as a PDF. A passenger account is required.", "/flights", "Uçuş ara"),
        (new[] { "pnr", "rezervasyonum", "e-bilet", "eticket", "e-ticket", "pdf" }, "PNR kodunuz ve soyadınızla 'Rezervasyonum' sayfasından biletlerinizi görebilir, e-biletinizi PDF olarak indirebilirsiniz.",
            "Use 'My booking' with your PNR and surname to view your tickets and download the e-ticket PDF.", "/manage", "Rezervasyonum"),
        (new[] { "terminal", "kapı", "gate", "dış hat", "iç hat" }, "Dış hatlar Terminal 1'den, iç hatlar Terminal 2'den yapılır. Biniş kapınız biniş kartınızda yazar ve kalkıştan 20 dakika önce kapanır; değişiklikler anlık bildirilir.",
            "International flights use Terminal 1, domestic Terminal 2. Your gate is on your boarding pass and closes 20 minutes before departure.", null, null),
        (new[] { "para", "kur", "dolar", "euro", "döviz", "currency", "price", "fiyat" }, "Fiyatlar Türk lirası üzerinden tahsil edilir; sağ üstteki para birimi menüsünden 22 para biriminde (TCMB kurlarıyla) görüntüleyebilirsiniz.",
            "Prices are charged in Turkish lira; use the currency menu (top right) to view them in 22 currencies at CBRT rates.", null, null),
        (new[] { "dil", "language", "english", "arapça" }, "Sağ üstteki dil menüsünden 10 dil seçebilirsiniz: Türkçe, İngilizce, Arapça, İspanyolca, İtalyanca, Fransızca, Rusça, Almanca, Hollandaca, Korece.",
            "Use the language menu (top right) to choose one of 10 languages.", null, null),
        (new[] { "şikayet", "öneri", "complaint", "suggestion", "feedback" }, "Öneri ve şikayetlerinizi 'Öneri & Şikayet' sayfasından iletebilirsiniz; size bir takip numarası verilir ve yanıtı aynı sayfadan izleyebilirsiniz.",
            "Send suggestions or complaints from the Feedback page; you'll get a tracking number to follow the response.", "/feedback", "Öneri & Şikayet"),
        (new[] { "ulaşım", "metro", "otopark", "taksi", "parking", "transport" }, "Havalimanına metro, havalimanı servisleri ve taksi ile ulaşabilirsiniz; kapalı otopark mevcuttur.",
            "You can reach the airport by metro, shuttle or taxi; covered parking is available.", null, null),
        (new[] { "uygulama", "app", "yükle", "install", "telefon" }, "Siteyi uygulama olarak yükleyebilirsiniz: menüdeki 'Uygulama' düğmesine basın (iPhone'da Safari → Paylaş → Ana Ekrana Ekle).",
            "You can install the site as an app: press 'App' in the menu (on iPhone: Safari → Share → Add to Home Screen).", null, null)
    ];

    private AssistantReplyDto Faq(string text, string language, string? flightContext)
    {
        var en = !string.Equals(language, "tr", StringComparison.OrdinalIgnoreCase);
        var q = text.ToLower(CultureInfo.GetCultureInfo("tr-TR"));
        var links = new List<AssistantLinkDto>();
        string reply;
        if (flightContext is not null)
        {
            reply = (en ? "Here is the current information for this flight: " : "Uçuşun güncel bilgisi: ") + flightContext;
        }
        else
        {
            var hits = Kb.Where(k => k.Keys.Any(q.Contains)).Take(2).ToList();
            if (hits.Count == 0)
            {
                reply = en
                    ? "I can help with tickets, check-in, baggage, flight status (e.g. \"TK 1001 status\"), cancellations, currencies and languages. For anything else, please call our 24/7 call centre."
                    : "Bilet, check-in, bagaj, uçuş durumu (örn. \"TK 1001 durumu\"), iptal-iade, para birimi ve dil konularında yardımcı olabilirim. Diğer konular için 7/24 çağrı merkezimizi arayabilirsiniz.";
            }
            else
            {
                reply = string.Join("\n\n", hits.Select(h => en ? h.En : h.Tr));
                links.AddRange(hits.Where(h => h.Url is not null).Select(h => new AssistantLinkDto(h.UrlText!, h.Url!)));
            }
        }
        return new AssistantReplyDto { Reply = reply, Source = "faq", Links = links.Count > 0 ? links : LinksFor(text), Suggestions = Suggestions(language) };
    }

    private static IReadOnlyList<AssistantLinkDto> LinksFor(string text)
    {
        var q = text.ToLowerInvariant();
        if (q.Contains("check")) return new[] { new AssistantLinkDto("Online check-in", "/checkin") };
        if (q.Contains("bagaj") || q.Contains("bag")) return new[] { new AssistantLinkDto("Bagaj takibi", "/baggage") };
        if (q.Contains("bilet") || q.Contains("ticket")) return new[] { new AssistantLinkDto("Uçuş ara", "/flights") };
        return Array.Empty<AssistantLinkDto>();
    }

    private static IReadOnlyList<string> Suggestions(string language) =>
        string.Equals(language, "tr", StringComparison.OrdinalIgnoreCase)
            ? new[] { "Check-in ne zaman açılır?", "Bagaj hakkım ne kadar?", "Biletimi nasıl iptal ederim?", "TK 1001 uçuşunun durumu" }
            : new[] { "When does check-in open?", "What is my baggage allowance?", "How do I cancel my ticket?", "Status of flight TK 1001" };
}
