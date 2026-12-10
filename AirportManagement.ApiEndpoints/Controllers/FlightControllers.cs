using AirportManagement.API.Infrastructure;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AirportManagement.API.Controllers;

/// <summary>Uçuşlar. Arama ve detay herkese açıktır (web sitesi), değişiklikler yöneticilere aittir.</summary>
public class FlightsController(IFlightService flights, IItineraryService itineraries) : ApiControllerBase
{
    /// <summary>
    /// Yolculuk arama (web sitesi): direkt uçuşlar ve IST aktarmalı bağlantılar.
    /// Örnek: /api/flights/itineraries?from=CDG&amp;to=ICN&amp;date=2026-12-12
    /// </summary>
    [HttpGet("itineraries"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<IReadOnlyList<ItineraryDto>>> Itineraries([FromQuery] string from, [FromQuery] string to, [FromQuery] DateOnly date, CancellationToken ct) =>
        Ok(await itineraries.SearchAsync(from, to, date, ct));

    /// <summary>Uçuş arama (tarih, kalkış, varış, durum, metin).</summary>
    [HttpGet, AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<PagedResult<FlightDto>>> Search([FromQuery] FlightSearchQuery query, CancellationToken ct) =>
        Ok(await flights.SearchAsync(query, ct));

    [HttpGet("{id:int}"), AllowAnonymous]
    public async Task<ActionResult<FlightDto>> Get(int id, CancellationToken ct) => Ok(await flights.GetByIdAsync(id, ct));

    /// <summary>Koltuk haritası (dolu koltuklar).</summary>
    [HttpGet("{id:int}/seatmap"), AllowAnonymous]
    public async Task<ActionResult<SeatMapDto>> SeatMap(int id, CancellationToken ct) => Ok(await flights.GetSeatMapAsync(id, ct));

    /// <summary>Yolcu listesi (manifest).</summary>
    [HttpGet("{id:int}/manifest"), Authorize(Roles = RoleGroups.FrontDesk)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> Manifest(int id, CancellationToken ct) =>
        Ok(await flights.GetPassengerManifestAsync(id, ct));

    [HttpPost, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<FlightDto>> Create(FlightRequest request, CancellationToken ct)
    {
        var created = await flights.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<FlightDto>> Update(int id, FlightRequest request, CancellationToken ct) =>
        Ok(await flights.UpdateAsync(id, request, ct));

    /// <summary>Durum değişikliği (Boarding, Delayed, Departed, Arrived...). Gecikmede yolculara bildirim gider.</summary>
    [HttpPatch("{id:int}/status"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<FlightDto>> UpdateStatus(int id, UpdateFlightStatusRequest request, CancellationToken ct) =>
        Ok(await flights.UpdateStatusAsync(id, request, ct));

    /// <summary>Kapı atama (kapı doluluk kontrolü yapılır).</summary>
    [HttpPut("{id:int}/gate"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<FlightDto>> AssignGate(int id, AssignGateRequest request, CancellationToken ct) =>
        Ok(await flights.AssignGateAsync(id, request.GateId, ct));

    /// <summary>Uçuşu iptal eder (kayıt silinmez). Biletler iade edilir, yolculara bildirim gider.</summary>
    [HttpDelete("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<IActionResult> Cancel(int id, [FromQuery] string? reason, CancellationToken ct)
    {
        await flights.CancelAsync(id, reason, ct);
        return NoContent();
    }
}

public class AirportsController(IAirportService airports) : ApiControllerBase
{
    /// <summary>Havalimanları (gerçek veri, ~3.200 kayıt). q: IATA/şehir/ad/ülke araması, take: en fazla kayıt.</summary>
    [HttpGet, AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<IReadOnlyList<AirportDto>>> Get([FromQuery] string? q, [FromQuery] int? take, CancellationToken ct) =>
        Ok(await airports.GetAllAsync(q, take, ct));

    /// <summary>İki havalimanı arası büyük daire mesafesi (km) ve tahmini uçuş süresi (dk).</summary>
    [HttpGet("distance"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<object>> Distance([FromQuery] string from, [FromQuery] string to, CancellationToken ct)
    {
        var km = await airports.GetDistanceKmAsync(from, to, ct);
        return Ok(new { from = from.ToUpperInvariant(), to = to.ToUpperInvariant(), distanceKm = km,
            estimatedMinutes = km is null ? (int?)null : AirportManagement.Application.Common.GeoMath.EstimatedBlockMinutes(km.Value) });
    }

    [HttpPost, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<AirportDto>> Create(AirportRequest request, CancellationToken ct) => Ok(await airports.CreateAsync(request, ct));

    [HttpPut("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<AirportDto>> Update(int id, AirportRequest request, CancellationToken ct) => Ok(await airports.UpdateAsync(id, request, ct));
}

[Route("api/aircraft")]
[Authorize(Roles = RoleGroups.Managers)]
public class AircraftController(IAircraftService aircraft) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AircraftDto>>> Get([FromQuery] string? search, CancellationToken ct) => Ok(await aircraft.GetAllAsync(search, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AircraftDto>> GetById(int id, CancellationToken ct) => Ok(await aircraft.GetByIdAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<AircraftDto>> Create(AircraftRequest request, CancellationToken ct)
    {
        var created = await aircraft.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AircraftDto>> Update(int id, AircraftRequest request, CancellationToken ct) => Ok(await aircraft.UpdateAsync(id, request, ct));

    /// <summary>Uçağı pasifleştirir (soft delete).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await aircraft.DeleteAsync(id, ct);
        return NoContent();
    }
}

[Authorize(Roles = RoleGroups.Staff)]
public class TerminalsController(ITerminalService terminals) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TerminalDto>>> Get(CancellationToken ct) => Ok(await terminals.GetTerminalsAsync(ct));

    [HttpPost, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<TerminalDto>> Create(TerminalRequest request, CancellationToken ct) => Ok(await terminals.CreateTerminalAsync(request, ct));

    [HttpPut("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<TerminalDto>> Update(int id, TerminalRequest request, CancellationToken ct) => Ok(await terminals.UpdateTerminalAsync(id, request, ct));
}

[Authorize(Roles = RoleGroups.Staff)]
public class GatesController(ITerminalService terminals) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GateDto>>> Get([FromQuery] int? terminalId, CancellationToken ct) => Ok(await terminals.GetGatesAsync(terminalId, ct));

    /// <summary>Kapının günlük uçuş programı (doluluk).</summary>
    [HttpGet("{id:int}/schedule")]
    public async Task<ActionResult<IReadOnlyList<FlightDto>>> Schedule(int id, [FromQuery] DateOnly? date, CancellationToken ct) =>
        Ok(await terminals.GetGateScheduleAsync(id, date ?? DateOnly.FromDateTime(DateTime.Today), ct));

    [HttpPost, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<GateDto>> Create(GateRequest request, CancellationToken ct) => Ok(await terminals.CreateGateAsync(request, ct));

    [HttpPut("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<GateDto>> Update(int id, GateRequest request, CancellationToken ct) => Ok(await terminals.UpdateGateAsync(id, request, ct));
}
