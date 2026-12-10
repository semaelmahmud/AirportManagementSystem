using System.Security.Claims;
using AirportManagement.Core.Constants;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AirportManagement.Web.Controllers;

/// <summary>Ortak yardımcılar: API çağrısı, kullanıcı bilgisi, ekranda bildirim (toast).</summary>
public abstract class BaseController(ApiClient api) : Controller
{
    protected ApiClient Api { get; } = api;

    protected int? PassengerId => int.TryParse(User.FindFirst(AuthClaims.PassengerId)?.Value, out var id) ? id : null;
    protected bool IsStaff => User.FindAll(ClaimTypes.Role).Any(r => r.Value != Roles.Passenger);

    /// <summary>Bir sonraki sayfada gösterilecek bildirim.</summary>
    protected void Toast(string message, string icon = "bi-info-circle")
    {
        TempData["toast"] = message;
        TempData["toastIcon"] = icon;
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ViewData["ApiBase"] = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["ApiSettings:PublicUrl"]
                              ?? HttpContext.RequestServices.GetRequiredService<IConfiguration>()["ApiSettings:BaseUrl"];
        base.OnActionExecuting(context);
    }

    /// <summary>API hatasını formun üstünde gösterir ve aynı görünümü döndürür.</summary>
    protected IActionResult ViewWithError(string view, object? model, Exception ex)
    {
        ViewData["Error"] = ex is ApiException or HttpRequestException ? Friendly(ex) : "Beklenmeyen bir hata oluştu.";
        return View(view, model);
    }

    protected static string Friendly(Exception ex) => ex switch
    {
        ApiException a => a.Message,
        HttpRequestException => "Sunucuya ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.",
        _ => ex.Message
    };
}
