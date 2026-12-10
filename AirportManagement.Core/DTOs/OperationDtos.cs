using AirportManagement.Core.Enums;

namespace AirportManagement.Core.DTOs;

// ------------------------------ Bagaj ------------------------------
public class RegisterBaggageRequest
{
    public int TicketId { get; set; }
    public decimal WeightKg { get; set; }
    public string? Description { get; set; }
}

public class UpdateBaggageStatusRequest
{
    public BaggageStatus Status { get; set; }
    public string Location { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public record BaggageTrackingDto
{
    public BaggageStatus Status { get; init; }
    public string Location { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
    public string? Notes { get; init; }
}

public record BaggageDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public int PassengerId { get; init; }
    public string PassengerName { get; init; } = string.Empty;
    public int FlightId { get; init; }
    public string FlightNumber { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public decimal WeightKg { get; init; }
    public string? Description { get; init; }
    public BaggageStatus Status { get; init; }
    public string CurrentLocation { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public IReadOnlyList<BaggageTrackingDto> History { get; init; } = [];
}

// ------------------------------ Terminal & kapı ------------------------------
public record TerminalDto
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsInternational { get; init; }
    public bool IsActive { get; init; }
    public int GateCount { get; init; }
}

public class TerminalRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsInternational { get; set; }
    public bool IsActive { get; set; } = true;
}

public record GateDto
{
    public int Id { get; init; }
    public string GateNumber { get; init; } = string.Empty;
    public int TerminalId { get; init; }
    public string TerminalCode { get; init; } = string.Empty;
    public GateStatus Status { get; init; }
    /// <summary>Kapıda şu an / sıradaki uçuş.</summary>
    public string? CurrentFlightNumber { get; init; }
    public DateTime? CurrentFlightDeparture { get; init; }
}

public class GateRequest
{
    public string GateNumber { get; set; } = string.Empty;
    public int TerminalId { get; set; }
    public GateStatus Status { get; set; } = GateStatus.Available;
}

// ------------------------------ Personel ------------------------------
public record DepartmentDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int EmployeeCount { get; init; }
}

public class DepartmentRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public record EmployeeDto
{
    public int Id { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}";
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string Position { get; init; } = string.Empty;
    public DateOnly HireDate { get; init; }
    public decimal Salary { get; init; }
    public EmploymentStatus Status { get; init; }
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
}

public class EmployeeRequest
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Position { get; set; } = string.Empty;
    public DateOnly HireDate { get; set; }
    public decimal Salary { get; set; }
    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;
    public int DepartmentId { get; set; }
}

public record ShiftDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
}

public class ShiftRequest
{
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

public record EmployeeShiftDto
{
    public int Id { get; init; }
    public int EmployeeId { get; init; }
    public string EmployeeName { get; init; } = string.Empty;
    public string DepartmentName { get; init; } = string.Empty;
    public int ShiftId { get; init; }
    public string ShiftName { get; init; } = string.Empty;
    public DateOnly WorkDate { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
    public string? Notes { get; init; }
}

public class AssignShiftRequest
{
    public int EmployeeId { get; set; }
    public int ShiftId { get; set; }
    public DateOnly WorkDate { get; set; }
    public string? Notes { get; set; }
}

// ------------------------------ Güvenlik ------------------------------
public record SecurityCheckDto
{
    public int Id { get; init; }
    public SecurityCheckType CheckType { get; init; }
    public int? PassengerId { get; init; }
    public string? PassengerName { get; init; }
    public int? BaggageId { get; init; }
    public string? BaggageTrackingNumber { get; init; }
    public int? FlightId { get; init; }
    public string? FlightNumber { get; init; }
    public int EmployeeId { get; init; }
    public string EmployeeName { get; init; } = string.Empty;
    public DateTime CheckTime { get; init; }
    public SecurityCheckResult Result { get; init; }
    public string? Checkpoint { get; init; }
    public string? Notes { get; init; }
}

public class CreateSecurityCheckRequest
{
    public SecurityCheckType CheckType { get; set; }
    public int? PassengerId { get; set; }
    public int? BaggageId { get; set; }
    public int? FlightId { get; set; }
    public int EmployeeId { get; set; }
    public SecurityCheckResult Result { get; set; }
    public string? Checkpoint { get; set; }
    public string? Notes { get; set; }
}

// ------------------------------ Kayıp eşya ------------------------------
public record LostItemDto
{
    public int Id { get; init; }
    public string ReferenceCode { get; init; } = string.Empty;
    public LostItemType Type { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Color { get; init; }
    public string Location { get; init; } = string.Empty;
    public DateTime ReportedAt { get; init; }
    public string? StorageLocation { get; init; }
    public LostItemStatus Status { get; init; }
    public int? PassengerId { get; init; }
    public string? PassengerName { get; init; }
    public DateTime? ReturnedAt { get; init; }
    public int ClaimCount { get; init; }
}

public class CreateLostItemRequest
{
    public LostItemType Type { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Color { get; set; }
    public string Location { get; set; } = string.Empty;
    public DateTime? ReportedAt { get; set; }
    public string? StorageLocation { get; set; }
    public int? PassengerId { get; set; }
    public int? FoundByEmployeeId { get; set; }
}

public class UpdateLostItemStatusRequest
{
    public LostItemStatus Status { get; set; }
    public string? StorageLocation { get; set; }
}

public record LostItemClaimDto
{
    public int Id { get; init; }
    public int LostItemId { get; init; }
    public string ReferenceCode { get; init; } = string.Empty;
    public string ItemDescription { get; init; } = string.Empty;
    public int PassengerId { get; init; }
    public string PassengerName { get; init; } = string.Empty;
    public DateTime ClaimDate { get; init; }
    public string ProofDescription { get; init; } = string.Empty;
    public ClaimStatus Status { get; init; }
    public DateTime? ResolvedAt { get; init; }
    public string? ResolutionNotes { get; init; }
}

public class CreateClaimRequest
{
    public int LostItemId { get; set; }
    public int PassengerId { get; set; }
    public string ProofDescription { get; set; } = string.Empty;
}

public class ResolveClaimRequest
{
    public bool Approve { get; set; }
    public string? Notes { get; set; }
    public int? EmployeeId { get; set; }
}

// ------------------------------ Bildirim ------------------------------
public record NotificationDto
{
    public int Id { get; init; }
    public NotificationType Type { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public bool IsRead { get; init; }
    public DateTime CreatedAt { get; init; }
    public int? FlightId { get; init; }
}

public class CreateNotificationRequest
{
    public int? UserId { get; set; }
    public string? TargetRole { get; set; }
    public NotificationType Type { get; set; } = NotificationType.Admin;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int? FlightId { get; set; }
}
