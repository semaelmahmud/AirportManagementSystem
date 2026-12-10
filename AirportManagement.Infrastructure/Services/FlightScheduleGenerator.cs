using AirportManagement.Application.Common;
using AirportManagement.Core.Constants;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Services;

/// <summary>
/// UÇUŞ TARİFESİ ÜRETİCİSİ
/// Ev havalimanından (IST) dünyanın 140'a yakın gerçek noktasına haftalık sefer programı oluşturur.
/// - Havayolu: gerçek havayolları (THY, Pegasus, AJet, SunExpress, Lufthansa, Emirates...). Her hattın bir ana
///   havayolu, büyük hatlarda ikinci bir havayolu (örn. IST-FRA: THY + Lufthansa) vardır.
/// - Süre: iki havalimanının gerçek koordinatlarından (büyük daire mesafesi) hesaplanır
/// - Fiyat: 2026 piyasa seviyelerine göre ayarlanmış mesafe tablosu (TRY). Örn. IST-ESB THY ≈ 3.000 ₺,
///   Pegasus/AJet ≈ 1.500 ₺; IST-CDG THY ≈ 11.000 ₺; IST-JFK THY ≈ 32.000 ₺. Cuma/Pazar pahalı, Salı/Çarşamba ucuz.
/// - Uçak: her havayolunun kendi filosu ve tescil öneki (THY TC-J.., Lufthansa D-AI.., Emirates A6-E..)
/// - Kapı: yalnızca önümüzdeki 3 günün kalkışlarına atanır
/// İdempotenttir: aynı gün aynı sefer numarası varsa yenisi eklenmez. Her açılışta ve 12 saatte bir çalışır.
/// Not: Havayolu adları gerçektir; tarife ve fiyatlar örnek veridir (resmî tarife değildir).
/// </summary>
public class FlightScheduleGenerator(AirportDbContext db, ILogger<FlightScheduleGenerator> logger)
{
    public const string Home = "IST";
    public const int DaysAhead = 14;

