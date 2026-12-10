using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Services;

// =====================================================================
// DEĞERLENDİRMELER
// =====================================================================
public class ReviewService(IApplicationDbContext db, IOwnerNotifier notifier) : IReviewService
{
    private static readonly Expression<Func<Review, ReviewDto>> ToDto = r => new ReviewDto
    {
        Id = r.Id, Rating = r.Rating, Title = r.Title, Comment = r.Comment, Category = r.Category,
        AuthorName = r.AuthorName, AuthorEmail = r.AuthorEmail, Language = r.Language, Status = r.Status,
        CreatedAt = r.CreatedAt, ModeratorNote = r.ModeratorNote
    };

    public async Task<ReviewSummaryDto> GetPublicAsync(int take, CancellationToken ct = default)
    {
        var approved = db.Reviews.AsNoTracking().Where(r => r.Status == ReviewStatus.Approved);
        var counts = await approved.GroupBy(r => r.Rating).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var total = counts.Sum(c => c.Count);
        var latest = await approved.OrderByDescending(r => r.CreatedAt).Take(Math.Clamp(take, 1, 50)).Select(ToDto).ToListAsync(ct);
        // Yayımlanan yorumlarda e-posta gizlenir (KVKK)
        latest = latest.Select(r => r with { AuthorEmail = null, ModeratorNote = null }).ToList();
        return new ReviewSummaryDto
        {
            Count = total,
            Average = total == 0 ? 0 : Math.Round(counts.Sum(c => c.Key * c.Count) / (double)total, 2),
            Distribution = Enumerable.Range(1, 5).Select(star => counts.FirstOrDefault(c => c.Key == star)?.Count ?? 0).ToList(),
            Latest = latest
        };
    }

