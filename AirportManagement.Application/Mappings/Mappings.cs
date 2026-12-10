using System.Linq.Expressions;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;

namespace AirportManagement.Application.Mappings;

// =====================================================================
// ENTITY → DTO DÖNÜŞÜMLERİ (elle yazılmış, kütüphanesiz)
// "Expression" olarak yazılanlar EF Core tarafından SQL'e çevrilir:
// veritabanından YALNIZCA gereken sütunlar çekilir (performans).
// "Compile()" edilmiş halleri ise bellekteki nesneler için kullanılır.
// =====================================================================

public static class FlightMappings
{
    public static readonly Expression<Func<Flight, FlightDto>> ToDto = f => new FlightDto
    {
        Id = f.Id,
        FlightNumber = f.FlightNumber,
        Airline = f.Airline,
        DepartureAirportId = f.DepartureAirportId,
        DepartureAirportCode = f.DepartureAirport.IataCode,
        DepartureCity = f.DepartureAirport.City,
        ArrivalAirportId = f.ArrivalAirportId,
        ArrivalAirportCode = f.ArrivalAirport.IataCode,
        ArrivalCity = f.ArrivalAirport.City,
        ScheduledDeparture = f.ScheduledDeparture,
        ScheduledArrival = f.ScheduledArrival,
        ActualDeparture = f.ActualDeparture,
        ActualArrival = f.ActualArrival,
        AircraftId = f.AircraftId,
        AircraftRegistration = f.Aircraft.RegistrationNumber,
        AircraftModel = f.Aircraft.Manufacturer + " " + f.Aircraft.Model,
        GateId = f.GateId,
        GateNumber = f.Gate != null ? f.Gate.GateNumber : null,
        TerminalCode = f.Gate != null ? f.Gate.Terminal.Code : null,
        Status = f.Status,
        DelayMinutes = f.DelayMinutes,
        DelayReason = f.DelayReason,
        BasePrice = f.BasePrice,
        Capacity = f.Aircraft.Capacity,
        SoldSeats = f.Tickets.Count(t => t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
    };
}

public static class TicketMappings
{
    public static readonly Expression<Func<Ticket, TicketDto>> ToDto = t => new TicketDto
    {
        Id = t.Id,
        TicketNumber = t.TicketNumber,
        ReservationId = t.ReservationId,
        PnrCode = t.Reservation.PnrCode,
        PassengerId = t.PassengerId,
        PassengerName = t.Passenger.FirstName + " " + t.Passenger.LastName,
        FlightId = t.FlightId,
        FlightNumber = t.Flight.FlightNumber,
        Route = t.Flight.DepartureAirport.IataCode + " → " + t.Flight.ArrivalAirport.IataCode,
        ScheduledDeparture = t.Flight.ScheduledDeparture,
        SeatNumber = t.SeatNumber,
        SeatClass = t.SeatClass,
        Price = t.Price,
        Status = t.Status,
        IsCheckedIn = t.CheckIn != null
    };
}

public static class ReservationMappings
{
    public static readonly Expression<Func<Reservation, ReservationSummaryDto>> ToSummary = r => new ReservationSummaryDto
    {
        Id = r.Id,
        PnrCode = r.PnrCode,
        FlightNumber = r.Flight.FlightNumber,
        Route = r.Flight.DepartureAirport.IataCode + " → " + r.Flight.ArrivalAirport.IataCode,
        ScheduledDeparture = r.Flight.ScheduledDeparture,
        Status = r.Status,
        TotalAmount = r.TotalAmount,
        TicketCount = r.Tickets.Count
    };
}

public static class PassengerMappings
{
    public static readonly Expression<Func<Passenger, PassengerDto>> ToDto = p => new PassengerDto
    {
        Id = p.Id,
        FirstName = p.FirstName,
        LastName = p.LastName,
        Email = p.Email,
        PhoneNumber = p.PhoneNumber,
        DateOfBirth = p.DateOfBirth,
        Gender = p.Gender,
        Nationality = p.Nationality,
        PassportNumber = p.PassportNumber,
        PassportExpiryDate = p.PassportExpiryDate,
        Address = p.Address,
        HasUserAccount = p.UserId != null,
        CreatedAt = p.CreatedAt
    };

    public static readonly Func<Passenger, PassengerDto> ToDtoFunc = ToDto.Compile();

