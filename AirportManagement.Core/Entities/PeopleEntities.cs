using AirportManagement.Core.Entities.Common;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Entities;

// =====================================================================
// İNSANLAR: Yolcular, personel, departmanlar ve vardiyalar
// =====================================================================

/// <summary>Yolcu. Bir kullanıcı hesabına (Users tablosu) bağlı olabilir ya da gişeden kaydedilmiş olabilir.</summary>
public class Passenger : BaseEntity
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string Nationality { get; set; } = string.Empty;

    // Pasaport bilgileri
    public string PassportNumber { get; set; } = string.Empty;
    public DateOnly PassportExpiryDate { get; set; }
    public string? Address { get; set; }

    /// <summary>Web sitesinden kayıt olduysa kullanıcı hesabının Id'si (Users tablosu). Gişe kaydında boş.</summary>
    public int? UserId { get; set; }

    // KVKK: Kişisel verilerin işlenmesine açık rıza ve ticari ileti izni (ne zaman verildiği saklanır)
    public DateTime? PrivacyConsentAt { get; set; }
    public bool MarketingConsent { get; set; }

    public string FullName => $"{FirstName} {LastName}";

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<Baggage> Baggages { get; set; } = new List<Baggage>();
}

public class Department : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

/// <summary>Havalimanı personeli.</summary>
public class Employee : BaseEntity
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    /// <summary>Görev / unvan (örn. "Check-in Memuru").</summary>
    public string Position { get; set; } = string.Empty;
    public DateOnly HireDate { get; set; }
    public decimal Salary { get; set; }
    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    /// <summary>Sisteme giriş yapabilen personelin kullanıcı hesabı (Users tablosu).</summary>
    public int? UserId { get; set; }

    public string FullName => $"{FirstName} {LastName}";

    public ICollection<EmployeeShift> ShiftAssignments { get; set; } = new List<EmployeeShift>();
}

/// <summary>Vardiya tanımı (örn. Sabah 06:00–14:00).</summary>
public class Shift : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public ICollection<EmployeeShift> Assignments { get; set; } = new List<EmployeeShift>();
}

/// <summary>
/// Destek tablosu: Hangi personel hangi gün hangi vardiyada çalışıyor.
/// (Personel ↔ Vardiya arasındaki çoka-çok ilişkiyi tarih bilgisiyle çözer.)
/// </summary>
public class EmployeeShift : BaseEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int ShiftId { get; set; }
    public Shift Shift { get; set; } = null!;
    public DateOnly WorkDate { get; set; }
    public string? Notes { get; set; }
}
