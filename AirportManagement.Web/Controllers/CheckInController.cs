using AirportManagement.Core.DTOs;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>
/// Online check-in: PNR + soyad → bilet seçimi → (isteğe bağlı koltuk) → biniş kartı + PDF.
/// Pencere kuralı (kalkıştan 24 saat önce açılır, 45 dk önce kapanır) API'de uygulanır.
/// </summary>
[Route("checkin")]
public class CheckInController(ApiClient api) : BaseController(api)
{
    [HttpGet("")]
    public IActionResult Index(string? pnr, string? lastName) =>
        View(new LookupViewModel { Pnr = (pnr ?? "").ToUpperInvariant(), LastName = lastName ?? "" });

    [HttpPost(""), ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(LookupViewModel model, CancellationToken ct)
    {
        model.Pnr = (model.Pnr ?? "").Trim().ToUpperInvariant();
        if (!ModelState.IsValid) return View(model);
        try
        {
            model.Tickets = await Api.PostAsync<IReadOnlyList<TicketDto>>("api/checkin/lookup",
                new CheckInRequest { PnrCode = model.Pnr, LastName = model.LastName.Trim() }, ct);
            if (model.Tickets.Count == 0) ViewData["Error"] = "Bu PNR ve soyadla check-in yapılabilecek bilet bulunamadı.";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { ViewData["Error"] = Friendly(ex); }
        return View(model);
    }

    [HttpPost("complete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(string pnr, string lastName, int ticketId, string? seat, CancellationToken ct)
    {
        var model = new LookupViewModel { Pnr = pnr, LastName = lastName };
        try
        {
            model.BoardingPass = await Api.PostAsync<BoardingPassDto>("api/checkin", new CheckInRequest
            {
                PnrCode = pnr, LastName = lastName, TicketId = ticketId,
                PreferredSeat = string.IsNullOrWhiteSpace(seat) ? null : seat.Trim().ToUpperInvariant(), IsOnline = true
            }, ct);
            Toast("Check-in tamamlandı · Biniş kartınız hazır", "bi-check2-circle");
            return View("Pass", model);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            try { model.Tickets = await Api.PostAsync<IReadOnlyList<TicketDto>>("api/checkin/lookup", new CheckInRequest { PnrCode = pnr, LastName = lastName }, ct); }
            catch (ApiException) { }
            ViewData["Error"] = Friendly(ex);
            return View("Index", model);
        }
    }

    [HttpGet("pass/{boardingPassNumber}")]
    public async Task<IActionResult> Pass(string boardingPassNumber, CancellationToken ct)
    {
        var bp = await Api.TryGetAsync<BoardingPassDto>($"api/checkin/boarding-pass/{Uri.EscapeDataString(boardingPassNumber)}", ct);
        if (bp is null) return NotFound();
        return View(new LookupViewModel { Pnr = bp.PnrCode, BoardingPass = bp });
    }

    [HttpGet("pass/{boardingPassNumber}/pdf")]
    public async Task<IActionResult> PassPdf(string boardingPassNumber, bool inline = false, CancellationToken ct = default)
    {
        try
        {
            var (content, type, name) = await Api.GetFileAsync($"api/checkin/boarding-pass/{Uri.EscapeDataString(boardingPassNumber)}/pdf", ct);
            return inline ? File(content, type) : File(content, type, name);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction(nameof(Pass), new { boardingPassNumber });
        }
    }
}
