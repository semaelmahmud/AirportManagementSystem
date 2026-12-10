using System.Globalization;
using System.Xml.Linq;
using AirportManagement.Application.Common;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// TCMB döviz kurları servisi.
/// 1) Önce bellekteki önbelleğe bakar (30 dk).
/// 2) Veritabanındaki en güncel kur bugüne ait değilse TCMB'den today.xml çekilir ve ExchangeRates tablosuna yazılır.
/// 3) İnternet yoksa veritabanındaki son kurlar, o da yoksa kurulumla gelen tcmb-today.xml kullanılır.
/// Böylece sistem internet kesintisinde de çalışmaya devam eder.
/// </summary>
public class TcmbCurrencyService(
    AirportDbContext db,
    IHttpClientFactory httpFactory,
    IMemoryCache cache,
    ILogger<TcmbCurrencyService> logger) : ICurrencyService
{
    public const string HttpClientName = "tcmb";
    public const string TodayUrl = "https://www.tcmb.gov.tr/kurlar/today.xml";
    private const string CacheKey = "currency:rates";
    private static DateTime _lastFetchAttemptUtc = DateTime.MinValue;
    private static readonly SemaphoreSlim FetchLock = new(1, 1);

    /// <summary>Uygulamada seçilebilen para birimleri (TCMB'nin yayımladıkları içinden).</summary>
    private static readonly string[] Supported =
        ["TRY", "USD", "EUR", "GBP", "CHF", "JPY", "KRW", "CNY", "RUB", "SAR", "AED", "QAR", "KWD", "AZN", "KZT", "CAD", "AUD", "SEK", "NOK", "DKK", "RON", "PKR"];

    public IReadOnlyList<string> SupportedCurrencies => Supported;

    public async Task<CurrencyRatesDto> GetRatesAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out CurrencyRatesDto? cached) && cached is not null) return cached;

        var latestDate = await db.ExchangeRates.AsNoTracking().MaxAsync(r => (DateOnly?)r.RateDate, ct);
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (latestDate is null || latestDate < today) await TryRefreshFromTcmbAsync(ct);

        latestDate = await db.ExchangeRates.AsNoTracking().MaxAsync(r => (DateOnly?)r.RateDate, ct);
        if (latestDate is null)
        {
            await LoadBundledFileAsync(ct);
            latestDate = await db.ExchangeRates.AsNoTracking().MaxAsync(r => (DateOnly?)r.RateDate, ct);
        }
        if (latestDate is null) throw new BusinessRuleException("Döviz kurları şu anda alınamıyor. Lütfen daha sonra tekrar deneyin.");

        var rows = await db.ExchangeRates.AsNoTracking().Where(r => r.RateDate == latestDate).ToListAsync(ct);
        var rates = new List<CurrencyRateDto>
        {
            new() { Code = "TRY", Name = "TÜRK LİRASI", Unit = 1, ForexBuying = 1, ForexSelling = 1, RateToTry = 1, RateDate = latestDate.Value, Source = "TCMB" }
        };
        rates.AddRange(rows.Where(r => Supported.Contains(r.CurrencyCode))
            .OrderBy(r => Array.IndexOf(Supported, r.CurrencyCode))
            .Select(r => new CurrencyRateDto
            {
                Code = r.CurrencyCode, Name = r.CurrencyName, Unit = r.Unit,
                ForexBuying = r.ForexBuying, ForexSelling = r.ForexSelling,
                RateToTry = Math.Round(r.ForexSelling / r.Unit, 6),
                RateDate = r.RateDate, Source = r.Source
            }));

        var result = new CurrencyRatesDto { RateDate = latestDate.Value, Source = "TCMB", Rates = rates };
        cache.Set(CacheKey, result, TimeSpan.FromMinutes(30));
        return result;
    }

    public async Task<CurrencyConversionDto> ConvertAsync(decimal amount, string from, string to, CancellationToken ct = default)
    {
        from = (from ?? "").Trim().ToUpperInvariant();
        to = (to ?? "").Trim().ToUpperInvariant();
        var rates = await GetRatesAsync(ct);
        var map = rates.Rates.ToDictionary(r => r.Code, r => r.RateToTry);
        if (!map.ContainsKey(from)) throw new BusinessRuleException($"Desteklenmeyen para birimi: {from}");
        if (!map.ContainsKey(to)) throw new BusinessRuleException($"Desteklenmeyen para birimi: {to}");

        var result = CurrencyMath.Convert(amount, from, to, map);
        return new CurrencyConversionDto
        {
            Amount = amount, From = from, To = to,
            Result = CurrencyMath.RoundFor(to, result),
            Rate = Math.Round(CurrencyMath.Convert(1, from, to, map), 6),
            RateDate = rates.RateDate
        };
    }

    // ------------------------------------------------------------------

    private async Task TryRefreshFromTcmbAsync(CancellationToken ct)
    {
        // Ağ hatasında sürekli denememek için 30 dakikada bir deneme
        if (DateTime.UtcNow - _lastFetchAttemptUtc < TimeSpan.FromMinutes(30)) return;
        await FetchLock.WaitAsync(ct);
        try
        {
            if (DateTime.UtcNow - _lastFetchAttemptUtc < TimeSpan.FromMinutes(30)) return;
            _lastFetchAttemptUtc = DateTime.UtcNow;
            var client = httpFactory.CreateClient(HttpClientName);
            var xml = await client.GetStringAsync(TodayUrl, ct);
            var saved = await SaveAsync(ParseTcmbXml(xml), ct);
            logger.LogInformation("TCMB kurları güncellendi ({Count} para birimi).", saved);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Xml.XmlException)
        {
            logger.LogWarning("TCMB kurları alınamadı, son kayıtlı kurlar kullanılacak: {Message}", ex.Message);
        }
        finally { FetchLock.Release(); }
    }

    private async Task LoadBundledFileAsync(CancellationToken ct)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "Data", "tcmb-today.xml");
        if (!File.Exists(path)) return;
        var saved = await SaveAsync(ParseTcmbXml(await File.ReadAllTextAsync(path, ct)), ct);
        logger.LogInformation("Kurulumla gelen TCMB kurları yüklendi ({Count} para birimi).", saved);
    }

    private async Task<int> SaveAsync(IReadOnlyList<ExchangeRate> parsed, CancellationToken ct)
    {
        if (parsed.Count == 0) return 0;
        var date = parsed[0].RateDate;
        var existing = await db.ExchangeRates.Where(r => r.RateDate == date).Select(r => r.CurrencyCode).ToListAsync(ct);
        var fresh = parsed.Where(p => !existing.Contains(p.CurrencyCode)).ToList();
        db.ExchangeRates.AddRange(fresh);
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
        return fresh.Count;
    }

    /// <summary>TCMB today.xml biçimini çözer. Örnek: &lt;Tarih_Date Tarih="04.12.2026"&gt;&lt;Currency CurrencyCode="USD"&gt;…</summary>
    public static IReadOnlyList<ExchangeRate> ParseTcmbXml(string xml)
    {
        var doc = XDocument.Parse(xml);
        var root = doc.Root ?? throw new System.Xml.XmlException("Boş TCMB dosyası");
        var date = DateOnly.ParseExact(root.Attribute("Tarih")?.Value ?? throw new System.Xml.XmlException("Tarih yok"),
            "dd.MM.yyyy", CultureInfo.InvariantCulture);

        static decimal? Dec(XElement e, string name) =>
            decimal.TryParse(e.Element(name)?.Value?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && d > 0 ? d : null;

        var list = new List<ExchangeRate>();
        foreach (var c in root.Elements("Currency"))
        {
            var code = c.Attribute("CurrencyCode")?.Value?.Trim().ToUpperInvariant();
            if (code is null || code.Length != 3) continue;
            var selling = Dec(c, "ForexSelling") ?? Dec(c, "BanknoteSelling");
            if (selling is null) continue;
            list.Add(new ExchangeRate
            {
                CurrencyCode = code,
                CurrencyName = (c.Element("Isim")?.Value ?? c.Element("CurrencyName")?.Value ?? code).Trim(),
                Unit = int.TryParse(c.Element("Unit")?.Value, out var u) && u > 0 ? u : 1,
                ForexBuying = Dec(c, "ForexBuying") ?? Dec(c, "BanknoteBuying") ?? selling.Value,
                ForexSelling = selling.Value,
                RateDate = date,
                Source = "TCMB"
            });
        }
        return list;
    }
}
