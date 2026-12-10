using System.Net.Http.Json;
using System.Text.Json;
using AirportManagement.Application.Common;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// GERÇEK HAVA TRAFİĞİ — OpenSky Network REST API (https://opensky-network.org/apidoc/rest.html)
///  • /states/all  : belirli bir alandaki uçakların anlık konumu (ADS-B, ~10 sn çözünürlük)
///  • /flights/departure, /flights/arrival : havalimanının gerçekleşmiş uçuşları (gece işlenir → önceki gün)
/// Anonim erişim günlük kotalıdır; bu yüzden sonuçlar önbelleğe alınır (konumlar 60 sn, uçuş listesi 30 dk).
/// OpenSky'a ulaşılamazsa sistem çalışmaya devam eder, ekranda "veri alınamadı" mesajı gösterilir.
/// </summary>
public class OpenSkyLiveFlightService(
    IHttpClientFactory httpFactory,
    IMemoryCache cache,
    AirportDbContext db,
    Microsoft.Extensions.Configuration.IConfiguration configuration,
    ILogger<OpenSkyLiveFlightService> logger) : ILiveFlightService
{
    public const string HttpClientName = "opensky";
    public const string BaseUrl = "https://opensky-network.org/api/";
    public const string TokenUrl = "https://auth.opensky-network.org/auth/realms/opensky-network/protocol/openid-connect/token";

    /// <summary>Çağrı kodu (callsign) önekinden havayolu adı (ICAO havayolu kodu).</summary>
    private static readonly Dictionary<string, string> Airlines = new()
    {
        ["THY"] = "Turkish Airlines", ["PGT"] = "Pegasus", ["SXS"] = "SunExpress", ["AJA"] = "AJet", ["KKK"] = "AJet",
        ["CAI"] = "Corendon", ["TKJ"] = "AJet", ["MNB"] = "MNG Airlines", ["ACT"] = "ACT Airlines", ["ULC"] = "ULS Cargo",
        ["DLH"] = "Lufthansa", ["AFR"] = "Air France", ["BAW"] = "British Airways", ["KLM"] = "KLM", ["UAE"] = "Emirates",
        ["QTR"] = "Qatar Airways", ["ETD"] = "Etihad", ["SVA"] = "Saudia", ["AFL"] = "Aeroflot", ["AZG"] = "Azerbaijan Airlines",
        ["UAL"] = "United", ["AAL"] = "American", ["DAL"] = "Delta", ["AUA"] = "Austrian", ["SWR"] = "Swiss", ["ITY"] = "ITA Airways",
        ["IBE"] = "Iberia", ["WZZ"] = "Wizz Air", ["RYR"] = "Ryanair", ["EZY"] = "easyJet", ["LOT"] = "LOT", ["ROT"] = "TAROM",
        ["AEE"] = "Aegean", ["MSR"] = "EgyptAir", ["RJA"] = "Royal Jordanian", ["MEA"] = "Middle East Airlines", ["KAC"] = "Kuwait Airways",
        ["IRA"] = "Iran Air", ["UZB"] = "Uzbekistan Airways", ["KZR"] = "Air Astana", ["CSN"] = "China Southern", ["CCA"] = "Air China",
        ["KAL"] = "Korean Air", ["AAR"] = "Asiana", ["JAL"] = "Japan Airlines", ["ANA"] = "All Nippon", ["SIA"] = "Singapore Airlines",
        ["FDB"] = "flydubai", ["GFA"] = "Gulf Air", ["OMA"] = "Oman Air", ["ELY"] = "El Al", ["TAP"] = "TAP", ["FIN"] = "Finnair",
        ["SAS"] = "SAS", ["BEL"] = "Brussels Airlines", ["CTN"] = "Croatia Airlines", ["ASL"] = "Air Serbia", ["BMS"] = "Blue Air",
        ["GEC"] = "Lufthansa Cargo", ["FDX"] = "FedEx", ["UPS"] = "UPS", ["CLX"] = "Cargolux", ["ABW"] = "AirBridgeCargo"
    };

    public async Task<LiveAirspaceDto> GetAirspaceAsync(string airportIata, double radiusKm, CancellationToken ct = default)
    {
        var ap = await FindAirportAsync(airportIata, ct);
        radiusKm = Math.Clamp(radiusKm, 20, 400);
        var key = $"live:air:{ap.IataCode}:{(int)radiusKm}";
        if (cache.TryGetValue(key, out LiveAirspaceDto? cached) && cached is not null) return cached;

        var lat = ap.Latitude!.Value; var lon = ap.Longitude!.Value;
        var dLat = radiusKm / 111.0;
        var dLon = radiusKm / (111.0 * Math.Max(0.2, Math.Cos(lat * Math.PI / 180)));
        var url = FormattableString.Invariant($"states/all?lamin={lat - dLat:0.####}&lomin={lon - dLon:0.####}&lamax={lat + dLat:0.####}&lomax={lon + dLon:0.####}");
        try
        {
            using var doc = await GetJsonAsync(url, ct);
            var list = new List<LiveAircraftDto>();
            if (doc.RootElement.TryGetProperty("states", out var states) && states.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in states.EnumerateArray())
                {
                    // [0]icao24 [1]callsign [2]origin_country [4]last_contact [5]lon [6]lat [7]baro_alt [8]on_ground [9]velocity m/s [10]true_track [11]vertical_rate [13]geo_alt
                    if (s.GetArrayLength() < 12 || s[5].ValueKind != JsonValueKind.Number || s[6].ValueKind != JsonValueKind.Number) continue;
                    var aLat = s[6].GetDouble(); var aLon = s[5].GetDouble();
                    var dist = GeoMath.DistanceKm(lat, lon, aLat, aLon);
                    if (dist > radiusKm) continue;
                    var callsign = s[1].ValueKind == JsonValueKind.String ? s[1].GetString()!.Trim() : null;
                    list.Add(new LiveAircraftDto
                    {
                        Icao24 = s[0].GetString() ?? "",
                        Callsign = string.IsNullOrWhiteSpace(callsign) ? null : callsign,
                        Airline = AirlineOf(callsign),
                        OriginCountry = s[2].GetString() ?? "",
                        Latitude = Math.Round(aLat, 4), Longitude = Math.Round(aLon, 4),
                        AltitudeM = Num(s, 13) ?? Num(s, 7),
                        SpeedKmh = Num(s, 9) is { } v ? Math.Round(v * 3.6) : null,
                        Heading = Num(s, 10),
                        VerticalRate = Num(s, 11),
                        OnGround = s[8].ValueKind == JsonValueKind.True,
                        DistanceKm = Math.Round(dist, 1),
                        LastContactUtc = s[4].ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(s[4].GetInt64()).UtcDateTime : null
                    });
                }
            }
            var result = new LiveAirspaceDto
            {
                AirportIata = ap.IataCode, AirportIcao = ap.IcaoCode, RadiusKm = radiusKm, FetchedAtUtc = DateTime.UtcNow,
                Aircraft = list.OrderBy(a => a.DistanceKm).ToList()
            };
            cache.Set(key, result, TimeSpan.FromSeconds(60));
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("OpenSky hava sahası verisi alınamadı: {Message}", ex.Message);
            var fail = new LiveAirspaceDto
            {
                AirportIata = ap.IataCode, AirportIcao = ap.IcaoCode, RadiusKm = radiusKm, FetchedAtUtc = DateTime.UtcNow, Available = false,
                Message = "Canlı uçuş verisi şu anda alınamıyor (OpenSky Network'e ulaşılamadı veya günlük kota doldu)."
            };
            cache.Set(key, fail, TimeSpan.FromSeconds(30));
            return fail;
        }
    }

    public async Task<LiveBoardDto> GetBoardAsync(string airportIata, CancellationToken ct = default)
    {
        var ap = await FindAirportAsync(airportIata, ct);
        if (string.IsNullOrWhiteSpace(ap.IcaoCode)) throw new BusinessRuleException($"{ap.IataCode} için ICAO kodu yok; gerçek uçuş listesi alınamaz.");
        var key = $"live:board:{ap.IataCode}";
        if (cache.TryGetValue(key, out LiveBoardDto? cached) && cached is not null) return cached;

        // OpenSky uçuş kayıtları gece toplu işlenir: dünün 00:00–24:00 (UTC) aralığı istenir
        var end = DateTime.UtcNow.Date;
        var begin = end.AddDays(-1);
        long B(DateTime d) => new DateTimeOffset(d, TimeSpan.Zero).ToUnixTimeSeconds();
        var icao = ap.IcaoCode.Trim();
        try
        {
            var dep = await GetFlightsAsync($"flights/departure?airport={icao}&begin={B(begin)}&end={B(end)}", ct);
            var arr = await GetFlightsAsync($"flights/arrival?airport={icao}&begin={B(begin)}&end={B(end)}", ct);
            var icaos = dep.Concat(arr).SelectMany(f => new[] { f.From, f.To }).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToArray();
            var map = await db.Airports.AsNoTracking().Where(a => a.IcaoCode != null && icaos.Contains(a.IcaoCode))
                .Select(a => new { a.IcaoCode, a.IataCode, a.City }).ToListAsync(ct);
            var byIcao = map.GroupBy(a => a.IcaoCode!.Trim()).ToDictionary(g => g.Key, g => g.First());

            LiveFlightDto Map(RawFlight f) => new()
            {
                Icao24 = f.Icao24, Callsign = f.Callsign, Airline = AirlineOf(f.Callsign),
                FromIcao = f.From, FromIata = f.From is not null && byIcao.TryGetValue(f.From, out var a) ? a.IataCode : null,
                FromCity = f.From is not null && byIcao.TryGetValue(f.From, out var a2) ? a2.City : null,
                ToIcao = f.To, ToIata = f.To is not null && byIcao.TryGetValue(f.To, out var b) ? b.IataCode : null,
                ToCity = f.To is not null && byIcao.TryGetValue(f.To, out var b2) ? b2.City : null,
                FirstSeenUtc = f.FirstSeen, LastSeenUtc = f.LastSeen
            };
            var result = new LiveBoardDto
            {
                AirportIata = ap.IataCode, AirportIcao = icao, FromUtc = begin, ToUtc = end,
                Departures = dep.OrderByDescending(f => f.FirstSeen).Select(Map).ToList(),
                Arrivals = arr.OrderByDescending(f => f.LastSeen).Select(Map).ToList()
            };
            cache.Set(key, result, TimeSpan.FromMinutes(30));
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("OpenSky uçuş listesi alınamadı: {Message}", ex.Message);
            var fail = new LiveBoardDto
            {
                AirportIata = ap.IataCode, AirportIcao = icao, FromUtc = begin, ToUtc = end, Available = false,
                Message = string.IsNullOrWhiteSpace(configuration["OpenSky:ClientId"])
                    ? "Gerçek uçuş listesi için ücretsiz OpenSky hesabı gerekir (appsettings: OpenSky:ClientId / ClientSecret). Canlı hava sahası hesapsız çalışır."
                    : "Gerçek uçuş listesi şu anda alınamıyor (OpenSky Network'e ulaşılamadı veya günlük kota doldu)."
            };
            cache.Set(key, fail, TimeSpan.FromMinutes(2));
            return fail;
        }
    }

    // ------------------------------------------------------------------

    private sealed record RawFlight(string Icao24, string? Callsign, string? From, string? To, DateTime FirstSeen, DateTime LastSeen);

    private async Task<List<RawFlight>> GetFlightsAsync(string url, CancellationToken ct)
    {
        using var res = await SendAsync(url, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return [];   // OpenSky: o aralıkta uçuş yok
        res.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var list = new List<RawFlight>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
        foreach (var f in doc.RootElement.EnumerateArray())
        {
            string? S(string n) => f.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()?.Trim() : null;
            DateTime T(string n) => f.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(p.GetInt64()).UtcDateTime : default;
            list.Add(new RawFlight(S("icao24") ?? "", NullIfEmpty(S("callsign")), S("estDepartureAirport"), S("estArrivalAirport"), T("firstSeen"), T("lastSeen")));
        }
        return list;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        using var res = await SendAsync(url, ct);
        res.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    /// <summary>
    /// İstek gönderir. appsettings'te "OpenSky:ClientId / ClientSecret" (ücretsiz OpenSky hesabı → API Client) varsa
    /// OAuth2 client-credentials belirteci alınır ve eklenir; böylece uçuş listesi uç noktaları ve daha yüksek kota açılır.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(string url, CancellationToken ct)
    {
        var client = httpFactory.CreateClient(HttpClientName);
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        var token = await GetTokenAsync(client, ct);
        if (token is not null) req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(req, ct);
    }

    private async Task<string?> GetTokenAsync(HttpClient client, CancellationToken ct)
    {
        var id = configuration["OpenSky:ClientId"]; var secret = configuration["OpenSky:ClientSecret"];
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret)) return null;
        if (cache.TryGetValue("opensky:token", out string? token) && token is not null) return token;
        using var res = await client.PostAsync(TokenUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials", ["client_id"] = id, ["client_secret"] = secret
        }), ct);
        if (!res.IsSuccessStatusCode) { logger.LogWarning("OpenSky belirteci alınamadı: {Status}", res.StatusCode); return null; }
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        token = doc.RootElement.GetProperty("access_token").GetString();
        var life = doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var sec) ? sec : 1800;
        if (token is not null) cache.Set("opensky:token", token, TimeSpan.FromSeconds(Math.Max(60, life - 60)));
        return token;
    }

    private async Task<Core.Entities.Airport> FindAirportAsync(string iata, CancellationToken ct)
    {
        var code = (iata ?? "").Trim().ToUpperInvariant();
        var ap = await db.Airports.AsNoTracking().FirstOrDefaultAsync(a => a.IataCode == code, ct) ?? throw new NotFoundException("Havalimanı", code);
        if (ap.Latitude is null || ap.Longitude is null) throw new BusinessRuleException($"{code} için koordinat bilgisi yok.");
        return ap;
    }

    private static double? Num(JsonElement arr, int i) => arr.GetArrayLength() > i && arr[i].ValueKind == JsonValueKind.Number ? Math.Round(arr[i].GetDouble(), 1) : null;
    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
    private static string? AirlineOf(string? callsign) =>
        callsign is { Length: >= 3 } && Airlines.TryGetValue(callsign[..3].ToUpperInvariant(), out var name) ? name : null;
}
