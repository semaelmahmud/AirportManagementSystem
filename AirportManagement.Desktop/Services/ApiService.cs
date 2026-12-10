using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AirportManagement.Core.DTOs;

namespace AirportManagement.Desktop.Services;

/// <summary>API hatası (ProblemDetails mesajı ile).</summary>
public class ApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// Masaüstü uygulamasının API ile konuştuğu tek sınıf. Masaüstü veritabanına bağlanmaz.
/// Giriş sonrası alınan JWT her isteğe "Authorization: Bearer" olarak eklenir.
/// </summary>
public class ApiService
{
    private readonly HttpClient _http;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public ApiService(string baseUrl, bool acceptDevCertificate)
    {
        var handler = new HttpClientHandler();
        if (acceptDevCertificate && new Uri(baseUrl).IsLoopback)
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        _http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/"), Timeout = TimeSpan.FromSeconds(40) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("AirportManagement.Desktop/1.0 (Windows)");
    }

    public string BaseUrl => _http.BaseAddress!.ToString();
    public AuthResponse? Session { get; private set; }
    public UserDto? User => Session?.User;
    public bool IsInRole(params string[] roles) => User?.Roles.Any(roles.Contains) == true;

    public async Task LoginAsync(string email, string password)
    {
        var auth = await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth/login", new LoginRequest { Email = email, Password = password });
        Session = auth;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
    }

    public void Logout()
    {
        Session = null;
        _http.DefaultRequestHeaders.Authorization = null;
    }

    public Task<T> GetAsync<T>(string url) => SendAsync<T>(HttpMethod.Get, url, null);
    public Task<T> PostAsync<T>(string url, object? body) => SendAsync<T>(HttpMethod.Post, url, body);
    public Task<T> PatchAsync<T>(string url, object? body) => SendAsync<T>(HttpMethod.Patch, url, body);
    public Task<T> PutAsync<T>(string url, object? body) => SendAsync<T>(HttpMethod.Put, url, body);

    /// <summary>Sayfalı uç noktalardaki "items" listesini veya düz listeyi döndürür.</summary>
    public async Task<List<T>> GetListAsync<T>(string url)
    {
        var json = await GetAsync<JsonElement>(url);
        var arr = json.ValueKind == JsonValueKind.Object && json.TryGetProperty("items", out var items) ? items : json;
        return arr.Deserialize<List<T>>(Json) ?? [];
    }

    public async Task<T> SendAsync<T>(HttpMethod method, string url, object? body)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null) req.Content = JsonContent.Create(body, options: Json);
        using var res = await _http.SendAsync(req);
        await EnsureAsync(res);
        var text = await res.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text)) return default!;
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    public async Task<(byte[] Content, string FileName)> GetFileAsync(string url)
    {
        using var res = await _http.GetAsync(url);
        await EnsureAsync(res);
        var name = res.Content.Headers.ContentDisposition?.FileNameStar ?? res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "belge";
        return (await res.Content.ReadAsByteArrayAsync(), name);
    }

    private static async Task EnsureAsync(HttpResponseMessage res)
    {
        if (res.IsSuccessStatusCode) return;
        var message = res.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Oturum süresi doldu veya bilgiler hatalı.",
            HttpStatusCode.Forbidden => "Bu işlem için yetkiniz yok.",
            HttpStatusCode.NotFound => "Kayıt bulunamadı.",
            _ => $"İşlem tamamlanamadı ({(int)res.StatusCode})."
        };
        try
        {
            var p = await res.Content.ReadFromJsonAsync<JsonElement>(Json);
            if (p.TryGetProperty("errors", out var errs) && errs.ValueKind == JsonValueKind.Object)
            {
                var all = string.Join(" ", errs.EnumerateObject().SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString())));
                if (!string.IsNullOrWhiteSpace(all)) message = all;
            }
            else if (p.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String) message = d.GetString()!;
            else if (p.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) message = t.GetString()!;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException) { }
        throw new ApiException(res.StatusCode, message);
    }
}