    public static void Apply(this Passenger p, PassengerRequest r)
    {
        p.FirstName = r.FirstName.Trim();
        p.LastName = r.LastName.Trim();
        p.Email = r.Email.Trim().ToLowerInvariant();
        p.PhoneNumber = r.PhoneNumber?.Trim();
        p.DateOfBirth = r.DateOfBirth;
        p.Gender = r.Gender;
        p.Nationality = r.Nationality.Trim();
        p.PassportNumber = r.PassportNumber.Trim().ToUpperInvariant();
        p.PassportExpiryDate = r.PassportExpiryDate;
        p.Address = r.Address?.Trim();
    }
}

public static class AircraftMappings
{
    public static readonly Expression<Func<Aircraft, AircraftDto>> ToDto = a => new AircraftDto
    {
        Id = a.Id,
        RegistrationNumber = a.RegistrationNumber,
        Airline = a.Airline,
        Manufacturer = a.Manufacturer,
        Model = a.Model,
        Capacity = a.Capacity,
        EconomySeats = a.EconomySeats,
        BusinessSeats = a.BusinessSeats,
        FirstClassSeats = a.FirstClassSeats,
        SeatsPerRow = a.SeatsPerRow,
        ManufactureYear = a.ManufactureYear,
        MaintenanceStatus = a.MaintenanceStatus,
        LastMaintenanceDate = a.LastMaintenanceDate,
        NextMaintenanceDate = a.NextMaintenanceDate
    };

    public static readonly Func<Aircraft, AircraftDto> ToDtoFunc = ToDto.Compile();

    public static void Apply(this Aircraft a, AircraftRequest r)
    {
        a.RegistrationNumber = r.RegistrationNumber.Trim().ToUpperInvariant();
        a.Manufacturer = r.Manufacturer.Trim();
        a.Model = r.Model.Trim();
        a.EconomySeats = r.EconomySeats;
        a.BusinessSeats = r.BusinessSeats;
        a.FirstClassSeats = r.FirstClassSeats;
        a.Capacity = r.EconomySeats + r.BusinessSeats + r.FirstClassSeats;
        a.SeatsPerRow = r.SeatsPerRow;
        a.ManufactureYear = r.ManufactureYear;
        a.MaintenanceStatus = r.MaintenanceStatus;
        a.LastMaintenanceDate = r.LastMaintenanceDate;
        a.NextMaintenanceDate = r.NextMaintenanceDate;
    }
}

public static class EmployeeMappings
{
    public static readonly Expression<Func<Employee, EmployeeDto>> ToDto = e => new EmployeeDto
    {
        Id = e.Id,
        EmployeeNumber = e.EmployeeNumber,
        FirstName = e.FirstName,
        LastName = e.LastName,
        Email = e.Email,
        PhoneNumber = e.PhoneNumber,
        Position = e.Position,
        HireDate = e.HireDate,
        Salary = e.Salary,
        Status = e.Status,
        DepartmentId = e.DepartmentId,
        DepartmentName = e.Department.Name
    };

    public static readonly Expression<Func<EmployeeShift, EmployeeShiftDto>> ShiftToDto = s => new EmployeeShiftDto
    {
        Id = s.Id,
        EmployeeId = s.EmployeeId,
        EmployeeName = s.Employee.FirstName + " " + s.Employee.LastName,
        DepartmentName = s.Employee.Department.Name,
        ShiftId = s.ShiftId,
        ShiftName = s.Shift.Name,
        WorkDate = s.WorkDate,
        StartTime = s.Shift.StartTime,
        EndTime = s.Shift.EndTime,
        Notes = s.Notes
    };

