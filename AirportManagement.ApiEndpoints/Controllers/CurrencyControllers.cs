using AirportManagement.API.Infrastructure;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AirportManagement.API.Controllers;

/// <summary>
/// Para birimleri ve döviz kurları (TCMB gösterge niteliğindeki kurlar).
/// Sistem fiyatları TRY olarak saklar; web ve masaüstü bu uç noktalarla seçilen para biriminde gösterir.
/// </summary>
[AllowAnonymous, EnableRateLimiting("public")]
public class CurrenciesController(ICurrencyService currencies) : ApiControllerBase
{
    /// <summary>Güncel kurlar (1 birim döviz = RateToTry TL).</summary>
    [HttpGet]
    public async Task<ActionResult<CurrencyRatesDto>> Get(CancellationToken ct) => Ok(await currencies.GetRatesAsync(ct));

    /// <summary>Tutar çevirisi. Örnek: /api/currencies/convert?amount=4250&amp;from=TRY&amp;to=EUR</summary>
    [HttpGet("convert")]
    public async Task<ActionResult<CurrencyConversionDto>> Convert([FromQuery] decimal amount, [FromQuery] string from = "TRY", [FromQuery] string to = "EUR", CancellationToken ct = default)
    {
        if (amount < 0) return BadRequest(new { title = "Tutar negatif olamaz." });
        return Ok(await currencies.ConvertAsync(amount, from, to, ct));
    }
}