    /// <summary>(IATA, haftalık sefer sayısı, ana havayolu, ikinci havayolu)</summary>
    private static readonly (string Iata, int Weekly, string Carrier, string? Partner)[] Network =
    [
        // Yurt içi (THY + düşük maliyetli havayolları)
        ("ESB", 7, "TK", "VF"), ("ADB", 7, "TK", "PC"), ("AYT", 7, "TK", "XQ"), ("TZX", 7, "TK", "VF"), ("DLM", 5, "TK", "PC"),
        ("BJV", 5, "TK", "VF"), ("GZT", 5, "TK", "PC"), ("ASR", 4, "TK", null), ("DIY", 5, "TK", "VF"), ("ERZ", 4, "TK", null),
        ("VAN", 4, "TK", "PC"), ("SZF", 4, "TK", null), ("KYA", 4, "TK", null), ("ADA", 5, "TK", "PC"), ("ECN", 7, "TK", "VF"),
        // Avrupa
        ("CDG", 7, "TK", "AF"), ("LHR", 7, "TK", "BA"), ("FRA", 7, "TK", "LH"), ("FCO", 7, "TK", "AZ"), ("MAD", 7, "TK", "IB"),
        ("AMS", 7, "TK", "KL"), ("MUC", 7, "TK", "LH"), ("BER", 7, "TK", "PC"), ("VIE", 7, "TK", "OS"), ("ZRH", 7, "TK", "LX"),
        ("BCN", 7, "TK", "PC"), ("ATH", 7, "TK", null), ("BRU", 5, "TK", null), ("CPH", 5, "TK", null), ("ARN", 5, "TK", null),
        ("OSL", 4, "TK", null), ("HEL", 4, "TK", null), ("DUB", 4, "TK", null), ("LIS", 5, "TK", null), ("MXP", 7, "TK", "PC"),
        ("VCE", 4, "TK", null), ("NAP", 3, "TK", null), ("NCE", 3, "TK", null), ("LYS", 3, "TK", null), ("GVA", 5, "TK", null),
        ("DUS", 7, "TK", "XQ"), ("HAM", 5, "TK", "XQ"), ("STR", 5, "TK", "XQ"), ("CGN", 5, "TK", "PC"), ("WAW", 7, "TK", null),
        ("PRG", 5, "TK", null), ("BUD", 5, "TK", null), ("OTP", 7, "TK", null), ("SOF", 7, "TK", null), ("BEG", 5, "TK", null),
        ("ZAG", 3, "TK", null), ("TIA", 4, "TK", null), ("SKP", 4, "TK", null), ("SJJ", 4, "TK", "VF"), ("KIV", 4, "TK", null),
        ("RIX", 3, "TK", null), ("VNO", 3, "TK", null), ("MAN", 4, "TK", null), ("EDI", 3, "TK", null), ("SVO", 7, "TK", "SU"),
        ("LED", 5, "TK", "SU"), ("KBP", 4, "TK", null),
        // Kafkasya ve Orta Asya
        ("GYD", 7, "TK", "J2"), ("TBS", 7, "TK", "PC"), ("EVN", 4, "TK", null), ("ALA", 5, "TK", "KC"), ("NQZ", 4, "TK", "KC"),
        ("TAS", 5, "TK", "HY"), ("FRU", 3, "TK", null), ("ASB", 3, "TK", null),
        // Orta Doğu ve Afrika
        ("DXB", 7, "TK", "EK"), ("DOH", 7, "TK", "QR"), ("AUH", 5, "TK", null), ("RUH", 7, "TK", "SV"), ("JED", 7, "TK", "SV"),
        ("KWI", 5, "TK", null), ("BAH", 4, "TK", null), ("MCT", 4, "TK", null), ("AMM", 5, "TK", null), ("BEY", 5, "TK", "PC"),
        ("TLV", 4, "TK", null), ("BGW", 4, "TK", null), ("EBL", 4, "TK", "PC"), ("IKA", 5, "TK", null), ("CAI", 7, "TK", "MS"),
        ("TUN", 4, "TK", null), ("ALG", 4, "TK", null), ("CMN", 5, "TK", null), ("ADD", 4, "TK", "ET"), ("NBO", 4, "TK", null),
        ("LOS", 3, "TK", null), ("JNB", 4, "TK", null), ("CPT", 3, "TK", null), ("DAR", 3, "TK", null),
        // Asya ve Okyanusya
        ("DEL", 7, "TK", null), ("BOM", 5, "TK", null), ("KHI", 4, "TK", null), ("ISB", 4, "TK", null), ("DAC", 3, "TK", null),
        ("CMB", 3, "TK", null), ("MLE", 4, "TK", null), ("BKK", 7, "TK", null), ("SIN", 7, "TK", "SQ"), ("KUL", 5, "TK", null),
        ("CGK", 4, "TK", null), ("MNL", 3, "TK", null), ("HKG", 5, "TK", null), ("PEK", 5, "TK", null), ("PVG", 5, "TK", null),
        ("CAN", 3, "TK", null), ("ICN", 7, "TK", "KE"), ("HND", 7, "TK", null), ("NRT", 3, "TK", null), ("KIX", 3, "TK", null),
        ("TPE", 3, "TK", null), ("SYD", 3, "TK", null), ("MEL", 3, "TK", null),
        // Amerika
        ("JFK", 7, "TK", null), ("EWR", 4, "TK", null), ("IAD", 5, "TK", null), ("BOS", 4, "TK", null), ("ORD", 5, "TK", null),
        ("ATL", 4, "TK", null), ("MIA", 5, "TK", null), ("LAX", 5, "TK", null), ("SFO", 4, "TK", null), ("IAH", 4, "TK", null),
        ("DFW", 3, "TK", null), ("SEA", 3, "TK", null), ("YYZ", 5, "TK", "AC"), ("YUL", 4, "TK", "AC"), ("MEX", 4, "TK", null),
        ("CUN", 3, "TK", null), ("BOG", 3, "TK", null), ("GRU", 4, "TK", null), ("EZE", 3, "TK", null), ("SCL", 3, "TK", null),
        ("LIM", 3, "TK", null)
    ];

