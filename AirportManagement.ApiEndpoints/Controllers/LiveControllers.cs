using AirportManagement.Core.DTOs;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AirportManagement.API.Controllers;

/// <summary>
/// Gerçek hava trafiği (OpenSky Network). Web sitesindeki "Canlı hava sahası" ve
/// yönetim panelindeki gerçek uçuş listesi bu uç noktalardan beslenir.
/// </summary>
[AllowAnonymous, EnableRateLimiting("public")]
public class LiveController(ILiveFlightService live) : ApiControllerBase
{
    /// <summary>Havalimanı çevresindeki gerçek uçaklar. Örnek: /api/live/airspace?airport=IST&amp;radiusKm=150</summary>
    [HttpGet("airspace")]
    public async Task<ActionResult<LiveAirspaceDto>> Airspace([FromQuery] string airport = "IST", [FromQuery] double radiusKm = 150, CancellationToken ct = default) =>
        Ok(await live.GetAirspaceAsync(airport, radiusKm, ct));

    /// <summary>Havalimanının gerçek kalkış ve varışları (OpenSky; önceki günün kayıtları).</summary>
    [HttpGet("board")]
    public async Task<ActionResult<LiveBoardDto>> Board([FromQuery] string airport = "IST", CancellationToken ct = default) =>
        Ok(await live.GetBoardAsync(airport, ct));
}
