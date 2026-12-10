using AirportManagement.Core.Entities.Common;
using AirportManagement.Core.Enums;

namespace AirportManagement.Core.Entities;

/// <summary>Yolcu değerlendirmesi (1–5 yıldız + yorum). Yönetici onayından sonra sitede yayımlanır.</summary>
public class Review : BaseEntity
{
    public int Rating { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    /// <summary>Değerlendirilen hizmet: Genel, Check-in, Bagaj, Güvenlik, Web sitesi, Personel...</summary>
    public string Category { get; set; } = "Genel";
    public string AuthorName { get; set; } = string.Empty;
    public string? AuthorEmail { get; set; }
    public int? UserId { get; set; }
    public string Language { get; set; } = "tr";
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public DateTime? ModeratedAt { get; set; }
    public string? ModeratorNote { get; set; }
}

/// <summary>Öneri / şikayet / teşekkür / soru kaydı. Takip numarasıyla izlenir, yönetici yanıtlar.</summary>
public class Feedback : BaseEntity
{
    /// <summary>Takip numarası, örn. OS-2026-48213</summary>
    public string ReferenceNumber { get; set; } = string.Empty;
    public FeedbackType Type { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PnrCode { get; set; }
    public int? UserId { get; set; }
    public FeedbackStatus Status { get; set; } = FeedbackStatus.New;
    public string? Response { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedBy { get; set; }
}

/// <summary>
/// Ziyaret ve oturum olayları (kim girdi, kim giriş yaptı). KVKK: IP adresi saklanmaz,
/// yalnızca tuzlanmış SHA-256 özeti (aynı ziyaretçiyi tanımak için) tutulur.
/// </summary>
public class ActivityLog
{
    public long Id { get; set; }
    public ActivityType Type { get; set; }
    public string? Path { get; set; }
    public string? UserEmail { get; set; }
    public string? UserName { get; set; }
    public string? VisitorHash { get; set; }
    public string? UserAgent { get; set; }
    public string? Language { get; set; }
    public string? Referrer { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
