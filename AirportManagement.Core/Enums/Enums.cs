namespace AirportManagement.Core.Enums;

// =====================================================================
// SİSTEMDEKİ TÜM DURUM (ENUM) TÜRLERİ
// Enum'lar veritabanında sayı (int) olarak saklanır.
// Sayıları AÇIKÇA yazıyoruz: ileride sıra değişse bile eski kayıtlar bozulmaz.
// =====================================================================

/// <summary>Uçuş durumu. Veritabanındaki FlightStatuses tablosu bu değerlerle doldurulur.</summary>
public enum FlightStatus
{
    Planned = 1,
    Scheduled = 2,
    Boarding = 3,
    Departed = 4,
    Arrived = 5,
    Delayed = 6,
    Cancelled = 7
}

/// <summary>Bagaj durumu (bagajın yolculuk boyunca geçtiği aşamalar).</summary>
public enum BaggageStatus
{
    Registered = 1,
    CheckedIn = 2,
    SecurityChecked = 3,
    Loaded = 4,
    InTransit = 5,
    Delivered = 6,
    Lost = 7,
    Damaged = 8
}

public enum ReservationStatus
{
    Pending = 1,     // Ödeme bekleniyor
    Confirmed = 2,   // Ödendi, biletler kesildi
    Cancelled = 3,
    Completed = 4    // Uçuş gerçekleşti
}

public enum TicketStatus
{
    Reserved = 1,    // Rezervasyon var, ödeme bekleniyor
    Issued = 2,      // Ödendi, bilet geçerli
    CheckedIn = 3,
    Boarded = 4,
    Cancelled = 5,
    Refunded = 6
}

public enum SeatClass
{
    Economy = 1,
    Business = 2,
    First = 3
}

public enum PaymentStatus
{
    Pending = 1,
    Completed = 2,
    Failed = 3,
    Refunded = 4,
    PartiallyRefunded = 5
}

/// <summary>Ödeme yöntemi. Gerçek ödeme altyapısı YOKTUR; sistem ödemeyi simüle eder.</summary>
public enum PaymentMethod
{
    CreditCard = 1,
    DebitCard = 2,
    BankTransfer = 3,
    Cash = 4
}

public enum GateStatus
{
    Available = 1,
    Occupied = 2,
    Maintenance = 3,
    Closed = 4
}

public enum MaintenanceStatus
{
    Operational = 1,
    ScheduledMaintenance = 2,
    InMaintenance = 3,
    OutOfService = 4
}

public enum EmploymentStatus
{
    Active = 1,
    OnLeave = 2,
    Suspended = 3,
    Terminated = 4
}

public enum SecurityCheckType
{
    Passenger = 1,
    Baggage = 2
}

public enum SecurityCheckResult
{
    Passed = 1,
    ManualInspection = 2,
    Failed = 3
}

public enum LostItemType
{
    Lost = 1,   // Yolcu "kaybettim" diye bildirdi
    Found = 2   // Personel bir eşya buldu
}

public enum LostItemStatus
{
    Open = 1,       // Kayıt açık
    Matched = 2,    // Kayıp ve bulunan eşya eşleşti
    Claimed = 3,    // Sahiplik talebi var
    Returned = 4,   // Sahibine teslim edildi
    Disposed = 5    // Süre doldu, imha/bağış
}

public enum ClaimStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public enum NotificationType
{
    FlightDelay = 1,
    FlightCancellation = 2,
    Reservation = 3,
    Payment = 4,
    CheckIn = 5,
    Baggage = 6,
    Admin = 7,
    GateChange = 8,
    Feedback = 9,
    Review = 10,
    Security = 11,
    Activity = 12
}

/// <summary>Yolcu değerlendirmesi moderasyon durumu (yayımlanmadan önce onay).</summary>
public enum ReviewStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public enum FeedbackType
{
    Suggestion = 1,   // Öneri
    Complaint = 2,    // Şikayet
    Thanks = 3,       // Teşekkür
    Question = 4      // Soru
}

public enum FeedbackStatus
{
    New = 1,
    InProgress = 2,
    Resolved = 3,
    Closed = 4
}

/// <summary>Site / uygulama etkinlikleri (ziyaret ve oturum olayları).</summary>
public enum ActivityType
{
    Visit = 1,
    Login = 2,
    LoginFailed = 3,
    Register = 4,
    Logout = 5
}
