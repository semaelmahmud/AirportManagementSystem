using System.Net.Http.Json;
using System.Security.Claims;

namespace AirportManagement.Web.Services;

/// <summary>
/// Sayfa ziyaretlerini API'ye bildirir (POST /api/activity/visit). Yalnızca sayfa (HTML) istekleri sayılır;
/// statik dosyalar, PDF'ler ve asistan istekleri sayılmaz. Aynı tarayıcı 30 dakikada bir kez kaydedilir ("ams.v" çerezi).
/// Gönderim arka planda yapılır; API'ye ulaşılamazsa sayfa yine normal açılır.
/// </summary>
public class VisitTrackingMiddleware(RequestDelegate next, IHttpClientFactory httpFactory, ILogger<VisitTrackingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "/";
        var isPage = HttpMethods.IsGet(context.Request.Method) && !Path.HasExtension(path)
                     && !path.StartsWith("/assistant", StringComparison.OrdinalIgnoreCase)
                     && !path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
                     && !path.Contains("/pdf", StringComparison.OrdinalIgnoreCase) && !path.Contains("eticket", StringComparison.OrdinalIgnoreCase)
                     && !context.Request.Cookies.ContainsKey("ams.v");
        if (isPage)
        {
            context.Response.Cookies.Append("ams.v", "1", new CookieOptions { MaxAge = TimeSpan.FromMinutes(30), HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = true });
            var visit = new
            {
                Path = path + context.Request.QueryString.Value,
                Referrer = context.Request.Headers.Referer.ToString() is { Length: > 0 } r && !r.Contains(context.Request.Host.Value ?? "~", StringComparison.OrdinalIgnoreCase) ? r : null,
                Language = context.Request.Cookies["ams.lang"] ?? context.Request.Headers.AcceptLanguage.ToString().Split(',').FirstOrDefault(),
                ClientIp = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim() ?? context.Connection.RemoteIpAddress?.ToString(),
                UserAgent = context.Request.Headers.UserAgent.ToString(),
                UserEmail = context.User.FindFirst(ClaimTypes.Email)?.Value,
                UserName = context.User.Identity?.IsAuthenticated == true ? context.User.Identity.Name : null
            };
            _ = Task.Run(async () =>
            {
                try { using var res = await httpFactory.CreateClient("api-bg").PostAsJsonAsync("api/activity/visit", visit); }
                catch (Exception ex) { logger.LogDebug("Ziyaret kaydı gönderilemedi: {Message}", ex.Message); }
            });
        }
        await next(context);
    }
}

public static class VisitTrackingExtensions
{
    public static IApplicationBuilder UseVisitTracking(this IApplicationBuilder app) => app.UseMiddleware<VisitTrackingMiddleware>();
}
