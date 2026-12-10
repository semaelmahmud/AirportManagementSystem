using AirportManagement.Core.Entities.Common;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Entities;

// =====================================================================
// UÇUŞ ALTYAPISI: Havalimanları, terminaller, kapılar, uçaklar ve uçuşlar
// =====================================================================

public class Airport : BaseEntity
{
    /// <summary>3 harfli IATA kodu (örn. IST, CDG). Benzersiz.</summary>
    public string IataCode { get; set; } = string.Empty;
    public string? IcaoCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string? TimeZone { get; set; }

    /// <summary>ISO 3166-1 alpha-2 ülke kodu (TR, FR, US…). Ülke adı bu koddan her dilde üretilebilir.</summary>
    public string? CountryCode { get; set; }
    /// <summary>Gerçek koordinatlar (OurAirports). Mesafe ve uçuş süresi hesabında kullanılır.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    /// <summary>Büyük (uluslararası ana) havalimanı mı? Aramalarda öne çıkarılır.</summary>
    public bool IsMajor { get; set; }

    public ICollection<Flight> DepartingFlights { get; set; } = new List<Flight>();
    public ICollection<Flight> ArrivingFlights { get; set; } = new List<Flight>();
}

public class Terminal : BaseEntity
{
    public string Code { get; set; } = string.Empty;   // T1, T2
    public string Name { get; set; } = string.Empty;
    public bool IsInternational { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Gate> Gates { get; set; } = new List<Gate>();
}

public class Gate : BaseEntity
{
    public string GateNumber { get; set; } = string.Empty;   // A12
    public GateStatus Status { get; set; } = GateStatus.Available;

    public int TerminalId { get; set; }
    public Terminal Terminal { get; set; } = null!;

    public ICollection<Flight> Flights { get; set; } = new List<Flight>();
}

public class Aircraft : BaseEntity
{
    /// <summary>Tescil numarası (örn. TC-AMA). Benzersiz.</summary>
    public string RegistrationNumber { get; set; } = string.Empty;
    /// <summary>İşleten havayolunun IATA kodu (TK, PC, LH...).</summary>
    public string Airline { get; set; } = "TK";
    public string Manufacturer { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    /// <summary>Toplam koltuk = Ekonomi + Business + First.</summary>
    public int Capacity { get; set; }
    public int EconomySeats { get; set; }
    public int BusinessSeats { get; set; }
    public int FirstClassSeats { get; set; }

    /// <summary>Koltuk düzeni: bir sıradaki koltuk sayısı (örn. 6 → A-F).</summary>
    public int SeatsPerRow { get; set; } = 6;

    public int ManufactureYear { get; set; }
    public MaintenanceStatus MaintenanceStatus { get; set; } = MaintenanceStatus.Operational;
    public DateOnly? LastMaintenanceDate { get; set; }
    public DateOnly? NextMaintenanceDate { get; set; }

    public ICollection<Flight> Flights { get; set; } = new List<Flight>();
}

/// <summary>
/// FlightStatuses tablosu: uçuş durumlarının sabit listesi (lookup tablosu).
/// Anahtarı FlightStatus enum'udur; Flights.Status bu tabloya Foreign Key ile bağlıdır.
/// </summary>
public class FlightStatusLookup
{
    public FlightStatus Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayNameTr { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class Flight : BaseEntity
{
    public string FlightNumber { get; set; } = string.Empty;   // TK 1821
    public string Airline { get; set; } = string.Empty;

    public int DepartureAirportId { get; set; }
    public Airport DepartureAirport { get; set; } = null!;
    public int ArrivalAirportId { get; set; }
    public Airport ArrivalAirport { get; set; } = null!;

    public DateTime ScheduledDeparture { get; set; }
    public DateTime ScheduledArrival { get; set; }
    public DateTime? ActualDeparture { get; set; }
    public DateTime? ActualArrival { get; set; }

    public int AircraftId { get; set; }
    public Aircraft Aircraft { get; set; } = null!;

    public int? GateId { get; set; }
    public Gate? Gate { get; set; }

    public FlightStatus Status { get; set; } = FlightStatus.Scheduled;
    public int DelayMinutes { get; set; }
    public string? DelayReason { get; set; }

    /// <summary>Ekonomi bilet taban fiyatı (Business = x2.5, First = x4).</summary>
    public decimal BasePrice { get; set; }

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<Baggage> Baggages { get; set; } = new List<Baggage>();
}
