namespace AirportManagement.Core.Constants;

/// <summary>Bir uçak tipinin kabin düzeni (tarife üreticisi filo oluştururken kullanır).</summary>
public sealed record FleetType(string Manufacturer, string Model, int Economy, int Business, int SeatsPerRow);

/// <summary>
/// Gerçek havayolu bilgisi.
///  - Code: IATA havayolu kodu (TK, PC, LH...)
///  - TicketPrefix: IATA bilet kodu; e-bilet numarası bu 3 haneyle başlar (THY = 235, Pegasus = 624...)
///  - RegPrefix: uçak tescil öneki (TC = Türkiye, D = Almanya, A6 = BAE...)
///  - LowCost: düşük maliyetli havayolu (fiyat seviyesi ve business sınıfı yok)
///  - FareFactor: tam hizmet havayollarında THY'ye göre fiyat oranı
///  - NumberBase: sefer numaralarının başladığı değer
/// Not: Havayolu adları ve kodları gerçektir; tarife, sefer numarası ve fiyatlar örnek veridir.
/// </summary>
public sealed record Carrier(
    string Code, string Name, string TicketPrefix, string RegPrefix, bool LowCost, decimal FareFactor, int NumberBase,
    FleetType? Narrow, FleetType? Wide);

public static class Airlines
{
    private static readonly FleetType A321Tk = new("Airbus", "A321neo", 162, 20, 6);
    private static readonly FleetType A350Tk = new("Airbus", "A350-900", 297, 32, 9);

    public static readonly IReadOnlyList<Carrier> All =
    [
        // Türk havayolları
        new("TK", "Türk Hava Yolları", "235", "TC-J", false, 1.00m, 1000, A321Tk, A350Tk),
        new("PC", "Pegasus Hava Yolları", "624", "TC-N", true, 1.00m, 2100, new("Airbus", "A321neo", 239, 0, 6), null),
        new("VF", "AJet", "235", "TC-L", true, 1.00m, 3000, new("Boeing", "737-800", 189, 0, 6), null),
        new("XQ", "SunExpress", "564", "TC-S", true, 1.00m, 7100, new("Boeing", "737-800", 189, 0, 6), null),
        // Avrupa
        new("LH", "Lufthansa", "220", "D-AI", false, 1.06m, 1300, new("Airbus", "A320neo", 162, 18, 6), null),
        new("AF", "Air France", "057", "F-HB", false, 1.06m, 1390, new("Airbus", "A320", 156, 18, 6), null),
        new("BA", "British Airways", "125", "G-EU", false, 1.10m, 670, new("Airbus", "A320neo", 162, 18, 6), null),
        new("KL", "KLM", "074", "PH-B", false, 1.04m, 1610, new("Boeing", "737-800", 166, 20, 6), null),
        new("AZ", "ITA Airways", "055", "EI-D", false, 1.00m, 712, new("Airbus", "A320", 156, 18, 6), null),
        new("LX", "Swiss", "724", "HB-J", false, 1.12m, 1802, new("Airbus", "A320neo", 162, 18, 6), null),
        new("OS", "Austrian Airlines", "257", "OE-L", false, 1.02m, 771, new("Airbus", "A320", 156, 18, 6), null),
        new("IB", "Iberia", "075", "EC-N", false, 0.98m, 3420, new("Airbus", "A321neo", 182, 14, 6), null),
        new("SU", "Aeroflot", "555", "RA-7", false, 0.92m, 2130, new("Airbus", "A320neo", 144, 12, 6), null),
        // Kafkasya ve Orta Asya
        new("J2", "Azerbaijan Airlines", "771", "4K-A", false, 0.95m, 800, new("Airbus", "A320", 150, 12, 6), null),
        new("KC", "Air Astana", "465", "P4-K", false, 1.00m, 910, new("Airbus", "A321neo", 166, 16, 6), null),
        new("HY", "Uzbekistan Airways", "250", "UK-3", false, 0.95m, 271, new("Airbus", "A320neo", 150, 12, 6), null),
        // Orta Doğu ve Afrika
        new("EK", "Emirates", "176", "A6-E", false, 1.12m, 121, null, new("Boeing", "777-300ER", 304, 42, 10)),
        new("QR", "Qatar Airways", "157", "A7-B", false, 1.10m, 240, null, new("Boeing", "787-8", 232, 22, 9)),
        new("SV", "Saudia", "065", "HZ-A", false, 0.98m, 260, new("Airbus", "A320neo", 144, 20, 6), null),
        new("MS", "EgyptAir", "077", "SU-G", false, 0.90m, 736, new("Boeing", "737-800", 144, 16, 6), null),
        new("ET", "Ethiopian Airlines", "071", "ET-A", false, 1.00m, 676, null, new("Boeing", "787-8", 246, 24, 9)),
        // Asya ve Amerika
        new("KE", "Korean Air", "180", "HL8", false, 1.10m, 955, null, new("Boeing", "777-300ER", 291, 48, 10)),
        new("SQ", "Singapore Airlines", "618", "9V-S", false, 1.12m, 391, null, new("Airbus", "A350-900", 253, 42, 9)),
        new("AC", "Air Canada", "014", "C-FG", false, 1.08m, 892, null, new("Boeing", "787-9", 270, 30, 9)),
    ];

    private static readonly Dictionary<string, Carrier> ByCode = All.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

    public static Carrier Get(string code) => ByCode[code];

    public static Carrier? Find(string? code) => code is not null && ByCode.TryGetValue(code.Trim(), out var c) ? c : null;

    /// <summary>"TK 1821" → TK havayolu.</summary>
    public static Carrier? FromFlightNumber(string? flightNumber) =>
        Find(flightNumber?.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());

    /// <summary>Asistanın uçuş numarası tanıması için tüm havayolu kodları (regex alternatifi: "TK|PC|VF|...").</summary>
    public static string CodePattern => string.Join('|', All.Select(c => c.Code));
}
