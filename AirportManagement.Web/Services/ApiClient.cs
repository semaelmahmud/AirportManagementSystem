using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AirportManagement.Web.Services;

/// <summary>API'nin döndürdüğü hata (ProblemDetails). Ekranda Title/Detail gösterilir.</summary>
public class ApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// Web sitesinin API ile konuştuğu tek sınıf. Web veritabanına ASLA bağlanmaz.
/// Oturum açmış kullanıcının JWT'si (çerezdeki "access_token" claim'i) her isteğe Bearer olarak eklenir.
/// </summary>
public class ApiClient(HttpClient http, IHttpContextAccessor accessor)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private HttpRequestMessage Request(HttpMethod method, string url, object? body = null)
    {
        var req = new HttpRequestMessage(method, url.TrimStart('/'));
        var token = accessor.HttpContext?.User.FindFirst(AuthClaims.AccessToken)?.Value;
        if (!string.IsNullOrEmpty(token)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // Gerçek ziyaretçi bilgisi (API'de kişi başı istek sınırı ve "kim giriş yaptı" bildirimi için)
        var http = accessor.HttpContext;
        var ip = http?.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim() ?? http?.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrEmpty(ip)) req.Headers.TryAddWithoutValidation("X-Client-IP", ip);
        var ua = http?.Request.Headers.UserAgent.ToString();
        if (!string.IsNullOrEmpty(ua)) req.Headers.TryAddWithoutValidation("X-Client-UA", ua.Length > 300 ? ua[..300] : ua);
        var culture = accessor.HttpContext?.Request.Cookies["ams.lang"];
        req.Headers.AcceptLanguage.ParseAdd(string.IsNullOrEmpty(culture) ? "tr-TR" : culture);
        if (body is not null) req.Content = JsonContent.Create(body, options: Json);
        return req;
    }

    private static async Task EnsureAsync(HttpResponseMessage res, CancellationToken ct)
    {
        if (res.IsSuccessStatusCode) return;
        string message = res.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.",
            HttpStatusCode.Forbidden => "Bu işlem için yetkiniz yok.",
            HttpStatusCode.NotFound => "Kayıt bulunamadı.",
            HttpStatusCode.TooManyRequests => "Çok fazla istek gönderildi. Lütfen biraz sonra tekrar deneyin.",
            _ => "İşlem tamamlanamadı."
        };
        try
        {
            var problem = await res.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            if (problem.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var list = errors.EnumerateObject().SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString())).Where(s => !string.IsNullOrEmpty(s));
                var joined = string.Join(" ", list);
                if (!string.IsNullOrEmpty(joined)) message = joined;
            }
            else if (problem.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String) message = detail.GetString()!;
            else if (problem.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String) message = title.GetString()!;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException) { }
        throw new ApiException(res.StatusCode, message);
    }

    public async Task<T> GetAsync<T>(string url, CancellationToken ct = default)
    {
        using var res = await http.SendAsync(Request(HttpMethod.Get, url), ct);
        await EnsureAsync(res, ct);
        return (await res.Content.ReadFromJsonAsync<T>(Json, ct))!;
    }

    public async Task<T?> TryGetAsync<T>(string url, CancellationToken ct = default)
    {
        try { return await GetAsync<T>(url, ct); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException) { return default; }
    }

    public async Task<T> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct = default)
    {
        using var res = await http.SendAsync(Request(method, url, body), ct);
        await EnsureAsync(res, ct);
        if (res.StatusCode == HttpStatusCode.NoContent) return default!;
        return (await res.Content.ReadFromJsonAsync<T>(Json, ct))!;
    }

    public Task<T> PostAsync<T>(string url, object? body, CancellationToken ct = default) => SendAsync<T>(HttpMethod.Post, url, body, ct);

    /// <summary>PDF / Excel gibi dosya indirir.</summary>
    public async Task<(byte[] Content, string ContentType, string FileName)> GetFileAsync(string url, CancellationToken ct = default)
    {
        using var res = await http.SendAsync(Request(HttpMethod.Get, url), ct);
        await EnsureAsync(res, ct);
        var bytes = await res.Content.ReadAsByteArrayAsync(ct);
        var type = res.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var name = res.Content.Headers.ContentDisposition?.FileNameStar ?? res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "belge";
        return (bytes, type, name);
    }
}

/// <summary>Web çerezinde tutulan claim adları.</summary>
public static class AuthClaims
{
    public const string AccessToken = "access_token";
    public const string PassengerId = "passenger_id";
}
