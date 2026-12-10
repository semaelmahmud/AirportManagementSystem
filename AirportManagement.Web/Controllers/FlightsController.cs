using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>Uçuş arama sonuçları: direkt ve İstanbul aktarmalı yolculuklar (API: /api/flights/itineraries).</summary>
public class FlightsController(ApiClient api) : BaseController(api)
{
    public async Task<IActionResult> Index(string? from, string? to, DateOnly? date, SeatClass cabin = SeatClass.Economy,
        string? fromLabel = null, string? toLabel = null, CancellationToken ct = default)
    {
        var model = new FlightSearchViewModel
        {
            From = (from ?? "IST").Trim().ToUpperInvariant(),
            To = (to ?? "").Trim().ToUpperInvariant(),
            Date = date ?? DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
            Cabin = cabin,
            FromLabel = fromLabel,
            ToLabel = toLabel
        };
        if (model.To.Length != 3 || model.From.Length != 3)
        {
            model.Error = "Lütfen listeden kalkış ve varış havalimanını seçin.";
            return View(model);
        }
        if (model.Date < DateOnly.FromDateTime(DateTime.Today))
        {
            model.Error = "Geçmiş bir tarih için uçuş aranamaz.";
            return View(model);
        }
        try
        {
            model.Results = await Api.GetAsync<IReadOnlyList<ItineraryDto>>(
                $"api/flights/itineraries?from={model.From}&to={model.To}&date={model.Date:yyyy-MM-dd}", ct);
            if (model.Results.Count > 0)
            {
                var first = model.Results[0];
                model.FromLabel ??= $"{first.Segments[0].DepartureCity} ({first.FromCode})";
                model.ToLabel ??= $"{first.Segments[^1].ArrivalCity} ({first.ToCode})";
            }
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            model.Error = Friendly(ex);
        }
        model.FromLabel ??= model.From;
        model.ToLabel ??= model.To;
        return View(model);
    }
}