    /// <summary>
    /// Tarifeyi oluşturur. daysBack &gt; 0 ise geçmiş günler de üretilir (yalnızca ilk kurulumda, demo verisi için):
    /// geçmiş seferlerin durumu saate göre İndi / Kalktı / Biniş olarak ayarlanır.
    /// </summary>
    public async Task<int> EnsureScheduleAsync(CancellationToken ct = default, int daysBack = 0)
    {
        var codes = Network.Select(n => n.Iata).Append(Home).ToArray();
        var airports = await db.Airports.Where(a => codes.Contains(a.IataCode)).ToDictionaryAsync(a => a.IataCode.Trim(), ct);
        if (!airports.TryGetValue(Home, out var home) || home.Latitude is null)
        {
            logger.LogWarning("Tarife üretilemedi: {Home} koordinatları yok (havalimanı verisi yüklenmemiş).", Home);
            return 0;
        }

        var now = DateTime.Now;
        var today = DateTime.Today;
        var from = today.AddDays(-daysBack);
        var until = today.AddDays(DaysAhead + 1);
        var existing = (await db.Flights.IgnoreQueryFilters()
                .Where(f => f.ScheduledDeparture >= from && f.ScheduledDeparture < until)
                .Select(f => new { f.FlightNumber, f.ScheduledDeparture, f.AircraftId, f.ScheduledArrival, f.GateId })
                .ToListAsync(ct));
        // İdempotentlik: aynı sefer numarası aynı gün ikinci kez eklenmez
        var numberDays = existing.Select(f => (f.FlightNumber.Trim(), f.ScheduledDeparture.Date)).ToHashSet();

        // Uçak ve kapı müsaitliği
        var fleet = await db.Aircrafts.Where(a => a.MaintenanceStatus == MaintenanceStatus.Operational).ToListAsync(ct);
        var busy = existing.GroupBy(f => f.AircraftId).ToDictionary(g => g.Key, g => g.Select(f => (f.ScheduledDeparture, f.ScheduledArrival)).ToList());
        var gates = await db.Gates.Include(g => g.Terminal).Where(g => g.Status != GateStatus.Maintenance).ToListAsync(ct);
        var gateBusy = existing.Where(f => f.GateId != null).GroupBy(f => f.GateId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ScheduledDeparture).ToList());

        var created = new List<Flight>();
        var registrations = (await db.Aircrafts.IgnoreQueryFilters().Select(a => a.RegistrationNumber).ToListAsync(ct)).ToHashSet();
        var routeNo = new Dictionary<string, int>();   // havayolu başına hat sayacı → sefer numarası

        for (var i = 0; i < Network.Length; i++)
        {
            var (iata, weekly, carrierCode, partnerCode) = Network[i];
            if (!airports.TryGetValue(iata, out var dest) || dest.Latitude is null) continue;
            var km = GeoMath.DistanceKm(home.Latitude!.Value, home.Longitude!.Value, dest.Latitude.Value, dest.Longitude!.Value);
            var minutes = GeoMath.EstimatedBlockMinutes(km);
            var longHaul = km > 3200;
            var domestic = dest.CountryCode == "TR";
            var rnd = new Random(HashCode.Combine(iata.GetHashCode(StringComparison.Ordinal), 2026) & 0x7fffffff);
            // Haftalık sefer günleri ve sabit kalkış saati (gerçek tarifeler gibi her hafta aynı)
            var days = Enumerable.Range(0, 7).OrderBy(_ => rnd.Next()).Take(weekly).ToHashSet();
            var depMinute = longHaul ? new[] { 60 * 1 + 35, 60 * 2 + 10, 60 * 13 + 40, 60 * 17 + 5, 60 * 22 + 30 }[rnd.Next(5)]
                                     : 6 * 60 + rnd.Next(0, 34) * 30 + 5 * rnd.Next(0, 6);
            var second = depMinute + 9 * 60 > 22 * 60 + 30 ? depMinute - 8 * 60 : depMinute + 9 * 60;
            if (second < 6 * 60) second = depMinute + 5 * 60;

            // Rotasyonlar: ana havayolu + (varsa) ikinci havayolu; günlük kısa/orta hatlarda THY'nin ikinci seferi
            var rotations = new List<(int Minute, Carrier Carrier, string Out, string Ret, bool Daily)>();
            var main = Airlines.Get(carrierCode);
            rotations.Add((depMinute, main, Number(main, 0), Number(main, 1), false));
            if (partnerCode is not null)
            {
                var partner = Airlines.Get(partnerCode);
                // Yabancı havayolu kendi ülkesinden gelir: IST kalkışı öğleden sonra (dönüş ayağı)
                rotations.Add((second, partner, Number(partner, 0), Number(partner, 1), true));
            }
            else if (weekly == 7 && !longHaul)
                rotations.Add((second, main, Number(main, 400), Number(main, 401), false));

            string Number(Carrier c, int offset)
            {
                if (offset is 0) routeNo[c.Code] = routeNo.GetValueOrDefault(c.Code) + 1;
                var n = c.NumberBase + (routeNo[c.Code] - 1) * 2 + offset;
                return $"{c.Code} {n}";
            }

            var baseFare = BaseFare(km, domestic);
            foreach (var (rotMinute, carrier, rotOut, rotRet, partnerDaily) in rotations)
            {
                // İkinci havayolu haftada en fazla 5 gün uçar (gerçek tarifelerdeki gibi farklı günler)
                var rotDays = partnerDaily ? Enumerable.Range(0, 7).OrderBy(_ => rnd.Next()).Take(Math.Min(weekly, 5)).ToHashSet() : days;
                var fare = Fare(baseFare, carrier, domestic, rnd);
                for (var d = -daysBack; d <= DaysAhead; d++)
                {
                    var date = today.AddDays(d);
                    if (!rotDays.Contains((int)date.DayOfWeek)) continue;
                    var dep = date.AddMinutes(rotMinute);
                    if (daysBack == 0 && dep < now.AddHours(1)) continue;
                    if (numberDays.Contains((rotOut, date))) continue;

                    var arr = dep.AddMinutes(minutes);
                    var retDep = arr.AddMinutes(longHaul ? 120 : 70);
                    var retArr = retDep.AddMinutes(minutes + (longHaul ? 25 : 10));   // dönüşte rüzgâr payı
                    var aircraft = PickAircraft(fleet, busy, carrier, longHaul, dep, retArr, registrations);
                    var gate = dep > now.AddHours(-12) && dep < now.AddDays(3) ? PickGate(gates, gateBusy, domestic, dep) : null;
                    var price = DayPrice(fare, date, d);

                    created.Add(Make(rotOut, carrier, home, dest, dep, arr, aircraft, gate, price, d, now));
                    created.Add(Make(rotRet, carrier, dest, home, retDep, retArr, aircraft, null, price, d, now));
                    numberDays.Add((rotOut, date));
                }
            }
        }

