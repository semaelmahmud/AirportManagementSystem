using AirportManagement.API.Infrastructure;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AirportManagement.API.Controllers;

/// <summary>Yolcu değerlendirmeleri. Herkes yazabilir; yönetici onayından sonra yayımlanır.</summary>
public class ReviewsController(IReviewService reviews) : ApiControllerBase
{
    /// <summary>Yayımlanmış değerlendirmeler + ortalama puan ve yıldız dağılımı.</summary>
    [HttpGet("public"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<ReviewSummaryDto>> Public([FromQuery] int take = 12, CancellationToken ct = default) =>
        Ok(await reviews.GetPublicAsync(take, ct));

    [HttpPost, AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<ReviewDto>> Create(CreateReviewRequest request, CancellationToken ct) =>
        Ok(await reviews.CreateAsync(request, CurrentUserId, ct));

    [HttpGet, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<PagedResult<ReviewDto>>> Search([FromQuery] ReviewStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        Ok(await reviews.SearchAsync(status, page, pageSize, ct));

    [HttpPatch("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<ReviewDto>> Moderate(int id, ModerateReviewRequest request, CancellationToken ct) =>
        Ok(await reviews.ModerateAsync(id, request, ct));
}

/// <summary>Öneri, şikayet, teşekkür ve sorular. Başvuru sahibi takip numarası + e-posta ile durumunu izler.</summary>
[Route("api/feedback")]
public class FeedbackController(IFeedbackService feedback) : ApiControllerBase
{
    [HttpPost, AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<FeedbackDto>> Create(CreateFeedbackRequest request, CancellationToken ct) =>
        Ok(await feedback.CreateAsync(request, CurrentUserId, ct));

    [HttpGet("track"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<FeedbackDto>> Track([FromQuery] string reference, [FromQuery] string email, CancellationToken ct) =>
        Ok(await feedback.TrackAsync(reference, email, ct));

    [HttpGet, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<PagedResult<FeedbackDto>>> Search([FromQuery] FeedbackType? type, [FromQuery] FeedbackStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        Ok(await feedback.SearchAsync(type, status, page, pageSize, ct));

    [HttpPatch("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<FeedbackDto>> Respond(int id, RespondFeedbackRequest request, CancellationToken ct) =>
        Ok(await feedback.RespondAsync(id, request, User.FindFirst("name")?.Value ?? "Yönetici", ct));
}

/// <summary>Ziyaret ve oturum etkinlikleri. Ziyaret kaydını web sunucusu gönderir; listeyi yönetici görür.</summary>
public class ActivityController(IActivityService activity) : ApiControllerBase
{
    [HttpPost("visit"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<IActionResult> Visit(VisitRequest request, CancellationToken ct)
    {
        request.ClientIp ??= HttpContext.Connection.RemoteIpAddress?.ToString();
        request.UserAgent ??= Request.Headers.UserAgent.ToString();
        await activity.RecordVisitAsync(request, ct);
        return NoContent();
    }

    [HttpGet("stats"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<ActivityStatsDto>> Stats(CancellationToken ct) => Ok(await activity.GetStatsAsync(ct));

    [HttpGet, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<PagedResult<ActivityDto>>> Search([FromQuery] ActivityType? type, [FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken ct = default) =>
        Ok(await activity.SearchAsync(type, page, pageSize, ct));
}

/// <summary>Yardım asistanı (yapay zekâ). Herkese açık, dakikada sınırlı istek.</summary>
public class AssistantController(IAssistantService assistant) : ApiControllerBase
{
    [HttpPost("chat"), AllowAnonymous, EnableRateLimiting("assistant")]
    public async Task<ActionResult<AssistantReplyDto>> Chat(AssistantRequest request, CancellationToken ct) =>
        Ok(await assistant.ChatAsync(request, ct));
}
