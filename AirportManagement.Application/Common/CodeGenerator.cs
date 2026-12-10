using System.Security.Cryptography;
using AirportManagement.Core.Constants;

namespace AirportManagement.Application.Common;

/// <summary>
/// PNR, bilet numarası, bagaj takip numarası gibi kodları üretir.
/// Tahmin edilemez olması için System.Random yerine kriptografik
/// RandomNumberGenerator kullanılır. Benzersizlik servislerde veritabanından
/// kontrol edilir; ayrıca veritabanında UNIQUE indeks vardır.
/// </summary>
public static class CodeGenerator
{
    // Karıştırılabilecek karakterler (0/O, 1/I) bilerek çıkarıldı.
    private const string PnrAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string Digits = "0123456789";

    public static string Pnr() => Random(PnrAlphabet, 6);

    /// <summary>13 haneli bilet numarası: 3 haneli havayolu ön eki + 10 rakam.</summary>
    /// <summary>Gerçek e-bilet biçimi: havayolunun 3 haneli IATA kodu + 10 hane (THY: 235xxxxxxxxxx, Pegasus: 624...).</summary>
    public static string TicketNumber(string? flightNumber = null) =>
        (Airlines.FromFlightNumber(flightNumber)?.TicketPrefix ?? "235") + Random(Digits, 10);

    /// <summary>Bagaj etiketi (WorldTracer biçimi): havayolu kodu + 6 hane, örn. TK482913.</summary>
    public static string BaggageTrackingNumber(string? flightNumber = null) =>
        (Airlines.FromFlightNumber(flightNumber)?.Code ?? "TK") + Random(Digits, 6);

    public static string BoardingPassNumber(DateTime date) => $"BP{date:yyMMdd}{Random(PnrAlphabet, 6)}";

    public static string TransactionReference(DateTime date) => $"SIM-{date:yyyyMMdd}-{Random(PnrAlphabet, 6)}";

    public static string LostItemReference(DateTime date) => $"LF-{date:yyyy}-{Random(Digits, 5)}";

    private static string Random(string alphabet, int length) =>
        string.Create(length, alphabet, static (span, abc) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = abc[RandomNumberGenerator.GetInt32(abc.Length)];
        });
}
