using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>
/// BİLET SATIN ALMA AKIŞI (yolcu hesabıyla):
///   1) Koltuk seçimi  → 2) Rezervasyon (her uçuş bacağı için PNR)  → 3) Ödeme (simülasyon)
///   4) Onay: biletler kesilir, e-bilet PDF'i indirilir
/// Tüm iş kuralları API'dedir (koltuk çakışması, kapasite, fiyat); Web yalnızca ekranları yönetir.
/// </summary>
[Authorize(Roles = Roles.Passenger)]
[Route("booking")]
public class BookingController(ApiClient api) : BaseController(api)
{
    private static decimal Multiplier(SeatClass c) => c switch { SeatClass.First => 4m, SeatClass.Business => 2.5m, _ => 1m };

    [HttpGet("seats")]
    public async Task<IActionResult> Seats(string flights, SeatClass cabin = SeatClass.Economy, CancellationToken ct = default)
    {
        var ids = ParseIds(flights);
        if (ids.Count == 0) return RedirectToAction("Index", "Home");
        try
        {
            var legs = new List<SeatLeg>();
            foreach (var id in ids)
            {
                var f = await Api.GetAsync<FlightDto>($"api/flights/{id}", ct);
                var map = await Api.GetAsync<SeatMapDto>($"api/flights/{id}/seatmap", ct);
                legs.Add(new SeatLeg(f, map, Math.Round(f.BasePrice * Multiplier(cabin), 2)));
            }
            return View(new SeatSelectionViewModel { Cabin = cabin, Legs = legs });
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction("Index", "Home");
        }
    }

