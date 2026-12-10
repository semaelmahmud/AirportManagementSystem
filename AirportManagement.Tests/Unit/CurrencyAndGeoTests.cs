using AirportManagement.Application.Common;
using AirportManagement.Infrastructure.Data.Seed;
using AirportManagement.Infrastructure.Services;

namespace AirportManagement.Tests.Unit;

/// <summary>Para birimi çevirisi, mesafe hesabı, CSV okuyucu ve TCMB XML çözümleyici testleri.</summary>
public class CurrencyAndGeoTests
{
    private static readonly Dictionary<string, decimal> Rates = new()
    {
        ["USD"] = 50.8999m, ["EUR"] = 54.9838m, ["JPY"] = 0.316879m
    };

    [Fact]
    public void Convert_TryToEur_UsesSellingRate()
    {
        var eur = CurrencyMath.Convert(5498.38m, "TRY", "EUR", Rates);
        Assert.Equal(100m, Math.Round(eur, 2));
    }

    [Fact]
    public void Convert_UsdToEur_UsesCrossRateViaTry()
    {
        var eur = CurrencyMath.Convert(100m, "usd", "eur", Rates);
        Assert.Equal(Math.Round(100m * 50.8999m / 54.9838m, 4), Math.Round(eur, 4));
    }

    [Fact]
    public void Convert_SameCurrency_ReturnsSameAmount() =>
        Assert.Equal(123.45m, CurrencyMath.Convert(123.45m, "EUR", "EUR", Rates));

    [Fact]
    public void Convert_UnknownCurrency_Throws() =>
        Assert.Throws<ArgumentException>(() => CurrencyMath.Convert(1m, "TRY", "XYZ", Rates));

    [Theory]
    [InlineData("JPY", 1234.567, 1235)]
    [InlineData("EUR", 1234.567, 1234.57)]
    public void RoundFor_RespectsCurrencyDecimals(string cur, decimal value, decimal expected) =>
        Assert.Equal(expected, CurrencyMath.RoundFor(cur, value));

    [Fact]
    public void Distance_IstanbulToParis_IsAbout2200Km()
    {
        // IST (41.275, 28.752) → CDG (49.0097, 2.5479): gerçek büyük daire mesafesi ≈ 2.212 km
        var km = GeoMath.DistanceKm(41.275, 28.752, 49.0097, 2.5479);
        Assert.InRange(km, 2180, 2240);
        Assert.InRange(GeoMath.EstimatedBlockMinutes(km), 180, 210);
    }

    [Fact]
    public void Csv_HandlesQuotedCommasAndEscapedQuotes()
    {
        var csv = "iata_code,name,municipality\nIST,\"İstanbul Airport, \"\"New\"\"\",Istanbul\n";
        var rows = CsvReader.ParseWithHeader(new StringReader(csv)).ToList();
        Assert.Single(rows);
        Assert.Equal("İstanbul Airport, \"New\"", rows[0]["name"]);
        Assert.Equal("Istanbul", rows[0]["municipality"]);
    }

    [Fact]
    public void TcmbXml_IsParsedWithUnitAndDate()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <Tarih_Date Tarih="04.12.2026" Date="12/04/2026" Bulten_No="2026/229">
              <Currency CrossOrder="0" Kod="USD" CurrencyCode="USD"><Unit>1</Unit><Isim>ABD DOLARI</Isim><ForexBuying>50.8083</ForexBuying><ForexSelling>50.8999</ForexSelling></Currency>
              <Currency CrossOrder="5" Kod="JPY" CurrencyCode="JPY"><Unit>100</Unit><Isim>JAPON YENİ</Isim><ForexBuying>31.4778</ForexBuying><ForexSelling>31.6879</ForexSelling></Currency>
              <Currency CrossOrder="0" Kod="XDR" CurrencyCode="XDR"><Unit>1</Unit><Isim>ÖZEL ÇEKME HAKKI (SDR)</Isim><ForexBuying></ForexBuying><ForexSelling></ForexSelling></Currency>
            </Tarih_Date>
            """;
        var list = TcmbCurrencyService.ParseTcmbXml(xml);
        Assert.Equal(2, list.Count);                                   // XDR satış kuru boş → atlanır
        Assert.Equal(new DateOnly(2026, 12, 4), list[0].RateDate);
        var jpy = list.Single(r => r.CurrencyCode == "JPY");
        Assert.Equal(100, jpy.Unit);
        Assert.Equal(0.316879m, jpy.ForexSelling / jpy.Unit);
    }
}
