using AirportManagement.Core.Entities.Common;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Entities;

// =====================================================================
// OPERASYON: Bagaj, bagaj hareketleri, güvenlik, kayıp eşya, bildirim, işlem kaydı
// =====================================================================

public class Baggage : BaseEntity
{
    /// <summary>Bagaj etiketi takip numarası (örn. LUX-48213). Benzersiz.</summary>
    public string TrackingNumber { get; set; } = string.Empty;

    public int PassengerId { get; set; }
    public Passenger Passenger { get; set; } = null!;

    public int FlightId { get; set; }
    public Flight Flight { get; set; } = null!;

    public int? TicketId { get; set; }
    public Ticket? Ticket { get; set; }

    /// <summary>Kilogram. Veritabanında 0 &lt; ağırlık &lt;= 50 kontrolü vardır.</summary>
    public decimal WeightKg { get; set; }
    public string? Description { get; set; }
    public BaggageStatus Status { get; set; } = BaggageStatus.Registered;
    public string CurrentLocation { get; set; } = string.Empty;

    public ICollection<BaggageTracking> TrackingHistory { get; set; } = new List<BaggageTracking>();
}

/// <summary>Bagaj hareket geçmişi: her durum değişikliği bir satır olarak eklenir (silinmez).</summary>
public class BaggageTracking : BaseEntity
{
    public int BaggageId { get; set; }
    public Baggage Baggage { get; set; } = null!;

    public BaggageStatus Status { get; set; }
    public string Location { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string? Notes { get; set; }

    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
}

public class SecurityCheck : BaseEntity
{
    public SecurityCheckType CheckType { get; set; }

    /// <summary>Yolcu kontrolüyse dolu.</summary>
    public int? PassengerId { get; set; }
    public Passenger? Passenger { get; set; }

    /// <summary>Bagaj kontrolüyse dolu. (Veritabanında: ikisinden en az biri dolu olmalı.)</summary>
    public int? BaggageId { get; set; }
    public Baggage? Baggage { get; set; }

    public int? FlightId { get; set; }
    public Flight? Flight { get; set; }

    /// <summary>Kontrolü yapan güvenlik görevlisi.</summary>
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateTime CheckTime { get; set; }
    public SecurityCheckResult Result { get; set; }
    public string? Checkpoint { get; set; }
    public string? Notes { get; set; }
}

public class LostItem : BaseEntity
{
    /// <summary>Kayıt kodu (örn. LF-2026-00042). Benzersiz.</summary>
    public string ReferenceCode { get; set; } = string.Empty;
    public LostItemType Type { get; set; }
    public string Category { get; set; } = string.Empty;   // Elektronik, Çanta, Giysi...
    public string Description { get; set; } = string.Empty;
    public string? Color { get; set; }

    /// <summary>Kaybedildiği / bulunduğu yer.</summary>
    public string Location { get; set; } = string.Empty;

    /// <summary>Kayıp bildirimi tarihi veya bulunma tarihi.</summary>
    public DateTime ReportedAt { get; set; }

    /// <summary>Bulunan eşyanın şu an saklandığı yer (Kayıp Eşya Ofisi raf no vb.).</summary>
    public string? StorageLocation { get; set; }
    public LostItemStatus Status { get; set; } = LostItemStatus.Open;

    public int? PassengerId { get; set; }          // Kayıp bildirimi yapan yolcu
    public Passenger? Passenger { get; set; }
    public int? FoundByEmployeeId { get; set; }    // Eşyayı bulan personel
    public Employee? FoundByEmployee { get; set; }

    public DateTime? ReturnedAt { get; set; }

    public ICollection<LostItemClaim> Claims { get; set; } = new List<LostItemClaim>();
}

/// <summary>Sahiplik talebi: Bir yolcu "bu eşya benim" der, personel onaylar ya da reddeder.</summary>
public class LostItemClaim : BaseEntity
{
    public int LostItemId { get; set; }
    public LostItem LostItem { get; set; } = null!;

    public int PassengerId { get; set; }
    public Passenger Passenger { get; set; } = null!;

    public DateTime ClaimDate { get; set; }
    public string ProofDescription { get; set; } = string.Empty;
    public ClaimStatus Status { get; set; } = ClaimStatus.Pending;

    public DateTime? ResolvedAt { get; set; }
    public int? ResolvedByEmployeeId { get; set; }
    public Employee? ResolvedByEmployee { get; set; }
    public string? ResolutionNotes { get; set; }
}

public class Notification : BaseEntity
{
    /// <summary>Belirli bir kullanıcıya gidiyorsa dolu (Users tablosu).</summary>
    public int? UserId { get; set; }

    /// <summary>Bir role toplu bildirim ise rol adı (örn. "Administrator"). İkisi de boşsa herkese açık duyurudur.</summary>
    public string? TargetRole { get; set; }

    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    public int? FlightId { get; set; }
    public Flight? Flight { get; set; }
}

/// <summary>
/// İşlem geçmişi (AuditLogs). Kritik işlemler burada saklanır.
/// BaseEntity'den türemez: denetim kayıtları ASLA silinmez ve güncellenmez.
/// Not: Parola, token gibi hassas veriler bu tabloya yazılmaz.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;       // Create, Update, Delete, Login, Cancel...
    public string EntityName { get; set; } = string.Empty;   // Flight, Reservation...
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime Timestamp { get; set; }
}