    /// <summary>Seçilen koltuklarla her bacak için rezervasyon oluşturur. Bir bacak başarısız olursa öncekiler iptal edilir.</summary>
    [HttpPost("seats"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reserve(string flights, SeatClass cabin, List<string?> seats, CancellationToken ct = default)
    {
        var ids = ParseIds(flights);
        var passengerId = PassengerId;
        if (passengerId is null) { Toast("Hesabınıza bağlı yolcu kaydı bulunamadı.", "bi-exclamation-triangle"); return RedirectToAction("Index", "Home"); }

        var created = new List<ReservationDto>();
        try
        {
            for (var i = 0; i < ids.Count; i++)
            {
                var seat = i < seats.Count && !string.IsNullOrWhiteSpace(seats[i]) ? seats[i]!.Trim().ToUpperInvariant() : null;
                created.Add(await Api.PostAsync<ReservationDto>("api/reservations", new CreateReservationRequest
                {
                    FlightId = ids[i],
                    PassengerId = passengerId.Value,
                    Passengers = [new ReservationPassengerRequest { PassengerId = passengerId.Value, SeatClass = cabin, SeatNumber = seat }],
                    Notes = ids.Count > 1 ? $"Aktarmalı yolculuk · bacak {i + 1}/{ids.Count}" : null
                }, ct));
            }
            return RedirectToAction(nameof(Pay), new { pnrs = string.Join(",", created.Select(r => r.PnrCode)) });
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            foreach (var r in created)
                try { await Api.PostAsync<ReservationDto>($"api/reservations/{r.Id}/cancel", new CancelReservationRequest { Reason = "Aktarmalı rezervasyonun diğer bacağı oluşturulamadı" }, ct); }
                catch (ApiException) { }
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction(nameof(Seats), new { flights, cabin });
        }
    }

    [HttpGet("pay")]
    public async Task<IActionResult> Pay(string pnrs, CancellationToken ct = default)
    {
        var model = new PaymentViewModel { Reservations = await LoadAsync(pnrs, ct) };
        if (model.Reservations.Count == 0) return RedirectToAction("Index", "Account");
        if (model.Outstanding <= 0) return RedirectToAction(nameof(Done), new { pnrs });
        return View(model);
    }

    /// <summary>
    /// Ödeme (simülasyon). Kart numarası yalnızca biçim (Luhn) kontrolünden geçer; hiçbir yere gönderilmez ve saklanmaz.
    /// Gerçek ödemede bu adım bankanın 3D Secure sayfasına yönlendirme olur (IPaymentGateway).
    /// </summary>
    [HttpPost("pay"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(string pnrs, PaymentMethod method, string? cardHolder, string? cardNumber, string? expiry, string? cvc, CancellationToken ct = default)
    {
        var reservations = await LoadAsync(pnrs, ct);
        var model = new PaymentViewModel { Reservations = reservations };
        var digits = new string((cardNumber ?? "").Where(char.IsDigit).ToArray());
        if (method is PaymentMethod.CreditCard or PaymentMethod.DebitCard)
        {
            if (string.IsNullOrWhiteSpace(cardHolder) || !Luhn(digits) || !ValidExpiry(expiry) || (cvc ?? "").Trim().Length is < 3 or > 4)
            {
                ViewData["Error"] = "Kart bilgilerini kontrol edin (ad soyad, 16 haneli kart numarası, AA/YY son kullanma, CVC).";
                return View(model);
            }
        }
        try
        {
            foreach (var r in reservations.Where(r => r.OutstandingAmount > 0 && r.Status == ReservationStatus.Pending))
                await Api.PostAsync<PaymentDto>("api/payments", new CreatePaymentRequest { ReservationId = r.Id, Method = method }, ct);
            Toast("Ödeme onaylandı · Biletleriniz kesildi", "bi-check2-circle");
            return RedirectToAction(nameof(Done), new { pnrs });
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            return ViewWithError("Pay", model, ex);
        }
    }

    [HttpGet("done")]
    public async Task<IActionResult> Done(string pnrs, CancellationToken ct = default)
    {
        var list = await LoadAsync(pnrs, ct);
        if (list.Count == 0) return RedirectToAction("Index", "Account");
        return View(new PaymentViewModel { Reservations = list });
    }

    /// <summary>E-bilet PDF (API'den, kullanıcının oturumuyla).</summary>
    [HttpGet("eticket/{pnr}")]
    public async Task<IActionResult> ETicket(string pnr, CancellationToken ct = default)
    {
        try
        {
            var (content, type, name) = await Api.GetFileAsync($"api/reservations/pnr/{Uri.EscapeDataString(pnr)}/eticket.pdf", ct);
            return File(content, type, name);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction("Index", "Account");
        }
    }

    [HttpPost("cancel/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct = default)
    {
        try
        {
            await Api.PostAsync<ReservationDto>($"api/reservations/{id}/cancel", new CancelReservationRequest { Reason = "Yolcu web sitesinden iptal etti" }, ct);
            Toast("Rezervasyon iptal edildi. Ödeme yapıldıysa iade başlatıldı.", "bi-x-circle");
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { Toast(Friendly(ex), "bi-exclamation-triangle"); }
        return RedirectToAction("Index", "Account");
    }

    private async Task<List<ReservationDto>> LoadAsync(string? pnrs, CancellationToken ct)
    {
        var list = new List<ReservationDto>();
        foreach (var pnr in (pnrs ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(4))
        {
            var r = await Api.TryGetAsync<ReservationDto>($"api/reservations/pnr/{Uri.EscapeDataString(pnr)}", ct);
            if (r is not null) list.Add(r);
        }
        return list;
    }

    private static List<int> ParseIds(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => int.TryParse(s, out var i) ? i : 0).Where(i => i > 0).Take(2).ToList();

    /// <summary>Kart numarası biçim kontrolü (Luhn algoritması).</summary>
    public static bool Luhn(string digits)
    {
        if (digits.Length is < 13 or > 19) return false;
        var sum = 0; var alt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var n = digits[i] - '0';
            if (alt) { n *= 2; if (n > 9) n -= 9; }
            sum += n; alt = !alt;
        }
        return sum % 10 == 0;
    }

    private static bool ValidExpiry(string? mmYy)
    {
        var p = (mmYy ?? "").Split('/', StringSplitOptions.TrimEntries);
        if (p.Length != 2 || !int.TryParse(p[0], out var m) || !int.TryParse(p[1], out var y) || m is < 1 or > 12) return false;
        var end = new DateTime(2000 + y, m, 1).AddMonths(1);
        return end > DateTime.Today;
    }
}
