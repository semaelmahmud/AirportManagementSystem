using System.Drawing;
using System.Globalization;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using static AirportManagement.Infrastructure.Reports.ReportKit;

namespace AirportManagement.Infrastructure.Reports;

/// <summary>
/// Yolcu belgeleri (DevExpress Reporting → PDF):
///  • E-bilet / seyahat makbuzu: rezervasyondaki her bilet için bir sayfa, bilet numaralı QR kod
///  • Biniş kartı: kapı, biniş saati, koltuk, grup ve kapıda okutulan QR kod
/// Belgeler kodla tasarlanır (tasarımcı dosyası gerekmez); şablon değişikliği tek sınıfta yapılır.
/// </summary>
public class TicketDocumentService(
    IReservationService reservations,
    ICheckInService checkIns,
    AirportDbContext db,
    IConfiguration configuration) : ITicketDocumentService
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private string AirportName => configuration["Airport:Name"] ?? "Airport Management";
    private string SupportPhone => configuration["Airport:SupportPhone"] ?? "";

    public async Task<byte[]> ETicketPdfAsync(string pnr, CancellationToken ct = default)
    {
        var r = await reservations.GetByPnrAsync(pnr, ct);
        var f = await db.Flights.AsNoTracking()
            .Where(x => x.Id == r.FlightId)
            .Select(x => new FlightInfo(x.Airline, x.FlightNumber, x.DepartureAirport.IataCode, x.DepartureAirport.City, x.DepartureAirport.Name,
                x.ArrivalAirport.IataCode, x.ArrivalAirport.City, x.ArrivalAirport.Name, x.ScheduledDeparture, x.ScheduledArrival,
                x.Gate != null ? x.Gate.GateNumber : null, x.Gate != null ? x.Gate.Terminal.Code : null, x.Aircraft.Model))
            .FirstAsync(ct);

        var tickets = r.Tickets.Where(t => t.Status is not TicketStatus.Cancelled and not TicketStatus.Refunded).ToList();
        if (tickets.Count == 0) tickets = r.Tickets.ToList();

        XtraReport? doc = null;
        foreach (var t in tickets)
        {
            var page = BuildETicketPage(r, t, f);
            page.CreateDocument();
            if (doc is null) doc = page;
            else doc.ModifyDocument(m => m.AddPages(page.Pages));
        }
        doc ??= BuildETicketPage(r, null, f);
        return ToPdf(doc);
    }

    public async Task<byte[]> BoardingPassPdfAsync(string boardingPassNumber, CancellationToken ct = default)
    {
        var bp = await checkIns.GetBoardingPassAsync(boardingPassNumber, ct);
        return ToPdf(BuildBoardingPass(bp));
    }

    // ------------------------------------------------------------------ E-bilet

    private sealed record FlightInfo(string Airline, string FlightNumber, string FromCode, string FromCity, string FromName,
        string ToCode, string ToCity, string ToName, DateTime Departure, DateTime Arrival, string? Gate, string? Terminal, string AircraftModel);

    private XtraReport BuildETicketPage(ReservationDto r, TicketDto? t, FlightInfo f)
    {
        var report = NewA4($"E-bilet {r.PnrCode}");
        var band = new DetailBand { HeightF = 1080f };
        report.Bands.Add(band);

        // Üst şerit
        var head = Panel(0, 0, PageWidth, 118, Night);
        head.Controls.Add(Label("✈  " + AirportName, 24, 22, 420, 30, 16, true, Color.White));
        head.Controls.Add(Label("E-BİLET  ·  SEYAHAT MAKBUZU", 24, 60, 420, 20, 9, true, Gold));
        head.Controls.Add(Label("Electronic ticket · Passenger itinerary receipt", 24, 82, 420, 18, 8, false, Color.FromArgb(180, 184, 214)));
        head.Controls.Add(Label("REZERVASYON KODU (PNR)", 470, 24, 253, 16, 7, true, Color.FromArgb(180, 184, 214), TextAlignment.TopRight));
        head.Controls.Add(Label(r.PnrCode, 470, 42, 253, 46, 28, true, Gold, TextAlignment.TopRight));
        band.Controls.Add(head);
        band.Controls.Add(Panel(0, 118, PageWidth, 5, Violet));

        // Yolcu ve bilet
        var y = 146f;
        Field(band, "Yolcu / Passenger", (t?.PassengerName ?? r.PassengerName).ToUpper(Tr), 0, y, 330, 15);
        Field(band, "Bilet No / Ticket", t?.TicketNumber ?? "-", 340, y, 200, 13);
        Field(band, "Düzenlenme / Issued", r.ReservationDate.ToString("dd.MM.yyyy HH:mm", Tr), 550, y, 197, 11);

        // Uçuş kartı
        y += 78;
        var card = Panel(0, y, PageWidth, 210, Soft, Line);
        card.Controls.Add(Label($"{f.Airline}  ·  {f.FlightNumber}  ·  {f.AircraftModel}", 20, 16, 500, 20, 10, true, Violet));
        card.Controls.Add(Label(StatusText(t?.Status), 520, 16, 207, 20, 9, true, Blue, TextAlignment.TopRight));
        card.Controls.Add(Label(f.FromCode, 20, 46, 200, 56, 36, true));
        card.Controls.Add(Label(f.FromCity, 20, 104, 260, 20, 11, true));
        card.Controls.Add(Label(f.FromName, 20, 124, 280, 18, 8, false, Muted));
        card.Controls.Add(Label("✈", 323, 58, 100, 40, 24, false, Gold, TextAlignment.MiddleCenter));
        card.Controls.Add(Label(Duration(f.Arrival - f.Departure), 298, 100, 150, 18, 8, false, Muted, TextAlignment.TopCenter));
        card.Controls.Add(Label(f.ToCode, 527, 46, 200, 56, 36, true, Ink, TextAlignment.TopRight));
        card.Controls.Add(Label(f.ToCity, 447, 104, 280, 20, 11, true, Ink, TextAlignment.TopRight));
        card.Controls.Add(Label(f.ToName, 427, 124, 300, 18, 8, false, Muted, TextAlignment.TopRight));
        card.Controls.Add(Panel(20, 152, 707, 1, Line));
        Field(card, "Kalkış / Departure", f.Departure.ToString("dd MMM yyyy, ddd HH:mm", Tr), 20, 160, 230, 10);
        Field(card, "Varış / Arrival", f.Arrival.ToString("dd MMM yyyy HH:mm", Tr), 260, 160, 200, 10);
        Field(card, "Terminal / Kapı", f.Terminal is null ? "Check-in'de" : $"{f.Terminal} · {f.Gate}", 470, 160, 130, 10);
        Field(card, "Koltuk / Seat", t?.SeatNumber ?? "Check-in'de", 610, 160, 117, 10);
        band.Controls.Add(card);

        // Ücret ve QR
        y += 232;
        Field(band, "Sınıf / Class", ClassText(t?.SeatClass ?? SeatClass.Economy), 0, y, 180, 12);
        Field(band, "Bagaj hakkı / Baggage", (t?.SeatClass ?? SeatClass.Economy) == SeatClass.Economy ? "1 × 23 kg + 8 kg kabin" : "2 × 32 kg + 8 kg kabin", 190, y, 260, 12);
        Field(band, "Ücret / Fare (TRY)", (t?.Price ?? r.TotalAmount).ToString("N2", Tr) + " ₺", 0, y + 56, 220, 15, Violet);
        Field(band, "Ödeme / Payment", r.PaidAmount >= r.TotalAmount ? "Ödendi" : $"Bekleyen {(r.TotalAmount - r.PaidAmount).ToString("N2", Tr)} ₺", 230, y + 56, 230, 12);
        band.Controls.Add(Qr($"AMS|ETKT|{t?.TicketNumber}|{r.PnrCode}|{f.FlightNumber}|{f.Departure:yyyyMMddHHmm}", 597, y, 150));
        band.Controls.Add(Label("Bilet doğrulama QR", 597, y + 154, 150, 16, 7, false, Muted, TextAlignment.TopCenter));

        // Koşullar
        y += 196;
        band.Controls.Add(Panel(0, y, PageWidth, 1, Line));
        band.Controls.Add(Label("ÖNEMLİ BİLGİLER", 0, y + 14, 400, 18, 9, true, Violet));
        const string terms =
            "• Online check-in kalkıştan 24 saat önce açılır ve 45 dakika önce kapanır. Havalimanı check-in bankoları kalkıştan 60 dakika önce kapanır.\n" +
            "• Biniş kapısı kalkıştan 20 dakika önce kapanır. Lütfen geçerli kimlik / pasaport belgenizi yanınızda bulundurun.\n" +
            "• Rezervasyon değişikliği ve iptal işlemleri için PNR kodunuz ve soyadınızla web sitemizdeki 'Rezervasyonum' sayfasını kullanın.\n" +
            "• Bu belge elektronik bilet makbuzudur; kişisel verileriniz KVKK kapsamında yalnızca seyahat işlemleriniz için işlenir.";
        band.Controls.Add(Label(terms, 0, y + 38, PageWidth, 110, 8, false, Muted, TextAlignment.TopLeft, wrap: true));

        // Alt bilgi
        band.Controls.Add(Panel(0, 1010, PageWidth, 1, Line));
        band.Controls.Add(Label($"{AirportName}  ·  Çağrı merkezi {SupportPhone}", 0, 1020, 500, 18, 8, false, Muted));
        band.Controls.Add(Label($"Belge oluşturma: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", Tr)}", 500, 1020, 247, 18, 8, false, Muted, TextAlignment.TopRight));
        return report;
    }

    // ------------------------------------------------------------------ Biniş kartı

    private XtraReport BuildBoardingPass(BoardingPassDto bp)
    {
        var report = NewA4($"Biniş kartı {bp.BoardingPassNumber}");
        var band = new DetailBand { HeightF = 1080f };
        report.Bands.Add(band);

        band.Controls.Add(Label("Bu sayfayı yazdırın veya telefonunuzda gösterin · Print this page or show it on your phone", 0, 0, PageWidth, 18, 8, false, Muted, TextAlignment.TopCenter));

        // Kart: sol ana bölüm + sağ koçan
        var top = 30f;
        var card = Panel(0, top, PageWidth, 330, Color.White, Line);
        var head = Panel(0, 0, PageWidth, 64, Night);
        head.Controls.Add(Label("✈  " + bp.Airline.ToUpper(Tr), 22, 18, 330, 28, 14, true, Color.White));
        head.Controls.Add(Label("BİNİŞ KARTI  ·  BOARDING PASS", 330, 22, 395, 22, 11, true, Gold, TextAlignment.TopRight));
        card.Controls.Add(head);
        card.Controls.Add(Panel(0, 64, PageWidth, 4, Violet));

        Field(card, "Yolcu / Passenger", bp.PassengerName.ToUpper(Tr), 22, 82, 330, 14);
        card.Controls.Add(Label(bp.DepartureCode, 22, 130, 150, 50, 32, true));
        card.Controls.Add(Label(bp.DepartureCity, 22, 180, 180, 18, 9, false, Muted));
        card.Controls.Add(Label("✈", 170, 138, 80, 36, 20, false, Gold, TextAlignment.MiddleCenter));
        card.Controls.Add(Label(bp.ArrivalCode, 250, 130, 150, 50, 32, true));
        card.Controls.Add(Label(bp.ArrivalCity, 250, 180, 180, 18, 9, false, Muted));

        Field(card, "Uçuş / Flight", bp.FlightNumber, 22, 214, 110, 12);
        Field(card, "Tarih / Date", bp.ScheduledDeparture.ToString("dd MMM", Tr), 136, 214, 100, 12);
        Field(card, "Kalkış / Dep.", bp.ScheduledDeparture.ToString("HH:mm", Tr), 240, 214, 90, 12);
        Field(card, "Sınıf / Class", ClassText(bp.SeatClass), 334, 214, 110, 12);
        Field(card, "Kapı / Gate", bp.GateNumber ?? "—", 22, 266, 110, 16, Violet);
        Field(card, "Biniş / Boarding", bp.BoardingTime.ToString("HH:mm", Tr), 136, 266, 110, 16, Violet);
        Field(card, "Koltuk / Seat", bp.SeatNumber, 250, 266, 90, 16, Violet);
        Field(card, "Grup / Group", bp.BoardingGroup.ToString(Tr), 344, 266, 90, 16, Violet);

        // Koçan
        card.Controls.Add(Panel(468, 76, 1, 240, Line));
        card.Controls.Add(Qr($"M1{bp.PassengerName.Replace(" ", "/").ToUpperInvariant()}|{bp.PnrCode}|{bp.DepartureCode}{bp.ArrivalCode}|{bp.FlightNumber.Replace(" ", "")}|{bp.ScheduledDeparture:yyyyMMdd}|{bp.SeatNumber}|{bp.BoardingPassNumber}", 520, 84, 170));
        card.Controls.Add(Label(bp.BoardingPassNumber, 480, 258, 255, 18, 9, true, Ink, TextAlignment.TopCenter));
        card.Controls.Add(Label($"PNR {bp.PnrCode}  ·  {bp.TicketNumber}", 480, 278, 255, 16, 7.5f, false, Muted, TextAlignment.TopCenter));
        card.Controls.Add(Label($"Terminal {bp.TerminalCode ?? "—"}", 480, 296, 255, 16, 7.5f, false, Muted, TextAlignment.TopCenter));
        band.Controls.Add(card);

        // Bilgilendirme
        var y = top + 360;
        band.Controls.Add(Label("YOLCULUĞUNUZ İÇİN", 0, y, 400, 18, 9, true, Violet));
        var info =
            $"• Biniş {bp.BoardingTime:HH:mm}'de başlar; kapı kalkıştan 20 dakika önce kapanır.\n" +
            "• Güvenlik kontrolüne en az 60 dakika önce girmeniz önerilir. Sıvılar 100 ml'lik kaplarda ve şeffaf poşette olmalıdır.\n" +
            "• Kapı değişiklikleri anlık bildirim olarak gönderilir; havalimanı ekranlarını takip edin.\n" +
            $"• Check-in: {bp.CheckInTime.ToString("dd.MM.yyyy HH:mm", Tr)}";
        band.Controls.Add(Label(info, 0, y + 24, PageWidth, 90, 8.5f, false, Muted, TextAlignment.TopLeft, wrap: true));
        band.Controls.Add(Panel(0, 1010, PageWidth, 1, Line));
        band.Controls.Add(Label($"{AirportName}  ·  Çağrı merkezi {SupportPhone}", 0, 1020, PageWidth, 18, 8, false, Muted));
        return report;
    }

    private static string Duration(TimeSpan d) => $"{(int)d.TotalHours} sa {d.Minutes} dk";
    private static string ClassText(SeatClass c) => c switch
    {
        SeatClass.First => "First",
        SeatClass.Business => "Business",
        _ => "Ekonomi"
    };
    private static string StatusText(TicketStatus? s) => s switch
    {
        TicketStatus.Issued => "BİLET KESİLDİ · ISSUED",
        TicketStatus.CheckedIn => "CHECK-IN YAPILDI",
        TicketStatus.Boarded => "UÇAĞA BİNİLDİ",
        TicketStatus.Cancelled => "İPTAL",
        TicketStatus.Refunded => "İADE EDİLDİ",
        TicketStatus.Reserved => "REZERVE · ÖDEME BEKLİYOR",
        _ => ""
    };
}
