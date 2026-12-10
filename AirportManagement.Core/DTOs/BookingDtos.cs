using AirportManagement.Core.Enums;

namespace AirportManagement.Core.DTOs;

// ------------------------------ Yolcu ------------------------------
public record PassengerDto
{
    public int Id { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}";
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public DateOnly DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string Nationality { get; init; } = string.Empty;
    public string PassportNumber { get; init; } = string.Empty;
    public DateOnly PassportExpiryDate { get; init; }
    public string? Address { get; init; }
    public bool HasUserAccount { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class PassengerRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string Nationality { get; set; } = string.Empty;
    public string PassportNumber { get; set; } = string.Empty;
    public DateOnly PassportExpiryDate { get; set; }
    public string? Address { get; set; }
}

public record PassengerHistoryDto
{
    public PassengerDto Passenger { get; init; } = new();
    public IReadOnlyList<ReservationSummaryDto> Reservations { get; init; } = [];
    public IReadOnlyList<TicketDto> Tickets { get; init; } = [];
}

// ------------------------------ Rezervasyon ------------------------------
public class ReservationPassengerRequest
{
    public int PassengerId { get; set; }
    public SeatClass SeatClass { get; set; } = SeatClass.Economy;
    /// <summary>İsteğe bağlı. Boş bırakılırsa koltuk check-in sırasında atanır.</summary>
    public string? SeatNumber { get; set; }
}

public class CreateReservationRequest
{
    public int FlightId { get; set; }
    /// <summary>Rezervasyonu yapan (iletişim) yolcu.</summary>
    public int PassengerId { get; set; }
    /// <summary>Bilet kesilecek yolcular. Boşsa yalnızca PassengerId için tek bilet kesilir.</summary>
    public List<ReservationPassengerRequest> Passengers { get; set; } = [];
    public string? Notes { get; set; }
}

public class SeatChangeRequest
{
    public int TicketId { get; set; }
    public string SeatNumber { get; set; } = string.Empty;
}

public class UpdateReservationRequest
{
    public string? Notes { get; set; }
    public List<SeatChangeRequest> SeatChanges { get; set; } = [];
}

public class CancelReservationRequest
{
    public string? Reason { get; set; }
}

public record ReservationSummaryDto
{
    public int Id { get; init; }
    public string PnrCode { get; init; } = string.Empty;
    public string FlightNumber { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public DateTime ScheduledDeparture { get; init; }
    public ReservationStatus Status { get; init; }
    public decimal TotalAmount { get; init; }
    public int TicketCount { get; init; }
}

public record ReservationDto
{
    public int Id { get; init; }
    public string PnrCode { get; init; } = string.Empty;
    public int PassengerId { get; init; }
    public string PassengerName { get; init; } = string.Empty;
    public string PassengerEmail { get; init; } = string.Empty;
    public int FlightId { get; init; }
    public string FlightNumber { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public DateTime ScheduledDeparture { get; init; }
    public DateTime ReservationDate { get; init; }
    public ReservationStatus Status { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal OutstandingAmount => Math.Max(0, TotalAmount - PaidAmount);
    public string? Notes { get; init; }
    public IReadOnlyList<TicketDto> Tickets { get; init; } = [];
}

// ------------------------------ Bilet ------------------------------
public record TicketDto
{
    public int Id { get; init; }
    public string TicketNumber { get; init; } = string.Empty;
    public int ReservationId { get; init; }
    public string PnrCode { get; init; } = string.Empty;
    public int PassengerId { get; init; }
    public string PassengerName { get; init; } = string.Empty;
    public int FlightId { get; init; }
    public string FlightNumber { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public DateTime ScheduledDeparture { get; init; }
    public string? SeatNumber { get; init; }
    public SeatClass SeatClass { get; init; }
    public decimal Price { get; init; }
    public TicketStatus Status { get; init; }
    public bool IsCheckedIn { get; init; }
}

// ------------------------------ Check-in ------------------------------
/// <summary>
/// Check-in iki yolla yapılabilir:
///  1) PNR kodu + soyad (online check-in)
///  2) Bilet numarası (gişe)
/// </summary>
public class CheckInRequest
{
    public string? PnrCode { get; set; }
    public string? LastName { get; set; }
    public string? TicketNumber { get; set; }
    /// <summary>Birden fazla bilet varsa hangisi (boşsa ilk uygun bilet).</summary>
    public int? TicketId { get; set; }
    public string? PreferredSeat { get; set; }
    public bool IsOnline { get; set; } = true;
}

public record BoardingPassDto
{
    public int CheckInId { get; init; }
    public string BoardingPassNumber { get; init; } = string.Empty;
    public string TicketNumber { get; init; } = string.Empty;
    public string PnrCode { get; init; } = string.Empty;
    public string PassengerName { get; init; } = string.Empty;
    public string FlightNumber { get; init; } = string.Empty;
    public string Airline { get; init; } = string.Empty;
    public string DepartureCode { get; init; } = string.Empty;
    public string DepartureCity { get; init; } = string.Empty;
    public string ArrivalCode { get; init; } = string.Empty;
    public string ArrivalCity { get; init; } = string.Empty;
    public DateTime ScheduledDeparture { get; init; }
    public DateTime BoardingTime { get; init; }
    public string SeatNumber { get; init; } = string.Empty;
    public SeatClass SeatClass { get; init; }
    public string? GateNumber { get; init; }
    public string? TerminalCode { get; init; }
    public int BoardingGroup { get; init; }
    public string QrCodeData { get; init; } = string.Empty;
    public DateTime CheckInTime { get; init; }
}

// ------------------------------ Ödeme (simülasyon) ------------------------------
public class CreatePaymentRequest
{
    public int ReservationId { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.CreditCard;
}

public class RefundRequest
{
    /// <summary>Boşsa ödemenin iade edilmemiş tamamı iade edilir.</summary>
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public record PaymentDto
{
    public int Id { get; init; }
    public int ReservationId { get; init; }
    public string PnrCode { get; init; } = string.Empty;
    public string PassengerName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public PaymentStatus Status { get; init; }
    public string TransactionReference { get; init; } = string.Empty;
    public DateTime? PaidAt { get; init; }
    public decimal RefundedAmount { get; init; }
    public DateTime? RefundedAt { get; init; }
    public string? RefundReason { get; init; }
}
