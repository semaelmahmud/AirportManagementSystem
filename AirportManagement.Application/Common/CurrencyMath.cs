namespace AirportManagement.Application.Common;

/// <summary>
/// Para birimi çevirisi. Tüm kurlar "1 birim döviz = x TRY" biçimindedir;
/// iki döviz arası çeviri TRY üzerinden çapraz kurla yapılır.
/// </summary>
public static class CurrencyMath
{
    public const string BaseCurrency = "TRY";

    /// <param name="rateToTry">Para birimi kodu → 1 birimin TRY karşılığı (TRY = 1).</param>
    public static decimal Convert(decimal amount, string from, string to, IReadOnlyDictionary<string, decimal> rateToTry)
    {
        from = from.ToUpperInvariant();
        to = to.ToUpperInvariant();
        if (from == to) return amount;
        var fromRate = from == BaseCurrency ? 1m : rateToTry.TryGetValue(from, out var f) ? f : throw new ArgumentException($"Desteklenmeyen para birimi: {from}");
        var toRate = to == BaseCurrency ? 1m : rateToTry.TryGetValue(to, out var t) ? t : throw new ArgumentException($"Desteklenmeyen para birimi: {to}");
        if (toRate <= 0) throw new ArgumentException($"Geçersiz kur: {to}");
        return amount * fromRate / toRate;
    }

    /// <summary>Gösterim için yuvarlama: JPY/KRW gibi küsuratsız para birimlerinde 0, diğerlerinde 2 hane.</summary>
    public static decimal RoundFor(string currency, decimal value) =>
        Math.Round(value, currency.ToUpperInvariant() is "JPY" or "KRW" or "KZT" or "PKR" ? 0 : 2, MidpointRounding.AwayFromZero);
}
