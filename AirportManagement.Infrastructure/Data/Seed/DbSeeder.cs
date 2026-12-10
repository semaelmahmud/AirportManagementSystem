using AirportManagement.Application.Common;
using AirportManagement.Core.Constants;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Infrastructure.Identity;
using AirportManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AirportManagement.Infrastructure.Data.Seed;

/// <summary>
/// Başlangıç verileri.
///  1) Roller — her ortamda (zorunlu)
///  2) Demo verisi — yalnızca "Seed:DemoData = true" ise (geliştirme ve sunum için)
///     Havalimanları, terminaller, kapılar, gerçek havayollarının filoları, personel, 120 yolcu,
///     3 gün geçmiş + 14 gün ileri uçuş tarifesi (THY, Pegasus, AJet, SunExpress, Lufthansa, Emirates...),
///     rezervasyon/bilet/ödeme, check-in, bagaj, güvenlik, kayıp eşya, değerlendirme ve öneri/şikayet.
///     Bilet no, bagaj etiketi, pasaport ve telefon numaraları gerçek biçimlerdedir; kişiler kurgusaldır.
/// Tüm uçuş saatleri "şimdiye" göre hesaplanır: sistem her gün açıldığında canlı görünür.
/// Veriler sabit tohumlu (seed) Random ile üretilir: her kurulumda aynı sonuç çıkar.
/// </summary>
public class DbSeeder(
    AirportDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<AppRole> roleManager,
    IConfiguration configuration,
    FlightScheduleGenerator schedule,
    ILogger<DbSeeder> logger)
{
    private readonly Random _rnd = new(2026);
    public const string HomeAirport = "IST";

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedRolesAsync();
        await SeedOwnerAsync();

        if (!configuration.GetValue<bool>("Seed:DemoData"))
        {
            logger.LogInformation("Demo verisi kapalı (Seed:DemoData=false). Yalnızca roller oluşturuldu.");
            return;
        }
        if (await db.Flights.AnyAsync(ct))
        {
            logger.LogInformation("Veritabanında zaten veri var; demo verisi tekrar eklenmedi.");
            return;
        }

        logger.LogInformation("Demo verisi oluşturuluyor...");
        var airports = await SeedAirportsAsync(ct);
        var gates = await SeedTerminalsAndGatesAsync(ct);
        var aircraft = await SeedAircraftAsync(ct);
        var employees = await SeedStaffAsync(ct);
        var passengers = await SeedPassengersAsync(ct);
        var flights = await SeedFlightsAsync(ct);
        await SeedBookingsAsync(flights, passengers, employees, ct);
        await SeedLostItemsAndNotificationsAsync(passengers, employees, ct);
        await SeedEngagementAsync(flights, ct);
        await SeedUsersAsync(employees, passengers, ct);
        logger.LogInformation("Demo verisi hazır.");
    }

    // ------------------------------------------------------------------ Roller
    private async Task SeedRolesAsync()
    {
        var descriptions = new Dictionary<string, string>
        {
            [Roles.Administrator] = "Sistemin tüm yetkilerine sahip yönetici",
            [Roles.AirportManager] = "Havalimanı operasyon müdürü",
            [Roles.Passenger] = "Web sitesinden kayıt olan yolcu",
            [Roles.CheckInOfficer] = "Check-in bankosu personeli",
            [Roles.BaggageOfficer] = "Bagaj hizmetleri personeli",
            [Roles.SecurityOfficer] = "Güvenlik görevlisi",
            [Roles.HRManager] = "İnsan kaynakları yöneticisi",
            [Roles.FinanceOfficer] = "Finans ve ödeme sorumlusu"
        };
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new AppRole(role, descriptions[role]));
    }

    // ------------------------------------------------------------------ Sistem sahibi
    /// <summary>
    /// Yayına alırken sistem sahibinin yönetici hesabı: Seed:Owner:Email / FullName / Password ayarlarından
    /// (yayın betiği bunları yalnızca ilk kurulumda ortam değişkeni olarak verir; sunucuda saklanmaz).
    /// Hesap zaten varsa hiçbir şey yapılmaz.
    /// </summary>
    private async Task SeedOwnerAsync()
    {
        var email = configuration["Seed:Owner:Email"]?.Trim();
        var password = configuration["Seed:Owner:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return;
        if (await userManager.FindByEmailAsync(email) is not null) return;

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FullName = configuration["Seed:Owner:FullName"]?.Trim() is { Length: > 0 } n ? n : email };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogWarning("Sahip hesabı oluşturulamadı: {Errors}", string.Join(", ", result.Errors.Select(e => e.Description)));
            return;
        }
        await userManager.AddToRoleAsync(user, Roles.Administrator);
        logger.LogInformation("Sahip hesabı oluşturuldu: {Email}", email);
    }

    // ------------------------------------------------------------------ Havalimanları
    private async Task<Dictionary<string, Airport>> SeedAirportsAsync(CancellationToken ct)
    {
        var list = new (string Iata, string Icao, string Name, string City, string Country, string Tz)[]
        {
            ("IST", "LTFM", "İstanbul Havalimanı", "İstanbul", "Türkiye", "Europe/Istanbul"),
            ("ESB", "LTAC", "Esenboğa Havalimanı", "Ankara", "Türkiye", "Europe/Istanbul"),
            ("ADB", "LTBJ", "Adnan Menderes Havalimanı", "İzmir", "Türkiye", "Europe/Istanbul"),
            ("AYT", "LTAI", "Antalya Havalimanı", "Antalya", "Türkiye", "Europe/Istanbul"),
            ("TZX", "LTCG", "Trabzon Havalimanı", "Trabzon", "Türkiye", "Europe/Istanbul"),
            ("CDG", "LFPG", "Charles de Gaulle", "Paris", "Fransa", "Europe/Paris"),
            ("LHR", "EGLL", "Heathrow", "Londra", "Birleşik Krallık", "Europe/London"),
            ("FRA", "EDDF", "Frankfurt am Main", "Frankfurt", "Almanya", "Europe/Berlin"),
            ("FCO", "LIRF", "Leonardo da Vinci–Fiumicino", "Roma", "İtalya", "Europe/Rome"),
            ("MAD", "LEMD", "Adolfo Suárez Madrid–Barajas", "Madrid", "İspanya", "Europe/Madrid"),
            ("AMS", "EHAM", "Schiphol", "Amsterdam", "Hollanda", "Europe/Amsterdam"),
            ("DXB", "OMDB", "Dubai International", "Dubai", "BAE", "Asia/Dubai"),
            ("DOH", "OTHH", "Hamad International", "Doha", "Katar", "Asia/Qatar"),
            ("HND", "RJTT", "Haneda", "Tokyo", "Japonya", "Asia/Tokyo"),
            ("JFK", "KJFK", "John F. Kennedy International", "New York", "ABD", "America/New_York")
        };
        // Gerçek havalimanı verisi (AirportDataImporter) önceden yüklendiyse kayıtlar zaten vardır:
        // bu durumda yalnızca Türkçe ad / saat dilimi bilgisi güncellenir, yeni kayıt açılmaz.
        var codes = list.Select(a => a.Iata).ToArray();
        var existing = await db.Airports.Where(a => codes.Contains(a.IataCode)).ToDictionaryAsync(a => a.IataCode.Trim(), ct);
        foreach (var a in list)
        {
            if (!existing.TryGetValue(a.Iata, out var airport))
            {
                airport = new Airport { IataCode = a.Iata };
                db.Airports.Add(airport);
                existing[a.Iata] = airport;
            }
            airport.IcaoCode = a.Icao; airport.Name = a.Name; airport.City = a.City; airport.Country = a.Country; airport.TimeZone = a.Tz;
        }
        await db.SaveChangesAsync(ct);
        return existing;
    }

    // ------------------------------------------------------------------ Terminal & kapı
    private async Task<(List<Gate> International, List<Gate> Domestic)> SeedTerminalsAndGatesAsync(CancellationToken ct)
    {
        var t1 = new Terminal { Code = "T1", Name = "Terminal 1 · Dış Hatlar", IsInternational = true };
        var t2 = new Terminal { Code = "T2", Name = "Terminal 2 · İç Hatlar", IsInternational = false };
        foreach (var prefix in new[] { "A", "B", "C" })
            for (var i = 1; i <= 10; i++)
                t1.Gates.Add(new Gate { GateNumber = $"{prefix}{i:00}", Status = GateStatus.Available });
        for (var i = 1; i <= 10; i++)
            t2.Gates.Add(new Gate { GateNumber = $"D{i:00}", Status = GateStatus.Available });

        t1.Gates.First(g => g.GateNumber == "C10").Status = GateStatus.Maintenance;
        t2.Gates.First(g => g.GateNumber == "D10").Status = GateStatus.Closed;

        db.Terminals.AddRange(t1, t2);
        await db.SaveChangesAsync(ct);
        return (t1.Gates.Where(g => g.Status == GateStatus.Available).ToList(),
                t2.Gates.Where(g => g.Status == GateStatus.Available).ToList());
    }

    // ------------------------------------------------------------------ Uçaklar
    private async Task<List<Aircraft>> SeedAircraftAsync(CancellationToken ct)
    {
        Aircraft A(string airline, string reg, string man, string model, int eco, int bus, int perRow, int year,
                   MaintenanceStatus status = MaintenanceStatus.Operational) => new()
        {
            Airline = airline, RegistrationNumber = reg, Manufacturer = man, Model = model,
            EconomySeats = eco, BusinessSeats = bus, FirstClassSeats = 0, Capacity = eco + bus,
            SeatsPerRow = perRow, ManufactureYear = year, MaintenanceStatus = status,
            LastMaintenanceDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-_rnd.Next(10, 120))),
            NextMaintenanceDate = DateOnly.FromDateTime(DateTime.Today.AddDays(_rnd.Next(30, 180)))
        };
        // Çekirdek filo; tarife üreticisi gerektikçe her havayoluna kendi tescil önekiyle yeni uçak ekler
        var fleet = new List<Aircraft>
        {
            A("TK", "TC-LSA", "Airbus", "A321neo", 162, 20, 6, 2021),
            A("TK", "TC-LSB", "Airbus", "A321neo", 162, 20, 6, 2022),
            A("TK", "TC-LSC", "Airbus", "A321neo", 162, 20, 6, 2023),
            A("TK", "TC-LGA", "Airbus", "A350-900", 297, 32, 9, 2021),
            A("TK", "TC-LGB", "Airbus", "A350-900", 297, 32, 9, 2022),
            A("TK", "TC-JJA", "Boeing", "777-300ER", 300, 49, 10, 2014, MaintenanceStatus.InMaintenance),
            A("PC", "TC-RBA", "Airbus", "A321neo", 239, 0, 6, 2022),
            A("VF", "TC-LJA", "Boeing", "737-800", 189, 0, 6, 2018),
            A("XQ", "TC-SOA", "Boeing", "737-800", 189, 0, 6, 2019)
        };
        db.Aircrafts.AddRange(fleet);
        await db.SaveChangesAsync(ct);
        return fleet;
    }

    // ------------------------------------------------------------------ Personel
    private async Task<List<Employee>> SeedStaffAsync(CancellationToken ct)
    {
        var departments = new[]
        {
            new Department { Name = "Yönetim", Description = "Havalimanı üst yönetimi" },
            new Department { Name = "Operasyon", Description = "Uçuş ve terminal operasyonları" },
            new Department { Name = "Yer Hizmetleri", Description = "Check-in ve yolcu hizmetleri" },
            new Department { Name = "Bagaj Hizmetleri", Description = "Bagaj kabul, yükleme ve teslim" },
            new Department { Name = "Güvenlik", Description = "Yolcu ve bagaj güvenlik kontrolleri" },
            new Department { Name = "İnsan Kaynakları", Description = "Personel ve vardiya yönetimi" },
            new Department { Name = "Finans", Description = "Ödeme, iade ve gelir yönetimi" },
            new Department { Name = "Bilgi Teknolojileri", Description = "Sistem ve altyapı" }
        };
        db.Departments.AddRange(departments);

        var shifts = new[]
        {
            new Shift { Name = "Sabah", StartTime = new TimeOnly(6, 0), EndTime = new TimeOnly(14, 0) },
            new Shift { Name = "Akşam", StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(22, 0) },
            new Shift { Name = "Gece", StartTime = new TimeOnly(22, 0), EndTime = new TimeOnly(6, 0) }
        };
        db.Shifts.AddRange(shifts);
        await db.SaveChangesAsync(ct);

        Department D(string name) => departments.First(d => d.Name == name);
        var staff = new (string First, string Last, string Email, string Position, string Dept, decimal Salary)[]
        {
            ("Sema", "Elmahmud", "admin@airport.local", "Sistem Yöneticisi", "Bilgi Teknolojileri", 98000),
            ("Mehmet", "Aydın", "manager@airport.local", "Operasyon Müdürü", "Yönetim", 125000),
            ("Ayşe", "Kaya", "checkin@airport.local", "Check-in Şefi", "Yer Hizmetleri", 52000),
            ("Burak", "Şahin", "baggage@airport.local", "Bagaj Sorumlusu", "Bagaj Hizmetleri", 48000),
            ("Elif", "Demir", "security@airport.local", "Güvenlik Amiri", "Güvenlik", 56000),
            ("Can", "Öztürk", "hr@airport.local", "İK Müdürü", "İnsan Kaynakları", 87000),
            ("Zeynep", "Arslan", "finance@airport.local", "Finans Uzmanı", "Finans", 74000),
            ("Emre", "Koç", "e.koc@airport.local", "Check-in Memuru", "Yer Hizmetleri", 41000),
            ("Selin", "Yıldız", "s.yildiz@airport.local", "Check-in Memuru", "Yer Hizmetleri", 41000),
            ("Murat", "Çelik", "m.celik@airport.local", "Bagaj Operatörü", "Bagaj Hizmetleri", 38500),
            ("Deniz", "Aktaş", "d.aktas@airport.local", "Güvenlik Görevlisi", "Güvenlik", 43000),
            ("Hakan", "Polat", "h.polat@airport.local", "Güvenlik Görevlisi", "Güvenlik", 43000),
            ("Gizem", "Erdem", "g.erdem@airport.local", "Terminal Koordinatörü", "Operasyon", 62000),
            ("Onur", "Bulut", "o.bulut@airport.local", "Apron Sorumlusu", "Operasyon", 58000),
            ("Merve", "Kurt", "m.kurt@airport.local", "Muhasebe Uzmanı", "Finans", 55000),
            ("Kerem", "Tunç", "k.tunc@airport.local", "Yazılım Uzmanı", "Bilgi Teknolojileri", 82000)
        };
        var employees = staff.Select((s, i) => new Employee
        {
            EmployeeNumber = $"AMS-{1001 + i}",
            FirstName = s.First, LastName = s.Last, Email = s.Email,
            PhoneNumber = $"+90 532 {_rnd.Next(100, 999)} {_rnd.Next(10, 99)} {_rnd.Next(10, 99)}",
            Position = s.Position, DepartmentId = D(s.Dept).Id, Salary = s.Salary,
            HireDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-_rnd.Next(120, 3000))),
            Status = i == 15 ? EmploymentStatus.OnLeave : EmploymentStatus.Active
        }).ToList();
        db.Employees.AddRange(employees);
        await db.SaveChangesAsync(ct);

        // Bu haftanın vardiya planı
        var monday = DateOnly.FromDateTime(DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7)));
        foreach (var (employee, index) in employees.Where(e => e.Status == EmploymentStatus.Active).Select((e, i) => (e, i)))
            for (var day = 0; day < 7; day++)
                if ((day + index) % 7 < 5)   // haftada 5 gün
                    db.EmployeeShifts.Add(new EmployeeShift
                    {
                        EmployeeId = employee.Id,
                        ShiftId = shifts[(index + day / 3) % 3].Id,
                        WorkDate = monday.AddDays(day)
                    });
        await db.SaveChangesAsync(ct);
        return employees;
    }

    // ------------------------------------------------------------------ Yolcular
    private async Task<List<Passenger>> SeedPassengersAsync(CancellationToken ct)
    {
        // Uyruğa göre gerçekçi ad/soyad, pasaport biçimi ve telefon kodu (kişiler kurgusaldır)
        var nations = new (string Nat, string Dial, string Passport, string[] Male, string[] Female, string[] Last, int Weight)[]
        {
            ("Türkiye", "+90 5", "U########", new[] { "Ahmet", "Mehmet", "Mustafa", "Emre", "Burak", "Kemal", "Serkan", "Bora", "Can", "Oğuz", "Barış", "Yusuf" },
                new[] { "Fatma", "Elif", "Zehra", "Derya", "İrem", "Ece", "Selin", "Büşra", "Merve", "Esra", "Gamze", "Duygu" },
                new[] { "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Arslan", "Doğan", "Aksoy", "Güneş", "Arıkan", "Uçar", "Bozkurt", "Tekin", "Esen", "Sarı", "Kılıç", "Aydın", "Özdemir" }, 40),
            ("Almanya", "+49 15", "C########", new[] { "Lukas", "Felix", "Jonas", "Maximilian" }, new[] { "Hannah", "Lea", "Laura", "Anna" }, new[] { "Schmidt", "Weber", "Fischer", "Wagner", "Becker", "Hoffmann" }, 9),
            ("Birleşik Krallık", "+44 7", "#########", new[] { "Oliver", "Harry", "George", "James" }, new[] { "Sophie", "Amelia", "Emily", "Grace" }, new[] { "Bennett", "Turner", "Clarke", "Walker", "Hughes" }, 7),
            ("Fransa", "+33 6", "##AA#####", new[] { "Lucas", "Hugo", "Louis", "Gabriel" }, new[] { "Emma", "Chloé", "Camille", "Léa" }, new[] { "Laurent", "Martin", "Bernard", "Dubois", "Moreau" }, 6),
            ("İtalya", "+39 3", "AA#######", new[] { "Marco", "Luca", "Matteo", "Alessandro" }, new[] { "Giulia", "Chiara", "Francesca", "Sofia" }, new[] { "Rossi", "Bianchi", "Romano", "Colombo", "Ricci" }, 5),
            ("İspanya", "+34 6", "AAA######", new[] { "Pablo", "Javier", "Diego" }, new[] { "Carmen", "Lucía", "Marta" }, new[] { "García", "Fernández", "López", "Martínez" }, 4),
            ("Hollanda", "+31 6", "AA#######", new[] { "Daan", "Sem", "Lars" }, new[] { "Sanne", "Fleur", "Eva" }, new[] { "de Vries", "Jansen", "Bakker", "Visser" }, 4),
            ("Azerbaycan", "+994 5", "C########", new[] { "Amir", "Elvin", "Rashad" }, new[] { "Aysel", "Leyla", "Nigar" }, new[] { "Aliyev", "Mammadov", "Huseynov" }, 5),
            ("Kazakistan", "+7 7", "N########", new[] { "Nurlan", "Arman", "Daniyar" }, new[] { "Aigerim", "Dana", "Madina" }, new[] { "Nurlanov", "Seitkali", "Akhmetov" }, 3),
            ("Rusya", "+7 9", "7########", new[] { "Ivan", "Dmitri", "Pavel" }, new[] { "Anna", "Olga", "Natalia" }, new[] { "Ivanov", "Petrov", "Sokolov", "Volkov" }, 4),
            ("BAE", "+971 5", "A#######", new[] { "Hassan", "Khalid", "Omar" }, new[] { "Mariam", "Noura", "Fatima" }, new[] { "Al-Mansouri", "Al-Hashimi", "Al-Nuaimi" }, 3),
            ("Suudi Arabistan", "+966 5", "A########", new[] { "Abdullah", "Faisal", "Saud" }, new[] { "Reem", "Lama", "Sara" }, new[] { "Al-Otaibi", "Al-Qahtani", "Al-Harbi" }, 3),
            ("Ürdün", "+962 7", "A#######", new[] { "Omar", "Yousef" }, new[] { "Layla", "Rania" }, new[] { "Haddad", "Khalil", "Mansour" }, 2),
            ("Mısır", "+20 1", "A########", new[] { "Youssef", "Ahmed" }, new[] { "Nour", "Salma" }, new[] { "Hassan", "Ibrahim", "Saleh" }, 2),
            ("Japonya", "+81 9", "TK#######", new[] { "Haruto", "Sota", "Ren" }, new[] { "Yuki", "Sakura", "Hina" }, new[] { "Tanaka", "Sato", "Suzuki", "Takahashi" }, 3),
            ("Güney Kore", "+82 1", "M########", new[] { "Min-jun", "Seo-jun", "Ji-ho" }, new[] { "Seo-yeon", "Ji-woo", "Ha-eun" }, new[] { "Kim", "Lee", "Park", "Choi" }, 4),
            ("ABD", "+1 2", "#########", new[] { "Ethan", "Liam", "Noah", "Mason" }, new[] { "Olivia", "Emma", "Ava", "Mia" }, new[] { "Miller", "Johnson", "Smith", "Brown", "Davis" }, 6),
        };
        var pool = nations.SelectMany(n => Enumerable.Repeat(n, n.Weight)).ToArray();
        var passengers = new List<Passenger>();
        var usedPassports = new HashSet<string>();
        var usedEmails = new HashSet<string>();
        // İlk yolcu sabit: demo yolcu hesabı (yolcu@airport.local) ve örnek e-bilet (PNR K7QX2M) bu kişiye aittir
        passengers.Add(NewPassenger(("Türkiye", "+90 5", "U########"), "Ahmet", "Yılmaz", "Erkek"));
        while (passengers.Count < 120)
        {
            var n = pool[_rnd.Next(pool.Length)];
            var male = _rnd.Next(2) == 0;
            var first = male ? n.Male[_rnd.Next(n.Male.Length)] : n.Female[_rnd.Next(n.Female.Length)];
            var last = n.Last[_rnd.Next(n.Last.Length)];
            if (passengers.Any(p => p.FirstName == first && p.LastName == last)) continue;
            passengers.Add(NewPassenger((n.Nat, n.Dial, n.Passport), first, last, male ? "Erkek" : "Kadın"));
        }
        db.Passengers.AddRange(passengers);
        await db.SaveChangesAsync(ct);
        return passengers;

        Passenger NewPassenger((string Nat, string Dial, string Passport) n, string first, string last, string gender)
        {
            string passport;
            do passport = string.Concat(n.Passport.Select(c => c == '#' ? (char)('0' + _rnd.Next(10)) : c == 'A' ? (char)('A' + _rnd.Next(26)) : c));
            while (!usedPassports.Add(passport));
            var email = $"{Ascii(first)}.{Ascii(last)}@example.com";
            if (!usedEmails.Add(email)) { email = $"{Ascii(first)}.{Ascii(last)}{_rnd.Next(10, 99)}@example.com"; usedEmails.Add(email); }
            return new Passenger
            {
                FirstName = first, LastName = last, Nationality = n.Nat, Gender = gender, Email = email,
                PhoneNumber = $"{n.Dial}{_rnd.Next(10, 99)} {_rnd.Next(100, 999)} {_rnd.Next(10, 99)} {_rnd.Next(10, 99)}",
                DateOfBirth = new DateOnly(_rnd.Next(1958, 2005), _rnd.Next(1, 13), _rnd.Next(1, 28)),
                PassportNumber = passport,
                PassportExpiryDate = DateOnly.FromDateTime(DateTime.Today.AddYears(_rnd.Next(1, 10)).AddDays(_rnd.Next(0, 300))),
                PrivacyConsentAt = DateTime.Now.AddDays(-_rnd.Next(1, 400)),
                MarketingConsent = _rnd.Next(3) == 0
            };
        }
    }

    private static string Ascii(string s) => new(s.ToLowerInvariant()
        .Replace('ı', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c')
        .Replace('é', 'e').Replace('í', 'i').Replace('İ', 'i').Replace("i̇", "i").Replace("-", "").Replace(" ", "")
        .Where(char.IsLetterOrDigit).ToArray());

    // ------------------------------------------------------------------ Uçuşlar
    private async Task<List<Flight>> SeedFlightsAsync(CancellationToken ct)
    {
        // Tarife üreticisi geçmiş 3 günü de üretir: geçmiş seferler "İndi/Kalktı", yakın olanlar "Biniş" durumunda gelir
        await schedule.EnsureScheduleAsync(ct, daysBack: 3);
        var now = DateTime.Now;
        var flights = await db.Flights.Include(f => f.Aircraft).Include(f => f.DepartureAirport).Include(f => f.ArrivalAirport)
            .OrderBy(f => f.ScheduledDeparture).ToListAsync(ct);

        // Vitrinde görünecek özel durumlar (gecikme ve iptal)
        var upcoming = flights.Where(f => f.DepartureAirport.IataCode == HomeAirport && f.ScheduledDeparture > now.AddHours(2)).Take(40).ToList();
        if (upcoming.Count > 30)
        {
            upcoming[3].Status = FlightStatus.Delayed; upcoming[3].DelayMinutes = 45; upcoming[3].DelayReason = "Varış havalimanında yoğunluk";
            upcoming[11].Status = FlightStatus.Delayed; upcoming[11].DelayMinutes = 25; upcoming[11].DelayReason = "Teknik kontrol";
            upcoming[19].Status = FlightStatus.Delayed; upcoming[19].DelayMinutes = 70; upcoming[19].DelayReason = "Gelen uçağın rötarı";
            upcoming[27].Status = FlightStatus.Cancelled; upcoming[27].DelayReason = "Olumsuz hava koşulları";
        }
        await db.SaveChangesAsync(ct);
        return flights;
    }

    // ------------------------------------------------------------------ Rezervasyon, bilet, ödeme, check-in, bagaj, güvenlik
    private async Task SeedBookingsAsync(List<Flight> flights, List<Passenger> passengers, List<Employee> employees, CancellationToken ct)
    {
        var now = DateTime.Now;
        var checkInOfficer = employees.First(e => e.Email == "checkin@airport.local");
        var baggageOfficer = employees.First(e => e.Email == "baggage@airport.local");
        var securityOfficers = employees.Where(e => e.Position.StartsWith("Güvenlik")).ToList();
        var usedPnr = new HashSet<string>();
        var usedTickets = new HashSet<string>();
        var usedTracking = new HashSet<string>();
        var usedBoarding = new HashSet<string>();
        var demoPassenger = passengers[0];   // Ahmet Yılmaz → demo yolcu hesabı
        var demoDone = false;

        string Unique(HashSet<string> set, Func<string> gen) { string v; do v = gen(); while (!set.Add(v)); return v; }

        // Hacim: son 3 gün + önümüzdeki 2 günün her 5 uçuşundan biri (demo yolcunun uçuşu her zaman dahil)
        var bookable = flights.Where(f => f.Status != FlightStatus.Planned && f.ScheduledDeparture > now.AddDays(-3) && f.ScheduledDeparture < now.AddDays(2))
            .Where((f, i) => i % 5 == 0 || (f.DepartureAirport.IataCode == HomeAirport && f.Airline == "Türk Hava Yolları" && f.ArrivalAirport.CountryCode != "TR" && f.ScheduledDeparture > now.AddHours(3) && f.ScheduledDeparture < now.AddHours(20)))
            .ToList();
        foreach (var flight in bookable)
        {
            var layout = new SeatLayout(flight.Aircraft);
            var travellerCount = _rnd.Next(6, 13);
            var travellers = passengers.Where(p => p != demoPassenger).OrderBy(_ => _rnd.Next()).Take(travellerCount).ToList();

            // Demo yolcu: kalkışına 3-20 saat kalan ilk dış hat uçuşuna, ödenmiş ve check-in'e hazır biletle eklenir
            var isDemoFlight = !demoDone && flight.DepartureAirport.IataCode == HomeAirport && flight.Status == FlightStatus.Scheduled
                               && flight.ScheduledDeparture > now.AddHours(3) && flight.ScheduledDeparture < now.AddHours(20)
                               && flight.ArrivalAirport.CountryCode != "TR" && flight.Airline == "Türk Hava Yolları";
            if (isDemoFlight) { travellers.Insert(0, demoPassenger); demoDone = true; }

            var freeSeats = layout.SeatsOf(SeatClass.Economy).OrderBy(_ => _rnd.Next()).ToList();
            var freeBusiness = layout.SeatsOf(SeatClass.Business).OrderBy(_ => _rnd.Next()).ToList();

            // 1-3 kişilik gruplar halinde rezervasyon
            for (var i = 0; i < travellers.Count;)
            {
                var size = Math.Min(_rnd.Next(1, 4), travellers.Count - i);
                if (isDemoFlight && i == 0) size = 1;
                var group = travellers.Skip(i).Take(size).ToList();
                i += size;

                var isDemoReservation = isDemoFlight && group[0] == demoPassenger;
                var reservation = new Reservation
                {
                    PnrCode = isDemoReservation && usedPnr.Add("K7QX2M") ? "K7QX2M" : Unique(usedPnr, CodeGenerator.Pnr),
                    Passenger = group[0],
                    Flight = flight,
                    ReservationDate = flight.ScheduledDeparture.AddDays(-_rnd.Next(3, 40)) is var rd && rd < now ? rd : now.AddHours(-2)
                };

                var unpaid = flight.Status == FlightStatus.Scheduled && !isDemoReservation && _rnd.Next(10) == 0;
                foreach (var person in group)
                {
                    var business = _rnd.Next(8) == 0 && freeBusiness.Count > 0;
                    var seatList = business ? freeBusiness : freeSeats;
                    var hasSeat = flight.Status != FlightStatus.Scheduled || _rnd.Next(3) > 0 || isDemoReservation;
                    string? seat = null;
                    if (hasSeat && seatList.Count > 0) { seat = seatList[0]; seatList.RemoveAt(0); }
                    if (isDemoReservation) seat = null;   // demo yolcu koltuğunu check-in'de seçsin

                    var seatClass = business ? SeatClass.Business : SeatClass.Economy;
                    reservation.Tickets.Add(new Ticket
                    {
                        TicketNumber = Unique(usedTickets, () => CodeGenerator.TicketNumber(flight.FlightNumber)),
                        Passenger = person,
                        Flight = flight,
                        SeatClass = seatClass,
                        SeatNumber = seat,
                        Price = Math.Round(flight.BasePrice * SeatLayout.PriceMultiplier(seatClass), 2)
                    });
                }
                reservation.TotalAmount = reservation.Tickets.Sum(t => t.Price);

                // Duruma göre bilet / rezervasyon / ödeme
                if (flight.Status == FlightStatus.Cancelled)
                {
                    reservation.Status = ReservationStatus.Cancelled;
                    foreach (var t in reservation.Tickets) t.Status = TicketStatus.Refunded;
                    reservation.Payments.Add(NewPayment(reservation, usedTracking, refunded: true));
                }
                else if (unpaid)
                {
                    reservation.Status = ReservationStatus.Pending;
                    foreach (var t in reservation.Tickets) t.Status = TicketStatus.Reserved;
                }
                else
                {
                    reservation.Payments.Add(NewPayment(reservation, usedTracking, refunded: false));
                    var done = flight.Status is FlightStatus.Departed or FlightStatus.Arrived;
                    reservation.Status = flight.Status == FlightStatus.Arrived ? ReservationStatus.Completed : ReservationStatus.Confirmed;

                    foreach (var t in reservation.Tickets)
                    {
                        var withinWindow = flight.ScheduledDeparture - now < TimeSpan.FromHours(24);
                        var checkedIn = done || flight.Status == FlightStatus.Boarding
                                        || (withinWindow && !isDemoReservation && _rnd.Next(3) > 0);
                        t.Status = done ? TicketStatus.Boarded : checkedIn ? TicketStatus.CheckedIn : TicketStatus.Issued;
                        if (!checkedIn) continue;

                        t.SeatNumber ??= (t.SeatClass == SeatClass.Business ? freeBusiness : freeSeats) is { Count: > 0 } l ? Pop(l) : null;
                        if (t.SeatNumber is null) { t.Status = TicketStatus.Issued; continue; }

                        var ciTime = flight.ScheduledDeparture.AddHours(-_rnd.Next(2, 20));
                        if (ciTime > now) ciTime = now.AddMinutes(-_rnd.Next(5, 60));
                        var bp = Unique(usedBoarding, () => CodeGenerator.BoardingPassNumber(ciTime));
                        var online = _rnd.Next(2) == 0;
                        t.CheckIn = new CheckIn
                        {
                            CheckInTime = ciTime,
                            SeatNumber = t.SeatNumber,
                            BoardingPassNumber = bp,
                            BoardingGroup = t.SeatClass == SeatClass.Business ? 1 : _rnd.Next(2, 5),
                            BoardingTime = flight.ScheduledDeparture.AddMinutes(-40),
                            IsOnline = online,
                            Employee = online ? null : checkInOfficer,
                            QrCodeData = $"M1|{bp}|{t.TicketNumber}|{flight.FlightNumber}|{flight.ScheduledDeparture:yyyyMMddHHmm}|{t.SeatNumber}|{t.Passenger.LastName.ToUpperInvariant()}"
                        };

                        // Bagaj (%60)
                        if (_rnd.Next(10) < 6)
                            db.Baggages.Add(NewBaggage(t, flight, ciTime, now, usedTracking, baggageOfficer));

                        // Güvenlik kontrolü (geçmiş uçuşlarda / binişte)
                        if (done || flight.Status == FlightStatus.Boarding)
                        {
                            var roll = _rnd.Next(30);
                            db.SecurityChecks.Add(new SecurityCheck
                            {
                                CheckType = SecurityCheckType.Passenger,
                                Passenger = t.Passenger,
                                Flight = flight,
                                Employee = securityOfficers[_rnd.Next(securityOfficers.Count)],
                                CheckTime = ciTime.AddMinutes(_rnd.Next(20, 70)) is var ct2 && ct2 < now ? ct2 : now.AddMinutes(-5),
                                Result = roll == 0 ? SecurityCheckResult.Failed : roll < 3 ? SecurityCheckResult.ManualInspection : SecurityCheckResult.Passed,
                                Checkpoint = $"Güvenlik Noktası {(char)('A' + _rnd.Next(3))}",
                                Notes = roll == 0 ? "Kabin bagajında izin verilmeyen sıvı; el konuldu." : roll < 3 ? "Rastgele detaylı arama." : null
                            });
                        }
                    }
                }
                db.Reservations.Add(reservation);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static string Pop(List<string> list) { var v = list[0]; list.RemoveAt(0); return v; }

    private Payment NewPayment(Reservation r, HashSet<string> used, bool refunded)
    {
        var paidAt = r.ReservationDate.AddMinutes(_rnd.Next(1, 30));
        string reference; do reference = CodeGenerator.TransactionReference(paidAt); while (!used.Add(reference));
        var method = (PaymentMethod)_rnd.Next(1, 4);
        return new Payment
        {
            Amount = r.TotalAmount,
            Method = method,
            Status = refunded ? PaymentStatus.Refunded : PaymentStatus.Completed,
            TransactionReference = reference,
            PaidAt = paidAt,
            RefundedAmount = refunded ? r.TotalAmount : 0,
            RefundedAt = refunded ? DateTime.Now.AddHours(-1) : null,
            RefundReason = refunded ? "Uçuş iptali" : null
        };
    }

    private Baggage NewBaggage(Ticket t, Flight flight, DateTime checkInTime, DateTime now, HashSet<string> used, Employee officer)
    {
        string tracking; do tracking = CodeGenerator.BaggageTrackingNumber(flight.FlightNumber); while (!used.Add(tracking));
        var steps = new List<(BaggageStatus Status, string Location, DateTime Time)>
        {
            (BaggageStatus.Registered, $"Check-in bankosu · {flight.DepartureAirport.IataCode}", checkInTime),
            (BaggageStatus.CheckedIn, $"Check-in bankosu · {flight.DepartureAirport.IataCode}", checkInTime.AddMinutes(1)),
            (BaggageStatus.SecurityChecked, "Bagaj güvenlik taraması", checkInTime.AddMinutes(25))
        };
        if (flight.Status is FlightStatus.Boarding or FlightStatus.Departed or FlightStatus.Arrived)
            steps.Add((BaggageStatus.Loaded, $"Uçak kargo bölmesi · {flight.FlightNumber}", flight.ScheduledDeparture.AddMinutes(-30)));
        if (flight.Status is FlightStatus.Departed or FlightStatus.Arrived)
            steps.Add((BaggageStatus.InTransit, $"{flight.DepartureAirport.IataCode} → {flight.ArrivalAirport.IataCode}", flight.ScheduledDeparture.AddMinutes(5)));
        if (flight.Status == FlightStatus.Arrived)
        {
            var roll = _rnd.Next(40);
            var final = roll == 0 ? BaggageStatus.Lost : roll == 1 ? BaggageStatus.Damaged : BaggageStatus.Delivered;
            var place = final == BaggageStatus.Lost ? "Kayıp eşya ofisi araştırıyor" : $"Bagaj bandı {_rnd.Next(1, 9)} · {flight.ArrivalAirport.IataCode}";
            steps.Add((final, place, flight.ScheduledArrival.AddMinutes(25)));
        }
        steps = steps.Where(s => s.Time <= now).ToList();
        if (steps.Count == 0) steps.Add((BaggageStatus.Registered, $"Check-in bankosu · {flight.DepartureAirport.IataCode}", now.AddMinutes(-1)));

        var baggage = new Baggage
        {
            TrackingNumber = tracking,
            Passenger = t.Passenger,
            Flight = flight,
            Ticket = t,
            WeightKg = Math.Round((decimal)(_rnd.NextDouble() * 18 + 8), 1),
            Description = new[] { "Siyah sert kabuk valiz (Samsonite)", "Lacivert kumaş valiz", "Kırmızı orta boy valiz", "Gri büyük boy valiz", "Spor çanta", "Bebek arabası", "Golf çantası", "Karton koli (bantlı)" }[_rnd.Next(8)],
            Status = steps[^1].Status,
            CurrentLocation = steps[^1].Location
        };
        foreach (var s in steps)
            baggage.TrackingHistory.Add(new BaggageTracking { Status = s.Status, Location = s.Location, Timestamp = s.Time, Employee = officer });
        return baggage;
    }

    // ------------------------------------------------------------------ Kayıp eşya ve bildirimler
    private async Task SeedLostItemsAndNotificationsAsync(List<Passenger> passengers, List<Employee> employees, CancellationToken ct)
    {
        var now = DateTime.Now;
        var finder = employees.First(e => e.Position.Contains("Koordinatör"));
        var items = new[]
        {
            new LostItem { ReferenceCode = $"LF-{now:yyyy}-00041", Type = LostItemType.Found, Category = "Elektronik", Description = "Siyah kılıflı akıllı telefon", Color = "Siyah", Location = "T1 · A07 kapısı bekleme salonu", ReportedAt = now.AddHours(-20), StorageLocation = "Kayıp Eşya Ofisi · Raf 3", FoundByEmployee = finder },
            new LostItem { ReferenceCode = $"LF-{now:yyyy}-00042", Type = LostItemType.Found, Category = "Cüzdan", Description = "Kahverengi deri cüzdan (kimlik kartı içeriyor)", Color = "Kahverengi", Location = "T1 · Güvenlik noktası B", ReportedAt = now.AddHours(-6), StorageLocation = "Kayıp Eşya Ofisi · Kasa", FoundByEmployee = finder },
            new LostItem { ReferenceCode = $"LF-{now:yyyy}-00043", Type = LostItemType.Found, Category = "Giysi", Description = "Bej kaşmir atkı", Color = "Bej", Location = "T2 · D03 kapısı", ReportedAt = now.AddDays(-2), StorageLocation = "Kayıp Eşya Ofisi · Raf 1", FoundByEmployee = finder },
            new LostItem { ReferenceCode = $"LF-{now:yyyy}-00044", Type = LostItemType.Lost, Category = "Çanta", Description = "Gri laptop çantası, içinde dizüstü bilgisayar", Color = "Gri", Location = "T1 · Check-in bankoları çevresi", ReportedAt = now.AddHours(-30), Passenger = passengers[12] },
            new LostItem { ReferenceCode = $"LF-{now:yyyy}-00045", Type = LostItemType.Found, Category = "Aksesuar", Description = "Gümüş renkli kol saati", Color = "Gümüş", Location = "T1 · Duty free çıkışı", ReportedAt = now.AddDays(-5), StorageLocation = "Kayıp Eşya Ofisi · Kasa", FoundByEmployee = finder, Status = LostItemStatus.Returned, ReturnedAt = now.AddDays(-3) }
        };
        db.LostItems.AddRange(items);
        items[1].Status = LostItemStatus.Claimed;
        db.LostItemClaims.Add(new LostItemClaim
        {
            LostItem = items[1], Passenger = passengers[3], ClaimDate = now.AddHours(-2),
            ProofDescription = "Cüzdanın içinde adıma kayıtlı kimlik kartı ve iki banka kartı var.", Status = ClaimStatus.Pending
        });

        db.Notifications.AddRange(
            new Notification { TargetRole = Roles.AirportManager, Type = NotificationType.Admin, Title = "Günlük operasyon özeti hazır", Message = "Bugünün uçuş ve yolcu istatistikleri panelde." },
            new Notification { TargetRole = Roles.HRManager, Type = NotificationType.Admin, Title = "Vardiya planı onay bekliyor", Message = "Gelecek haftanın vardiya planı oluşturuldu." },
            new Notification { TargetRole = Roles.FinanceOfficer, Type = NotificationType.Payment, Title = "İade talepleri", Message = "İptal edilen uçuş için otomatik iadeler işlendi." },
            new Notification { TargetRole = Roles.Administrator, Type = NotificationType.Admin, Title = "Sistem kurulumu tamamlandı", Message = "Demo verileri yüklendi. Sunumdan önce parolaları değiştirmeyi unutmayın." });
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ Değerlendirme ve öneri/şikayet (örnek içerik)
    private async Task SeedEngagementAsync(List<Flight> flights, CancellationToken ct)
    {
        var now = DateTime.Now;
        var reviews = new (int Rating, string Title, string Comment, string Category, string Author, string Lang, ReviewStatus Status, int DaysAgo)[]
        {
            (5, "Aktarma çok rahattı", "Paris'ten gelip Seul'e aktarma yaptım. Transfer tabelaları netti, güvenlikte 10 dakika bekledim, kapıya yürüyüş uzun ama yürüyen bantlar var.", "Aktarma", "Elif A.", "tr", ReviewStatus.Approved, 2),
            (4, "Check-in hızlı, kafeler pahalı", "Online check-in yaptığım için sadece bagaj bırakma bankosuna uğradım, 5 dakika sürdü. Kahve ve yemek fiyatları şehir merkezine göre oldukça yüksek.", "Yeme-içme", "Murat K.", "tr", ReviewStatus.Approved, 4),
            (5, "Temiz ve ferah terminal", "Tuvaletler her zaman temizdi, şarj noktaları yeterliydi. Bekleme alanlarında koltuk bulmak kolay.", "Temizlik", "Zeynep Ç.", "tr", ReviewStatus.Approved, 6),
            (3, "Pasaport kontrolünde uzun kuyruk", "Sabah 06:00 civarı dış hatlar pasaport kontrolünde yaklaşık 40 dakika bekledik. Erken gelmenizi öneririm.", "Güvenlik ve pasaport", "Hakan T.", "tr", ReviewStatus.Approved, 8),
            (5, "Great lounge and quick security", "Fast-track security took less than ten minutes. Signage in English is excellent and the free Wi-Fi worked well.", "Genel", "Oliver B.", "en", ReviewStatus.Approved, 3),
            (4, "Gute Orientierung", "Sehr großer Flughafen, aber gut ausgeschildert. Gepäck kam nach 25 Minuten am Band an.", "Bagaj", "Hannah W.", "de", ReviewStatus.Approved, 5),
            (2, "Bagaj geç geldi", "Antalya dönüşü bagajımız bantta 55 dakika sonra çıktı, bilgi ekranında hiçbir açıklama yoktu.", "Bagaj", "Serkan B.", "tr", ReviewStatus.Approved, 9),
            (5, "Engelli yardımı mükemmeldi", "Annem için tekerlekli sandalye hizmeti istedik; görevli kapıdan uçağa kadar eşlik etti. Çok teşekkürler.", "Özel yardım", "Derya U.", "tr", ReviewStatus.Approved, 12),
            (4, "Otopark kolay", "Kapalı otoparktan terminale asansörle direkt çıkılıyor. Ücretlendirme ekranları anlaşılır.", "Ulaşım ve otopark", "Burak Ş.", "tr", ReviewStatus.Pending, 1),
            (1, "Kapı son anda değişti", "Kapı değişikliği anonsu sadece Türkçe yapıldı, uçağı neredeyse kaçırıyorduk.", "Bilgilendirme", "Lucas M.", "tr", ReviewStatus.Pending, 0),
        };
        foreach (var r in reviews)
            db.Reviews.Add(new Review
            {
                Rating = r.Rating, Title = r.Title, Comment = r.Comment, Category = r.Category, AuthorName = r.Author,
                AuthorEmail = $"{Ascii(r.Author.Split(' ')[0])}@example.com", Language = r.Lang, Status = r.Status,
                ModeratedAt = r.Status == ReviewStatus.Approved ? now.AddDays(-r.DaysAgo).AddHours(3) : null
            });

        var pnr = await db.Reservations.Select(x => x.PnrCode).Take(3).ToListAsync(ct);
        var feedback = new (FeedbackType Type, string Subject, string Message, string Name, string? Pnr, FeedbackStatus Status, string? Response, int DaysAgo)[]
        {
            (FeedbackType.Complaint, "Hasarlı bagaj", "Bagajımın tekerleği kırık olarak teslim edildi. Hasar tutanağı tuttum, tazminat sürecini öğrenmek istiyorum.", "Gizem E.", pnr.ElementAtOrDefault(0), FeedbackStatus.InProgress, "Tutanağınız havayolu ile paylaşıldı; 7 iş günü içinde dönüş yapılacaktır.", 2),
            (FeedbackType.Suggestion, "Aile alanı", "Dış hatlar bekleme salonuna çocuk oyun alanı eklenirse aileler için çok iyi olur.", "Onur B.", null, FeedbackStatus.New, null, 1),
            (FeedbackType.Thanks, "Kayıp telefonum bulundu", "A07 kapısında unuttuğum telefonumu kayıp eşya ofisi aynı gün teslim etti. Teşekkürler!", "Selin Y.", null, FeedbackStatus.Closed, "Güzel geri bildiriminiz için teşekkür ederiz.", 5),
            (FeedbackType.Complaint, "Rötar bilgilendirmesi", "Uçağımız 70 dakika rötar yaptı ama SMS bildirimi gelmedi.", "Kerem T.", pnr.ElementAtOrDefault(1), FeedbackStatus.Resolved, "Bildirim tercihlerinizde SMS kapalı görünüyordu; e-posta bildirimi gönderilmiştir.", 3),
            (FeedbackType.Question, "Evcil hayvan ile seyahat", "Kabinde kedi ile seyahat için terminalde nelere dikkat etmeliyim?", "Merve K.", null, FeedbackStatus.New, null, 0),
        };
        var seq = 1;
        foreach (var f in feedback)
        {
            var created = now.AddDays(-f.DaysAgo).AddHours(-_rnd.Next(1, 8));
            db.Feedbacks.Add(new Feedback
            {
                ReferenceNumber = $"OS-{created:yyyy}-{10000 + seq++ * 137:00000}", Type = f.Type, Subject = f.Subject, Message = f.Message,
                Name = f.Name, Email = $"{Ascii(f.Name.Split(' ')[0])}@example.com", PnrCode = f.Pnr, Status = f.Status,
                Response = f.Response, RespondedAt = f.Response is null ? null : created.AddHours(5), RespondedBy = f.Response is null ? null : "Müşteri Deneyimi Ekibi"
            });
        }
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ Demo kullanıcıları
    private async Task SeedUsersAsync(List<Employee> employees, List<Passenger> passengers, CancellationToken ct)
    {
        var password = configuration["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DefaultPassword tanımlı değil; demo kullanıcı hesapları oluşturulmadı.");
            return;
        }

        var accounts = new (string Email, string Role)[]
        {
            ("admin@airport.local", Roles.Administrator), ("manager@airport.local", Roles.AirportManager),
            ("checkin@airport.local", Roles.CheckInOfficer), ("baggage@airport.local", Roles.BaggageOfficer),
            ("security@airport.local", Roles.SecurityOfficer), ("hr@airport.local", Roles.HRManager),
            ("finance@airport.local", Roles.FinanceOfficer)
        };
        foreach (var (email, role) in accounts)
        {
            var employee = employees.First(e => e.Email == email);
            var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FullName = employee.FullName };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogWarning("{Email} oluşturulamadı: {Errors}", email, string.Join(", ", result.Errors.Select(e => e.Description)));
                continue;
            }
            await userManager.AddToRoleAsync(user, role);
            employee.UserId = user.Id;
        }

        var demo = passengers[0];
        var passengerUser = new AppUser { UserName = "yolcu@airport.local", Email = "yolcu@airport.local", EmailConfirmed = true, FullName = demo.FullName };
        if ((await userManager.CreateAsync(passengerUser, password)).Succeeded)
        {
            await userManager.AddToRoleAsync(passengerUser, Roles.Passenger);
            demo.UserId = passengerUser.Id;
            demo.Email = "yolcu@airport.local";
        }
        await db.SaveChangesAsync(ct);
    }
}
