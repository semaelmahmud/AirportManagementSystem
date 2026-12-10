using AirportManagement.Core.Constants;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.API.Controllers;

/// <summary>
/// API'nin ayakta olup olmadığını kontrol etmek için basit bir uç nokta.
/// WPF ve Web uygulamaları bağlantı testini bununla yapacak.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    /// <summary>API durumunu döndürür.</summary>
    /// <response code="200">API çalışıyor.</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(new
    {
        status = "Healthy",
        service = "Airport Management API",
        serverTimeUtc = DateTime.UtcNow,
        roles = Roles.All
    });
}
