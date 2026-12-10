using System.Globalization;
using System.Text.RegularExpressions;
using AirportManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Data.Seed;

/// <summary>
/// GERÇEK HAVALİMANI VERİSİ
/// Kaynak: OurAirports (https://ourairports.com/data/) — kamu malı (Public Domain) veri seti.
/// Dosyalar: Data/Seed/Data/airports.csv ve countries.csv (derlemede çıktı klasörüne kopyalanır).
///
/// Alınan kayıtlar: tarifeli yolcu seferi olan (scheduled_service = yes), IATA kodu bulunan
/// büyük ve orta ölçekli havalimanları (~3.200 havalimanı, ~230 ülke).
/// Gerçek koordinatlar saklanır; mesafe ve uçuş süresi bunlardan hesaplanır.
///
/// Mevcut kayıtlar silinmez/üzerine yazılmaz: yalnızca eksik IATA kodları eklenir,
/// koordinatı boş olanların koordinatı tamamlanır. Bu yüzden her açılışta güvenle çalışabilir.
/// </summary>
public partial class AirportDataImporter(AirportDbContext db, ILogger<AirportDataImporter> logger)
{
    public const int MinimumExpected = 1000;

    /// <summary>Türkçe şehir adları (veri setinde İngilizce/yerel yazımla gelir).</summary>
    private static readonly Dictionary<string, string> TurkishCityNames = new()
    {
        ["IST"] = "İstanbul", ["SAW"] = "İstanbul", ["ADB"] = "İzmir", ["ESB"] = "Ankara", ["AYT"] = "Antalya",
        ["DLM"] = "Dalaman", ["BJV"] = "Bodrum", ["TZX"] = "Trabzon", ["GZT"] = "Gaziantep", ["ASR"] = "Kayseri",
        ["DIY"] = "Diyarbakır", ["ERZ"] = "Erzurum", ["VAN"] = "Van", ["SZF"] = "Samsun", ["KYA"] = "Konya",
        ["ADA"] = "Adana", ["COV"] = "Adana", ["MLX"] = "Malatya", ["HTY"] = "Hatay", ["EZS"] = "Elazığ",
        ["NAV"] = "Nevşehir", ["GZP"] = "Alanya", ["DNZ"] = "Denizli", ["YEI"] = "Bursa", ["GNY"] = "Şanlıurfa",
        ["VAS"] = "Sivas", ["OGU"] = "Ordu", ["RZV"] = "Rize", ["ISE"] = "Isparta", ["MQM"] = "Mardin",
        ["KSY"] = "Kars", ["BAL"] = "Batman", ["ERC"] = "Erzincan", ["AOE"] = "Eskişehir", ["CKZ"] = "Çanakkale"
    };

    /// <summary>Veri setinde ilçe/belde adıyla gelen büyük havalimanlarının hizmet verdiği şehir.</summary>
    private static readonly Dictionary<string, string> ServedCity = new()
    {
        ["NRT"] = "Tokyo", ["STN"] = "London", ["LTN"] = "London", ["LCY"] = "London", ["BVA"] = "Paris",
        ["MXP"] = "Milan", ["LIN"] = "Milan", ["BGY"] = "Milan", ["ATH"] = "Athens", ["DPS"] = "Bali",
        ["KUL"] = "Kuala Lumpur", ["MCT"] = "Muscat", ["FRA"] = "Frankfurt", ["EWR"] = "New York",
        ["LGA"] = "New York", ["IAD"] = "Washington", ["DCA"] = "Washington", ["ICN"] = "Seoul",
        ["CGK"] = "Jakarta", ["DMK"] = "Bangkok", ["DWC"] = "Dubai", ["ECN"] = "Lefkoşa"
    };

    public async Task ImportAsync(CancellationToken ct = default)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "Data");
        var airportsCsv = Path.Combine(dir, "airports.csv");
        if (!File.Exists(airportsCsv))
        {
            logger.LogWarning("Gerçek havalimanı verisi bulunamadı ({Path}). Yalnızca mevcut havalimanları kullanılacak.", airportsCsv);
            return;
        }

        var countryNames = LoadCountryNames(Path.Combine(dir, "countries.csv"));
        var existing = await db.Airports.IgnoreQueryFilters().ToDictionaryAsync(a => a.IataCode.Trim(), ct);
        if (existing.Count >= MinimumExpected && existing.Values.All(a => a.Latitude is not null)) return;

        logger.LogInformation("Gerçek havalimanı verisi içe aktarılıyor (OurAirports)...");
        var added = 0; var updated = 0;
        using var reader = new StreamReader(airportsCsv);
        foreach (var r in CsvReader.ParseWithHeader(reader))
        {
            var iata = r["iata_code"].Trim().ToUpperInvariant();
            var type = r["type"];
            if (iata.Length != 3 || !IataRegex().IsMatch(iata)) continue;
            if (r["scheduled_service"] != "yes" || (type != "large_airport" && type != "medium_airport")) continue;
            if (!double.TryParse(r["latitude_deg"], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(r["longitude_deg"], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) continue;

            var cc = r["iso_country"].Trim().ToUpperInvariant();
            if (existing.TryGetValue(iata, out var current))
            {
                if (current.Latitude is null)
                {
                    current.Latitude = Math.Round(lat, 6); current.Longitude = Math.Round(lon, 6);
                    current.CountryCode ??= cc.Length == 2 ? cc : null;
                    current.IsMajor = type == "large_airport";
                    updated++;
                }
                continue;
            }

            var icao = r["icao_code"].Trim().ToUpperInvariant();
            var airport = new Airport
            {
                IataCode = iata,
                IcaoCode = icao.Length == 4 ? icao : null,
                Name = Truncate(Regex.Replace(r["name"], @"\s+", " ").Trim(), 150),
                City = Truncate(CityFor(iata, r["municipality"], r["name"]), 100),
                Country = Truncate(CountryName(cc, countryNames), 100),
                CountryCode = cc.Length == 2 ? cc : null,
                Latitude = Math.Round(lat, 6),
                Longitude = Math.Round(lon, 6),
                IsMajor = type == "large_airport"
            };
            db.Airports.Add(airport);
            existing[iata] = airport;
            added++;
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Havalimanı içe aktarma tamamlandı: {Added} eklendi, {Updated} güncellendi.", added, updated);
    }

    private static string CityFor(string iata, string municipality, string name)
    {
        if (TurkishCityNames.TryGetValue(iata, out var tr)) return tr;
        if (ServedCity.TryGetValue(iata, out var served)) return served;
        var c = Regex.Replace(municipality ?? string.Empty, @"\s*\(.*?\)\s*", " ").Trim();
        if (c.Contains(','))
        {
            var parts = c.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            c = parts[^1].Length > 3 ? parts[^1] : parts[0];
        }
        return string.IsNullOrWhiteSpace(c) ? name : c;
    }

    /// <summary>Ülke adı: önce .NET'in yerelleştirilmiş adı (tr-TR kültüründe Türkçe), yoksa veri setindeki ad.</summary>
    private static string CountryName(string cc, IReadOnlyDictionary<string, string> fallback)
    {
        try { if (cc.Length == 2) return new RegionInfo(cc).DisplayName; } catch (ArgumentException) { }
        return fallback.TryGetValue(cc, out var n) ? n : cc;
    }

    private static Dictionary<string, string> LoadCountryNames(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return map;
        using var reader = new StreamReader(path);
        foreach (var r in CsvReader.ParseWithHeader(reader)) map[r["code"]] = r["name"];
        return map;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IataRegex();
}