    public static void Apply(this Employee e, EmployeeRequest r)
    {
        e.EmployeeNumber = r.EmployeeNumber.Trim().ToUpperInvariant();
        e.FirstName = r.FirstName.Trim();
        e.LastName = r.LastName.Trim();
        e.Email = r.Email.Trim().ToLowerInvariant();
        e.PhoneNumber = r.PhoneNumber?.Trim();
        e.Position = r.Position.Trim();
        e.HireDate = r.HireDate;
        e.Salary = r.Salary;
        e.Status = r.Status;
        e.DepartmentId = r.DepartmentId;
    }
}

public static class BaggageMappings
{
    /// <summary>Liste görünümü (geçmiş hariç).</summary>
    public static readonly Expression<Func<Baggage, BaggageDto>> ToListDto = b => new BaggageDto
    {
        Id = b.Id,
        TrackingNumber = b.TrackingNumber,
        PassengerId = b.PassengerId,
        PassengerName = b.Passenger.FirstName + " " + b.Passenger.LastName,
        FlightId = b.FlightId,
        FlightNumber = b.Flight.FlightNumber,
        Route = b.Flight.DepartureAirport.IataCode + " → " + b.Flight.ArrivalAirport.IataCode,
        WeightKg = b.WeightKg,
        Description = b.Description,
        Status = b.Status,
        CurrentLocation = b.CurrentLocation,
        CreatedAt = b.CreatedAt
    };
}

public static class OperationMappings
{
    public static readonly Expression<Func<SecurityCheck, SecurityCheckDto>> SecurityToDto = s => new SecurityCheckDto
    {
        Id = s.Id,
        CheckType = s.CheckType,
        PassengerId = s.PassengerId,
        PassengerName = s.Passenger != null ? s.Passenger.FirstName + " " + s.Passenger.LastName : null,
        BaggageId = s.BaggageId,
        BaggageTrackingNumber = s.Baggage != null ? s.Baggage.TrackingNumber : null,
        FlightId = s.FlightId,
        FlightNumber = s.Flight != null ? s.Flight.FlightNumber : null,
        EmployeeId = s.EmployeeId,
        EmployeeName = s.Employee.FirstName + " " + s.Employee.LastName,
        CheckTime = s.CheckTime,
        Result = s.Result,
        Checkpoint = s.Checkpoint,
        Notes = s.Notes
    };

    public static readonly Expression<Func<LostItem, LostItemDto>> LostItemToDto = l => new LostItemDto
    {
        Id = l.Id,
        ReferenceCode = l.ReferenceCode,
        Type = l.Type,
        Category = l.Category,
        Description = l.Description,
        Color = l.Color,
        Location = l.Location,
        ReportedAt = l.ReportedAt,
        StorageLocation = l.StorageLocation,
        Status = l.Status,
        PassengerId = l.PassengerId,
        PassengerName = l.Passenger != null ? l.Passenger.FirstName + " " + l.Passenger.LastName : null,
        ReturnedAt = l.ReturnedAt,
        ClaimCount = l.Claims.Count
    };

    public static readonly Expression<Func<LostItemClaim, LostItemClaimDto>> ClaimToDto = c => new LostItemClaimDto
    {
        Id = c.Id,
        LostItemId = c.LostItemId,
        ReferenceCode = c.LostItem.ReferenceCode,
        ItemDescription = c.LostItem.Description,
        PassengerId = c.PassengerId,
        PassengerName = c.Passenger.FirstName + " " + c.Passenger.LastName,
        ClaimDate = c.ClaimDate,
        ProofDescription = c.ProofDescription,
        Status = c.Status,
        ResolvedAt = c.ResolvedAt,
        ResolutionNotes = c.ResolutionNotes
    };

    public static readonly Expression<Func<Payment, PaymentDto>> PaymentToDto = p => new PaymentDto
    {
        Id = p.Id,
        ReservationId = p.ReservationId,
        PnrCode = p.Reservation.PnrCode,
        PassengerName = p.Reservation.Passenger.FirstName + " " + p.Reservation.Passenger.LastName,
        Amount = p.Amount,
        Method = p.Method,
        Status = p.Status,
        TransactionReference = p.TransactionReference,
        PaidAt = p.PaidAt,
        RefundedAmount = p.RefundedAmount,
        RefundedAt = p.RefundedAt,
        RefundReason = p.RefundReason
    };

    public static readonly Expression<Func<Notification, NotificationDto>> NotificationToDto = n => new NotificationDto
    {
        Id = n.Id,
        Type = n.Type,
        Title = n.Title,
        Message = n.Message,
        IsRead = n.IsRead,
        CreatedAt = n.CreatedAt,
        FlightId = n.FlightId
    };

    public static readonly Expression<Func<Airport, AirportDto>> AirportToDto = a => new AirportDto
    {
        Id = a.Id,
        IataCode = a.IataCode,
        IcaoCode = a.IcaoCode,
        Name = a.Name,
        City = a.City,
        Country = a.Country,
        TimeZone = a.TimeZone,
        CountryCode = a.CountryCode,
        Latitude = a.Latitude,
        Longitude = a.Longitude,
        IsMajor = a.IsMajor
    };
}
