using AirportManagement.Core.Enums;

namespace AirportManagement.Core.DTOs;

// ------------------------------ Havalimanı ------------------------------
public record AirportDto
{
    public int Id { get; init; }
    public string IataCode { get; init; } = string.Empty;
    public string? IcaoCode { get; init; }
    public string Name { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string? TimeZone { get; init; }
    public string? CountryCode { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public bool IsMajor { get; init; }
}

public class AirportRequest
{
    public string IataCode { get; set; } = string.Empty;
    public string? IcaoCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string? TimeZone { get; set; }
    public string? CountryCode { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool IsMajor { get; set; }
}

// ------------------------------ Uçak ------------------------------
public record AircraftDto
{
    public int Id { get; init; }
    public string RegistrationNumber { get; init; } = string.Empty;
    public string Airline { get; init; } = string.Empty;
    public string Manufacturer { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public int Capacity { get; init; }
    public int EconomySeats { get; init; }
    public int BusinessSeats { get; init; }
    public int FirstClassSeats { get; init; }
    public int SeatsPerRow { get; init; }
    public int ManufactureYear { get; init; }
    public MaintenanceStatus MaintenanceStatus { get; init; }
    public DateOnly? LastMaintenanceDate { get; init; }
    public DateOnly? NextMaintenanceDate { get; init; }
}

public class AircraftRequest
{
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int EconomySeats { get; set; }
    public int BusinessSeats { get; set; }
    public int FirstClassSeats { get; set; }
    public int SeatsPerRow { get; set; } = 6;
    public int ManufactureYear { get; set; }
    public MaintenanceStatus MaintenanceStatus { get; set; } = MaintenanceStatus.Operational;
    public DateOnly? LastMaintenanceDate { get; set; }
    public DateOnly? NextMaintenanceDate { get; set; }
}

// ------------------------------ Uçuş ------------------------------
public record FlightDto
{
    public int Id { get; init; }
    public string FlightNumber { get; init; } = string.Empty;
    public string Airline { get; init; } = string.Empty;

    public int DepartureAirportId { get; init; }
    public string DepartureAirportCode { get; init; } = string.Empty;
    public string DepartureCity { get; init; } = string.Empty;
    public int ArrivalAirportId { get; init; }
    public string ArrivalAirportCode { get; init; } = string.Empty;
    public string ArrivalCity { get; init; } = string.Empty;

    public DateTime ScheduledDeparture { get; init; }
    public DateTime ScheduledArrival { get; init; }
    public DateTime? ActualDeparture { get; init; }
    public DateTime? ActualArrival { get; init; }

    public int AircraftId { get; init; }
    public string AircraftRegistration { get; init; } = string.Empty;
    public string AircraftModel { get; init; } = string.Empty;

    public int? GateId { get; init; }
    public string? GateNumber { get; init; }
    public string? TerminalCode { get; init; }

    public FlightStatus Status { get; init; }
    public int DelayMinutes { get; init; }
    public string? DelayReason { get; init; }
    public decimal BasePrice { get; init; }

    public int Capacity { get; init; }
    public int SoldSeats { get; init; }
    public int AvailableSeats => Math.Max(0, Capacity - SoldSeats);
    public string Route => $"{DepartureAirportCode} → {ArrivalAirportCode}";
    public TimeSpan Duration => ScheduledArrival - ScheduledDeparture;
}

public class FlightSearchQuery
{
    /// <summary>Uçuş numarası, şehir veya havalimanı kodu içinde arama.</summary>
    public string? Search { get; set; }
    public int? DepartureAirportId { get; set; }
    public int? ArrivalAirportId { get; set; }
    /// <summary>IATA kodu veya şehir adı (web arama kutusu için).</summary>
    public string? From { get; set; }
    public string? To { get; set; }
    public DateOnly? Date { get; set; }
    public FlightStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class FlightRequest
{
    public string FlightNumber { get; set; } = string.Empty;
    public string Airline { get; set; } = string.Empty;
    public int DepartureAirportId { get; set; }
    public int ArrivalAirportId { get; set; }
    public DateTime ScheduledDeparture { get; set; }
    public DateTime ScheduledArrival { get; set; }
    public int AircraftId { get; set; }
    public int? GateId { get; set; }
    public decimal BasePrice { get; set; }
    public FlightStatus Status { get; set; } = FlightStatus.Scheduled;
}

public class UpdateFlightStatusRequest
{
    public FlightStatus Status { get; set; }
    /// <summary>Gecikme durumunda dakika (Delayed için zorunlu).</summary>
    public int? DelayMinutes { get; set; }
    public string? DelayReason { get; set; }
}

public class AssignGateRequest
{
    public int GateId { get; set; }
}

/// <summary>Koltuk haritası: uçağın düzeni + dolu koltuklar.</summary>
public record SeatMapDto
{
    public int FlightId { get; init; }
    public int Rows { get; init; }
    public int SeatsPerRow { get; init; }
    public int FirstClassRows { get; init; }
    public int BusinessRows { get; init; }
    public IReadOnlyList<string> TakenSeats { get; init; } = [];
}

// ------------------------------ Yolculuk (direkt / aktarmalı) ------------------------------
/// <summary>Bir yolculuk seçeneği: 1 bacak (direkt) veya IST aktarmalı 2 bacak.</summary>
public record ItineraryDto
{
    public IReadOnlyList<FlightDto> Segments { get; init; } = [];
    public int Stops => Math.Max(0, Segments.Count - 1);
    public string FromCode => Segments.Count > 0 ? Segments[0].DepartureAirportCode : string.Empty;
    public string ToCode => Segments.Count > 0 ? Segments[^1].ArrivalAirportCode : string.Empty;
    public DateTime Departure => Segments.Count > 0 ? Segments[0].ScheduledDeparture : default;
    public DateTime Arrival => Segments.Count > 0 ? Segments[^1].ScheduledArrival : default;
    public int TotalMinutes => (int)(Arrival - Departure).TotalMinutes;
    public int LayoverMinutes { get; init; }
    public string? ConnectionAirport { get; init; }
    /// <summary>Ekonomi taban fiyat toplamı (TRY).</summary>
    public decimal TotalPrice { get; init; }
    public int AvailableSeats => Segments.Count == 0 ? 0 : Segments.Min(s => s.AvailableSeats);
    public double? DistanceKm { get; init; }
}