    public Task<PagedResult<ReviewDto>> SearchAsync(ReviewStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Reviews.AsNoTracking();
        if (status is { } s) q = q.Where(r => r.Status == s);
        return q.OrderByDescending(r => r.CreatedAt).Select(ToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<ReviewDto> CreateAsync(CreateReviewRequest request, int? userId, CancellationToken ct = default)
    {
        var review = new Review
        {
            Rating = request.Rating, Title = request.Title.Trim(), Comment = request.Comment.Trim(),
            Category = string.IsNullOrWhiteSpace(request.Category) ? "Genel" : request.Category.Trim(),
            AuthorName = request.AuthorName.Trim(), AuthorEmail = request.AuthorEmail?.Trim().ToLowerInvariant(),
            UserId = userId, Language = string.IsNullOrWhiteSpace(request.Language) ? "tr" : request.Language[..Math.Min(5, request.Language.Length)],
            // Oturum açmış kullanıcıların 4-5 yıldızlı yorumları otomatik yayımlanır; diğerleri onay bekler
            Status = ReviewStatus.Pending
        };
        db.Reviews.Add(review);
        await db.SaveChangesAsync(ct);
        notifier.Notify(NotificationType.Review, $"Yeni değerlendirme: {new string('★', review.Rating)}{new string('☆', 5 - review.Rating)}",
            $"{review.AuthorName} · {review.Category} · \"{Short(review.Title, 60)}\" — onay bekliyor.");
        return await db.Reviews.AsNoTracking().Where(r => r.Id == review.Id).Select(ToDto).FirstAsync(ct);
    }

    public async Task<ReviewDto> ModerateAsync(int id, ModerateReviewRequest request, CancellationToken ct = default)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Değerlendirme", id);
        review.Status = request.Status;
        review.ModeratorNote = request.Note?.Trim();
        review.ModeratedAt = DateTime.Now;
        await db.SaveChangesAsync(ct);
        return await db.Reviews.AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstAsync(ct);
    }

    internal static string Short(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

// =====================================================================
// ÖNERİ / ŞİKAYET
// =====================================================================
public class FeedbackService(IApplicationDbContext db, IOwnerNotifier notifier) : IFeedbackService
{
    private static readonly Expression<Func<Feedback, FeedbackDto>> ToDto = f => new FeedbackDto
    {
        Id = f.Id, ReferenceNumber = f.ReferenceNumber, Type = f.Type, Subject = f.Subject, Message = f.Message,
        Name = f.Name, Email = f.Email, Phone = f.Phone, PnrCode = f.PnrCode, Status = f.Status, Response = f.Response,
        RespondedAt = f.RespondedAt, RespondedBy = f.RespondedBy, CreatedAt = f.CreatedAt
    };

    public static string TypeText(FeedbackType t) => t switch
    {
        FeedbackType.Complaint => "Şikayet", FeedbackType.Thanks => "Teşekkür", FeedbackType.Question => "Soru", _ => "Öneri"
    };

    public async Task<FeedbackDto> CreateAsync(CreateFeedbackRequest request, int? userId, CancellationToken ct = default)
    {
        if (!request.AcceptPrivacyPolicy) throw new BusinessRuleException("Başvuru için KVKK aydınlatma metnini onaylamanız gerekir.");
        string reference;
        do reference = $"OS-{DateTime.Now:yyyy}-{RandomNumberGenerator.GetInt32(10000, 99999)}";
        while (await db.Feedbacks.AnyAsync(f => f.ReferenceNumber == reference, ct));

        var fb = new Feedback
        {
            ReferenceNumber = reference, Type = request.Type, Subject = request.Subject.Trim(), Message = request.Message.Trim(),
            Name = request.Name.Trim(), Email = request.Email.Trim().ToLowerInvariant(), Phone = request.Phone?.Trim(),
            PnrCode = string.IsNullOrWhiteSpace(request.PnrCode) ? null : request.PnrCode.Trim().ToUpperInvariant(), UserId = userId
        };
        db.Feedbacks.Add(fb);
        await db.SaveChangesAsync(ct);
        notifier.Notify(NotificationType.Feedback, $"Yeni {TypeText(fb.Type).ToLowerInvariant()}: {fb.ReferenceNumber}",
            $"{fb.Name} <{fb.Email}> · {ReviewService.Short(fb.Subject, 80)}");
        return await db.Feedbacks.AsNoTracking().Where(f => f.Id == fb.Id).Select(ToDto).FirstAsync(ct);
    }

    public async Task<FeedbackDto> TrackAsync(string referenceNumber, string email, CancellationToken ct = default)
    {
        var r = (referenceNumber ?? "").Trim().ToUpperInvariant(); var e = (email ?? "").Trim().ToLowerInvariant();
        return await db.Feedbacks.AsNoTracking().Where(f => f.ReferenceNumber == r && f.Email == e).Select(ToDto).FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException("Başvuru", r);
    }

    public Task<PagedResult<FeedbackDto>> SearchAsync(FeedbackType? type, FeedbackStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Feedbacks.AsNoTracking();
        if (type is { } t) q = q.Where(f => f.Type == t);
        if (status is { } s) q = q.Where(f => f.Status == s);
        return q.OrderBy(f => f.Status).ThenByDescending(f => f.CreatedAt).Select(ToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<FeedbackDto> RespondAsync(int id, RespondFeedbackRequest request, string respondedBy, CancellationToken ct = default)
    {
        var fb = await db.Feedbacks.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Başvuru", id);
        fb.Status = request.Status;
        if (!string.IsNullOrWhiteSpace(request.Response))
        {
            fb.Response = request.Response.Trim();
            fb.RespondedAt = DateTime.Now;
            fb.RespondedBy = respondedBy;
        }
        await db.SaveChangesAsync(ct);
        return await db.Feedbacks.AsNoTracking().Where(f => f.Id == id).Select(ToDto).FirstAsync(ct);
    }
}

// =====================================================================
// ZİYARET VE OTURUM ETKİNLİKLERİ
// =====================================================================
public class ActivityService(IApplicationDbContext db, IOwnerNotifier notifier) : IActivityService
{
    private static readonly Expression<Func<ActivityLog, ActivityDto>> ToDto = a => new ActivityDto
    {
        Id = a.Id, Type = a.Type, Path = a.Path, UserEmail = a.UserEmail, UserName = a.UserName, VisitorHash = a.VisitorHash,
        UserAgent = a.UserAgent, Language = a.Language, Referrer = a.Referrer, Timestamp = a.Timestamp
    };

    /// <summary>IP adresi saklanmaz: günlük tuzla SHA-256 özeti alınır (aynı gün aynı ziyaretçiyi tanır, kişiyi tanımlamaz).</summary>
    public static string? Hash(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return null;
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"ams|{DateTime.Today:yyyyMMdd}|{ip.Trim()}"));
        return Convert.ToHexString(bytes)[..16];
    }

    private static string? Cut(string? s, int n) => string.IsNullOrWhiteSpace(s) ? null : s.Length <= n ? s : s[..n];

    public static string Device(string? ua) => ua is null ? "Bilinmiyor"
        : ua.Contains("iPhone") || ua.Contains("iPad") ? "iPhone/iPad"
        : ua.Contains("Android") ? "Android"
        : ua.Contains("Windows") ? "Windows"
        : ua.Contains("Mac OS") ? "Mac" : ua.Contains("Linux") ? "Linux" : "Diğer";

    public async Task RecordVisitAsync(VisitRequest request, CancellationToken ct = default)
    {
        var hash = Hash(request.ClientIp);
        var since = DateTime.Now.AddHours(-6);
        // Aynı ziyaretçi için 6 saatte bir bildirim (gereksiz bildirim yağmurunu önler)
        var seenRecently = hash is not null && await db.ActivityLogs.AnyAsync(a => a.Type == ActivityType.Visit && a.VisitorHash == hash && a.Timestamp >= since, ct);
        db.ActivityLogs.Add(new ActivityLog
        {
            Type = ActivityType.Visit, Path = Cut(request.Path, 300), Referrer = Cut(request.Referrer, 300), Language = Cut(request.Language, 10),
            UserAgent = Cut(request.UserAgent, 300), VisitorHash = hash, UserEmail = Cut(request.UserEmail, 256), UserName = Cut(request.UserName, 150)
        });
        await db.SaveChangesAsync(ct);
        if (!seenRecently)
            notifier.Notify(NotificationType.Activity, "Siteye yeni ziyaretçi",
                $"{(request.UserName is null ? "Misafir" : request.UserName)} · {Device(request.UserAgent)} · {request.Path ?? "/"}{(string.IsNullOrEmpty(request.Referrer) ? "" : " · kaynak: " + Cut(request.Referrer, 60))}");
    }

    public async Task RecordAsync(ActivityType type, string? email, string? name, string? clientIp, string? userAgent, CancellationToken ct = default)
    {
        db.ActivityLogs.Add(new ActivityLog
        {
            Type = type, UserEmail = Cut(email, 256), UserName = Cut(name, 150), VisitorHash = Hash(clientIp), UserAgent = Cut(userAgent, 300)
        });
        await db.SaveChangesAsync(ct);
        var (title, nt) = type switch
        {
            ActivityType.Login => ("Giriş yapıldı", NotificationType.Activity),
            ActivityType.LoginFailed => ("Hatalı giriş denemesi", NotificationType.Security),
            ActivityType.Register => ("Yeni yolcu kaydı", NotificationType.Activity),
            ActivityType.Logout => ("Çıkış yapıldı", NotificationType.Activity),
            _ => ("Etkinlik", NotificationType.Activity)
        };
        if (type != ActivityType.Logout)
            notifier.Notify(nt, title, $"{name ?? email ?? "Bilinmeyen kullanıcı"}{(email is null || name is null ? "" : $" <{email}>")} · {Device(userAgent)} · {DateTime.Now:dd.MM.yyyy HH:mm}");
    }

    public async Task<ActivityStatsDto> GetStatsAsync(CancellationToken ct = default)
    {
        var today = DateTime.Today; var weekAgo = today.AddDays(-6);
        var todayRows = await db.ActivityLogs.AsNoTracking().Where(a => a.Timestamp >= today)
            .Select(a => new { a.Type, a.VisitorHash }).ToListAsync(ct);
        var week = await db.ActivityLogs.AsNoTracking().Where(a => a.Type == ActivityType.Visit && a.Timestamp >= weekAgo)
            .GroupBy(a => a.Timestamp.Date).Select(g => new { Day = g.Key, Count = g.Count() }).ToListAsync(ct);
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        return new ActivityStatsDto
        {
            VisitsToday = todayRows.Count(a => a.Type == ActivityType.Visit),
            UniqueVisitorsToday = todayRows.Where(a => a.Type == ActivityType.Visit && a.VisitorHash != null).Select(a => a.VisitorHash).Distinct().Count(),
            LoginsToday = todayRows.Count(a => a.Type == ActivityType.Login),
            FailedLoginsToday = todayRows.Count(a => a.Type == ActivityType.LoginFailed),
            RegistrationsToday = todayRows.Count(a => a.Type == ActivityType.Register),
            VisitsLast7Days = Enumerable.Range(0, 7).Select(i => weekAgo.AddDays(i))
                .Select(d => new ChartPointDto(d.ToString("ddd", tr), week.FirstOrDefault(w => w.Day == d)?.Count ?? 0)).ToList(),
            Latest = await db.ActivityLogs.AsNoTracking().OrderByDescending(a => a.Timestamp).Take(15).Select(ToDto).ToListAsync(ct)
        };
    }

    public Task<PagedResult<ActivityDto>> SearchAsync(ActivityType? type, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.ActivityLogs.AsNoTracking();
        if (type is { } t) q = q.Where(a => a.Type == t);
        return q.OrderByDescending(a => a.Timestamp).Select(ToDto).ToPagedResultAsync(page, pageSize, ct);
    }
}
