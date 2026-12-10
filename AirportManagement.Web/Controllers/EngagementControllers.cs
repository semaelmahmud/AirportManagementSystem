using System.Security.Claims;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>Yolcu değerlendirmeleri: yayımlananları listeler, yeni değerlendirme alır (yönetici onayından sonra yayımlanır).</summary>
[Route("reviews")]
public class ReviewsController(ApiClient api) : BaseController(api)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Summary"] = await Api.TryGetAsync<ReviewSummaryDto>("api/reviews/public?take=30", ct) ?? new ReviewSummaryDto();
        return View(new CreateReviewRequest { Rating = 5, AuthorName = User.Identity?.IsAuthenticated == true ? User.Identity.Name ?? "" : "", AuthorEmail = User.FindFirst(ClaimTypes.Email)?.Value });
    }

    [HttpPost(""), ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CreateReviewRequest model, CancellationToken ct)
    {
        try
        {
            model.Language = Request.Cookies["ams.lang"]?[..2] ?? "tr";
            await Api.PostAsync<ReviewDto>("api/reviews", model, ct);
            Toast("Teşekkürler! Değerlendirmeniz alındı; onaylandıktan sonra yayımlanacak.", "bi-star-fill");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            ViewData["Summary"] = await Api.TryGetAsync<ReviewSummaryDto>("api/reviews/public?take=30", ct) ?? new ReviewSummaryDto();
            return ViewWithError("Index", model, ex);
        }
    }
}

/// <summary>Öneri ve şikayet: başvuru formu + takip numarasıyla durum sorgulama.</summary>
[Route("feedback")]
public class FeedbackController(ApiClient api) : BaseController(api)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? reference, string? email, FeedbackType type = FeedbackType.Suggestion, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(reference) && !string.IsNullOrWhiteSpace(email))
        {
            try { ViewData["Tracked"] = await Api.GetAsync<FeedbackDto>($"api/feedback/track?reference={Uri.EscapeDataString(reference)}&email={Uri.EscapeDataString(email)}", ct); }
            catch (Exception ex) when (ex is ApiException or HttpRequestException) { ViewData["TrackError"] = ex is ApiException { Status: System.Net.HttpStatusCode.NotFound } ? "Bu takip numarası ve e-posta ile başvuru bulunamadı." : Friendly(ex); }
        }
        return View(new CreateFeedbackRequest { Type = type, Name = User.Identity?.IsAuthenticated == true ? User.Identity.Name ?? "" : "", Email = User.FindFirst(ClaimTypes.Email)?.Value ?? "" });
    }

    [HttpPost(""), ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CreateFeedbackRequest model, CancellationToken ct)
    {
        try
        {
            var created = await Api.PostAsync<FeedbackDto>("api/feedback", model, ct);
            ViewData["Created"] = created;
            Toast($"Başvurunuz alındı · Takip numarası {created.ReferenceNumber}", "bi-envelope-check");
            return View(new CreateFeedbackRequest { Name = model.Name, Email = model.Email });
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            return ViewWithError("Index", model, ex);
        }
    }
}

/// <summary>Yardım asistanı: tarayıcıdaki sohbet penceresi bu uç noktaya yazar, istek API'ye iletilir.</summary>
[Route("assistant")]
public class AssistantController(ApiClient api) : BaseController(api)
{
    [HttpPost("chat"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Chat([FromBody] AssistantRequest request, CancellationToken ct)
    {
        try { return Json(await Api.PostAsync<AssistantReplyDto>("api/assistant/chat", request, ct)); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            return Json(new AssistantReplyDto { Reply = Friendly(ex), Source = "error" });
        }
    }
}
