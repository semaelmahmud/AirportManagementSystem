using AirportManagement.Core.Enums;

namespace AirportManagement.Core.DTOs;

// ------------------------------ Değerlendirme ------------------------------
public record ReviewDto
{
    public int Id { get; init; }
    public int Rating { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string AuthorName { get; init; } = string.Empty;
    public string? AuthorEmail { get; init; }
    public string Language { get; init; } = "tr";
    public ReviewStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? ModeratorNote { get; init; }
}

public record ReviewSummaryDto
{
    public double Average { get; init; }
    public int Count { get; init; }
    /// <summary>Yıldız dağılımı: [1★, 2★, 3★, 4★, 5★]</summary>
    public IReadOnlyList<int> Distribution { get; init; } = [];
    public IReadOnlyList<ReviewDto> Latest { get; init; } = [];
}

public class CreateReviewRequest
{
    public int Rating { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public string Category { get; set; } = "Genel";
    public string AuthorName { get; set; } = string.Empty;
    public string? AuthorEmail { get; set; }
    public string Language { get; set; } = "tr";
}

public class ModerateReviewRequest
{
    public ReviewStatus Status { get; set; }
    public string? Note { get; set; }
}

// ------------------------------ Öneri / şikayet ------------------------------
public record FeedbackDto
{
    public int Id { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public FeedbackType Type { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? PnrCode { get; init; }
    public FeedbackStatus Status { get; init; }
    public string? Response { get; init; }
    public DateTime? RespondedAt { get; init; }
    public string? RespondedBy { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class CreateFeedbackRequest
{
    public FeedbackType Type { get; set; } = FeedbackType.Suggestion;
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PnrCode { get; set; }
    /// <summary>KVKK: iletişim bilgilerinin yalnızca bu başvuru için kullanılmasına onay.</summary>
    public bool AcceptPrivacyPolicy { get; set; }
}

public class RespondFeedbackRequest
{
    public FeedbackStatus Status { get; set; }
    public string? Response { get; set; }
}

// ------------------------------ Etkinlik (ziyaret / oturum) ------------------------------
public record ActivityDto
{
    public long Id { get; init; }
    public ActivityType Type { get; init; }
    public string? Path { get; init; }
    public string? UserEmail { get; init; }
    public string? UserName { get; init; }
    public string? VisitorHash { get; init; }
    public string? UserAgent { get; init; }
    public string? Language { get; init; }
    public string? Referrer { get; init; }
    public DateTime Timestamp { get; init; }
}

public record ActivityStatsDto
{
    public int VisitsToday { get; init; }
    public int UniqueVisitorsToday { get; init; }
    public int LoginsToday { get; init; }
    public int FailedLoginsToday { get; init; }
    public int RegistrationsToday { get; init; }
    public IReadOnlyList<ChartPointDto> VisitsLast7Days { get; init; } = [];
    public IReadOnlyList<ActivityDto> Latest { get; init; } = [];
}

public class VisitRequest
{
    public string? Path { get; set; }
    public string? Referrer { get; set; }
    public string? Language { get; set; }
    /// <summary>Web sunucusunun ilettiği gerçek istemci IP'si (yalnızca özetlenir, saklanmaz).</summary>
    public string? ClientIp { get; set; }
    public string? UserAgent { get; set; }
    public string? UserEmail { get; set; }
    public string? UserName { get; set; }
}

// ------------------------------ Yapay zekâ asistanı ------------------------------
public class AssistantMessage
{
    /// <summary>"user" veya "assistant"</summary>
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}

public class AssistantRequest
{
    public List<AssistantMessage> Messages { get; set; } = [];
    public string Language { get; set; } = "tr";
    public string? Page { get; set; }
}

public record AssistantReplyDto
{
    public string Reply { get; init; } = string.Empty;
    /// <summary>"ai" (Claude) veya "faq" (yerleşik bilgi bankası)</summary>
    public string Source { get; init; } = "faq";
    public IReadOnlyList<string> Suggestions { get; init; } = [];
    public IReadOnlyList<AssistantLinkDto> Links { get; init; } = [];
}

public record AssistantLinkDto(string Text, string Url);
