using System.Diagnostics;
using AirportManagement.Core.DTOs;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

public class HomeController(ApiClient api) : BaseController(api)
{
    private static readonly (string Key, string Iata, string City, string Cc, string Tag)[] Featured =
    [
        ("paris", "CDG", "Paris", "FR", "En çok tercih edilen"),
        ("dubai", "DXB", "Dubai", "AE", "Lüks seçim"),
        ("tokyo", "HND", "Tokyo", "JP", "Uzak doğu"),
        ("london", "LHR", "Londra", "GB", "Hafta sonu"),
        ("rome", "FCO", "Roma", "IT", "Fırsat")
    ];

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = new HomeViewModel();
        var today = DateOnly.FromDateTime(DateTime.Today);

        // Canlı pano: bugün IST'den kalkan ve IST'ye inen uçuşlar
        var dep = Api.TryGetAsync<PagedResult<FlightDto>>($"api/flights?from=IST&date={today:yyyy-MM-dd}&pageSize=100", ct);
        var arr = Api.TryGetAsync<PagedResult<FlightDto>>($"api/flights?to=IST&date={today:yyyy-MM-dd}&pageSize=100", ct);

        // Popüler destinasyonlar: önümüzdeki günlerin gerçek tarifesinden en düşük fiyat
        var searchDate = today.AddDays(7);
        var cards = Featured.Select(async f =>
        {
            IReadOnlyList<ItineraryDto>? list = null;
            for (var d = 0; d < 4 && (list is null || list.Count == 0); d++)
                list = await Api.TryGetAsync<IReadOnlyList<ItineraryDto>>($"api/flights/itineraries?from=IST&to={f.Iata}&date={searchDate.AddDays(d):yyyy-MM-dd}", ct);
            var direct = list?.Where(i => i.Stops == 0).ToList() ?? [];
            return new DestinationCard(f.Key, f.Iata, f.City, f.Cc, f.Tag,
                direct.Count > 0 ? direct.Min(i => i.TotalPrice) : list?.Count > 0 ? list.Min(i => i.TotalPrice) : null,
                direct.Count > 0 ? direct.Min(i => i.TotalMinutes) : null);
        }).ToList();

        var now = DateTime.Now.AddMinutes(-30);
        model.Departures = (await dep)?.Items.Where(f => f.DepartureAirportCode == "IST" && f.ScheduledDeparture >= now).OrderBy(f => f.ScheduledDeparture).Take(8).ToList() ?? [];
        model.Arrivals = (await arr)?.Items.Where(f => f.ArrivalAirportCode == "IST" && f.ScheduledArrival >= now).OrderBy(f => f.ScheduledArrival).Take(8).ToList() ?? [];
        model.Destinations = await Task.WhenAll(cards);
        model.DefaultDate = searchDate.ToString("yyyy-MM-dd");
        return View(model);
    }

    public IActionResult About() => View();
    public IActionResult Contact() => View();
    public IActionResult Soon() => RedirectToAction(nameof(Index));

    [Route("home/status/{code:int}")]
    public IActionResult Status(int code)
    {
        ViewData["Code"] = code;
        return View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
