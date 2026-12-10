using AirportManagement.Core.DTOs;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>"Rezervasyonum": oturum açmadan PNR + soyad ile biletleri görme ve e-bilet PDF'ini indirme.</summary>
[Route("manage")]
public class ManageController(ApiClient api) : BaseController(api)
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
            if (model.Tickets.Count == 0) ViewData["Error"] = "Bu PNR ve soyadla eşleşen bilet bulunamadı.";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { ViewData["Error"] = Friendly(ex); }
        return View(model);
    }

    [HttpGet("eticket")]
    public async Task<IActionResult> ETicket(string pnr, string lastName, CancellationToken ct)
    {
        try
        {
            var (content, type, name) = await Api.GetFileAsync(
                $"api/reservations/pnr/{Uri.EscapeDataString(pnr)}/eticket.pdf?lastName={Uri.EscapeDataString(lastName)}", ct);
            return File(content, type, name);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Toast(Friendly(ex), "bi-exclamation-triangle");
            return RedirectToAction(nameof(Index), new { pnr, lastName });
        }
    }
}