        if (created.Count == 0) return 0;
        db.Flights.AddRange(created);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Tarife güncellendi: {Count} yeni sefer ({Days} gün ileri).", created.Count, DaysAhead);
        return created.Count;
    }

    private Flight Make(string no, Carrier carrier, Airport from, Airport to, DateTime dep, DateTime arr,
        Aircraft aircraft, Gate? gate, decimal price, int dayOffset, DateTime now)
    {
        var status = now > arr ? FlightStatus.Arrived
                   : now > dep ? FlightStatus.Departed
                   : now > dep.AddMinutes(-40) ? FlightStatus.Boarding
                   : dayOffset > 6 ? FlightStatus.Planned : FlightStatus.Scheduled;
        var jitter = (HashCode.Combine(no, dep.Date) & 0x7fffffff) % 18;
        return new Flight
        {
            FlightNumber = no,
            Airline = carrier.Name,
            DepartureAirportId = from.Id,
            ArrivalAirportId = to.Id,
            ScheduledDeparture = dep,
            ScheduledArrival = arr,
            ActualDeparture = status is FlightStatus.Departed or FlightStatus.Arrived ? dep.AddMinutes(jitter) : null,
            ActualArrival = status == FlightStatus.Arrived ? arr.AddMinutes(jitter - 8) : null,
            Aircraft = aircraft,
            Gate = gate,
            Status = status,
            BasePrice = price
        };
    }

    /// <summary>
    /// THY ekonomi sınıfı tek yön taban ücreti (TRY, vergiler dahil yaklaşık). 2026 piyasa fiyatlarına göre ayarlandı:
    /// yurt içi 350 km ≈ 3.000 ₺ · Avrupa 2.250 km ≈ 11.000 ₺ · New York 8.050 km ≈ 32.000 ₺.
    /// </summary>
    public static decimal BaseFare(double km, bool domestic) => (decimal)(domestic
        ? 2200 + 2.2 * km
        : km < 4000 ? 3000 + 3.6 * km : 7000 + 3.1 * km);

    /// <summary>
    /// Havayoluna göre ücret: düşük maliyetliler yurt içinde THY'nin ~%52'si (≈1.500 ₺), yurt dışında ~%42'si;
    /// tam hizmet havayolları kendi oranlarıyla. Hat başına ±%15 oynama.
    /// </summary>
    public static decimal Fare(decimal baseFare, Carrier carrier, bool domestic, Random rnd)
    {
        var factor = carrier.LowCost ? (domestic ? 0.52m : 0.42m) : carrier.FareFactor;
        return baseFare * factor * (0.9m + (decimal)rnd.NextDouble() * 0.3m);
    }

    /// <summary>Gün etkisi: Cuma/Pazar +%15, Salı/Çarşamba -%7, son 3 gün +%10. Fiyat tam TL'ye yuvarlanır.</summary>
    public static decimal DayPrice(decimal fare, DateTime date, int daysToDeparture)
    {
        var f = date.DayOfWeek switch
        {
            DayOfWeek.Friday or DayOfWeek.Sunday => 1.15m,
            DayOfWeek.Tuesday or DayOfWeek.Wednesday => 0.93m,
            _ => 1m
        };
        if (daysToDeparture is >= 0 and < 3) f *= 1.10m;
        return Math.Round(fare * f);
    }

    /// <summary>Havayolunun kendi filosundan, o saatlerde boş bir uçak seçer; yoksa filoya yeni uçak ekler.</summary>
    private Aircraft PickAircraft(List<Aircraft> fleet, Dictionary<int, List<(DateTime Dep, DateTime Arr)>> busy,
        Carrier carrier, bool longHaul, DateTime from, DateTime to, HashSet<string> registrations)
    {
        var type = (longHaul ? carrier.Wide ?? carrier.Narrow : carrier.Narrow ?? carrier.Wide)!;
        bool Free(Aircraft a) => !busy.TryGetValue(a.Id, out var l) || l.All(x => x.Arr.AddMinutes(60) <= from || x.Dep >= to.AddMinutes(60));
        var pool = fleet.Where(a => a.Airline == carrier.Code && a.Model == type.Model);
        var aircraft = pool.FirstOrDefault(a => a.Id != 0 && Free(a)) ?? pool.FirstOrDefault(a => a.Id == 0 && FreeNew(a));
        if (aircraft is null)
        {
            aircraft = new Aircraft
            {
                Airline = carrier.Code,
                RegistrationNumber = NextRegistration(carrier.RegPrefix, registrations),
                Manufacturer = type.Manufacturer, Model = type.Model,
                EconomySeats = type.Economy, BusinessSeats = type.Business, FirstClassSeats = 0,
                Capacity = type.Economy + type.Business, SeatsPerRow = type.SeatsPerRow,
                ManufactureYear = 2016 + registrations.Count % 9,
                LastMaintenanceDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-(registrations.Count * 7 % 120) - 5)),
                NextMaintenanceDate = DateOnly.FromDateTime(DateTime.Today.AddDays(registrations.Count * 11 % 150 + 20))
            };
            fleet.Add(aircraft);
            db.Aircrafts.Add(aircraft);
            _newBusy[aircraft] = [];
        }
        if (aircraft.Id != 0) { if (!busy.TryGetValue(aircraft.Id, out var l)) busy[aircraft.Id] = l = []; l.Add((from, to)); }
        else _newBusy[aircraft].Add((from, to));
        return aircraft;

        bool FreeNew(Aircraft a) => _newBusy.TryGetValue(a, out var l) && l.All(x => x.Arr.AddMinutes(60) <= from || x.Dep >= to.AddMinutes(60));
    }
    private readonly Dictionary<Aircraft, List<(DateTime Dep, DateTime Arr)>> _newBusy = new(ReferenceEqualityComparer.Instance);

    /// <summary>Tescil öneki + iki harf (örn. TC-J + NC = TC-JNC, D-AI + NA = D-AINA). Kullanılmış tesciller atlanır.</summary>
    public static string NextRegistration(string prefix, HashSet<string> used)
    {
        const string letters = "ABCDEFGHJKLMNOPRSTUVWXYZ";
        for (var n = 0; n < letters.Length * letters.Length; n++)
        {
            var reg = prefix + letters[n / letters.Length] + letters[n % letters.Length];
            if (used.Add(reg)) return reg;
        }
        throw new InvalidOperationException($"{prefix} için boş tescil kalmadı.");
    }

    private static Gate? PickGate(List<Gate> gates, Dictionary<int, List<DateTime>> busy, bool domestic, DateTime dep)
    {
        foreach (var g in gates.Where(g => g.Terminal.IsInternational != domestic))
        {
            if (!busy.TryGetValue(g.Id, out var l)) busy[g.Id] = l = [];
            if (l.All(t => Math.Abs((t - dep).TotalMinutes) >= 75)) { l.Add(dep); return g; }
        }
        return null;
    }
}

/// <summary>Tarifeyi 12 saatte bir ileri tarihe uzatan arka plan servisi.</summary>
public class FlightScheduleBackgroundService(IServiceScopeFactory scopes, ILogger<FlightScheduleBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<FlightScheduleGenerator>().EnsureScheduleAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Tarife güncellenemedi.");
            }
        }
    }
}
