using AirportManagement.Core.DTOs;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>Bagaj takibi (oturumsuz). Yolcu adı API tarafından maskelenir (KVKK).</summary>
[Route("baggage")]
public class BaggageController(ApiClient api) : BaseController(api)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? tn, CancellationToken ct)
    {
        ViewData["Tn"] = tn;
        if (string.IsNullOrWhiteSpace(tn)) return View((BaggageDto?)null);
        try
        {
            return View(await Api.GetAsync<BaggageDto>($"api/baggage/{Uri.EscapeDataString(tn.Trim().ToUpperInvariant())}", ct));
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            ViewData["Error"] = ex is ApiException { Status: System.Net.HttpStatusCode.NotFound }
                ? "Bu takip numarasıyla kayıtlı bagaj bulunamadı. Numarayı kontrol edip tekrar deneyin." : Friendly(ex);
            return View((BaggageDto?)null);
        }
    }
}
