using System.Security.Claims;
using System.Text.Json;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Web.Models;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.Web.Controllers;

/// <summary>Giriş, kayıt, çıkış ve yolcunun "Hesabım" sayfası.</summary>
[Route("account")]
public class AccountController(ApiClient api) : BaseController(api)
{
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost("login"), ValidateAntiForgeryToken]
    public Task<IActionResult> Login(LoginViewModel model, bool remember, CancellationToken ct) =>
        LoginCoreAsync(model, remember, staffPortal: false, ct);

    /// <summary>
    /// YÖNETİM GİRİŞİ (ayrı kapı): yalnızca personel/yönetici hesapları kabul edilir.
    /// Yolcu girişi ile yönetim girişi birbirinden ayrıdır; her hesap yalnızca kendi kapısından girebilir.
    /// </summary>
    [HttpGet("~/yonetim/giris")]
    public IActionResult StaffLogin(string? returnUrl) =>
        User.Identity?.IsAuthenticated == true && IsStaff ? RedirectToAction("Index", "Admin") : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost("~/yonetim/giris"), ValidateAntiForgeryToken]
    public Task<IActionResult> StaffLogin(LoginViewModel model, bool remember, CancellationToken ct) =>
        LoginCoreAsync(model, remember, staffPortal: true, ct);

    private async Task<IActionResult> LoginCoreAsync(LoginViewModel model, bool remember, bool staffPortal, CancellationToken ct)
    {
        var view = staffPortal ? nameof(StaffLogin) : nameof(Login);
        if (!ModelState.IsValid) return View(view, model);
        try
        {
            var auth = await Api.PostAsync<AuthResponse>("api/auth/login", new LoginRequest { Email = model.Email.Trim(), Password = model.Password }, ct);
            var staff = auth.User.Roles.Any(r => r != Roles.Passenger);
            if (staff != staffPortal)
            {
                // Yanlış kapı: oturum açılmaz, doğru giriş sayfası gösterilir
                model.Password = "";
                ViewData["Error"] = staffPortal
                    ? "Bu sayfa yalnızca havalimanı personeli ve yöneticiler içindir. Yolcu hesabınızla ana sayfadaki Giriş bölümünü kullanın."
                    : "Personel ve yönetici hesapları buradan giriş yapamaz. Lütfen Yönetim Girişi sayfasını kullanın.";
                ViewData["WrongDoor"] = true;
                return View(view, model);
            }
            await SignInAsync(auth, remember);
            Toast($"Hoş geldiniz, {auth.User.FullName.Split(' ')[0]}", "bi-shield-check");
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)) return Redirect(model.ReturnUrl);
            return staff ? RedirectToAction("Index", "Admin") : RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            model.Password = "";
            return ViewWithError(view, model, ex);
        }
    }

    [HttpGet("register")]
    public IActionResult Register(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new RegisterPassengerRequest { Nationality = "Türkiye", DateOfBirth = new DateOnly(1995, 1, 1), PassportExpiryDate = DateOnly.FromDateTime(DateTime.Today.AddYears(5)) });
    }

    [HttpPost("register"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterPassengerRequest model, string? passwordConfirm, string? returnUrl, CancellationToken ct)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (model.Password != passwordConfirm)
        {
            ViewData["Error"] = "Parolalar eşleşmiyor.";
            return View(model);
        }
        try
        {
            model.PassportNumber = model.PassportNumber.Trim().ToUpperInvariant();
            var auth = await Api.PostAsync<AuthResponse>("api/auth/register", model, ct);
            await SignInAsync(auth, remember: true);
            Toast($"Hesabınız oluşturuldu · Hoş geldiniz, {model.FirstName}!", "bi-person-check");
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            model.Password = "";
            return ViewWithError("Register", model, ex);
        }
    }

    [HttpPost("logout"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var wasStaff = IsStaff;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Toast("Güvenli çıkış yapıldı. Oturum belirteci (JWT) silindi.", "bi-box-arrow-right");
        return wasStaff ? RedirectToAction(nameof(StaffLogin)) : RedirectToAction("Index", "Home");
    }

    [HttpGet("denied")]
    public IActionResult Denied() => View();

    [Authorize, HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (IsStaff) return RedirectToAction("Index", "Admin");
        var model = new AccountViewModel
        {
            Profile = await Api.TryGetAsync<PassengerDto>("api/account/profile", ct),
            Reservations = await Api.TryGetAsync<IReadOnlyList<ReservationSummaryDto>>("api/account/reservations", ct) ?? [],
            Tickets = await Api.TryGetAsync<IReadOnlyList<TicketDto>>("api/account/tickets", ct) ?? []
        };
        return View(model);
    }

    /// <summary>KVKK md. 11: kişisel verilerin tamamını JSON olarak indirme.</summary>
    [Authorize(Roles = Roles.Passenger), HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var data = await Api.GetAsync<JsonElement>("api/account/data-export", ct);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        return File(bytes, "application/json", $"verilerim-{DateTime.Today:yyyyMMdd}.json");
    }

    private async Task SignInAsync(AuthResponse auth, bool remember)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, auth.User.Id.ToString()),
            new(ClaimTypes.Name, auth.User.FullName),
            new(ClaimTypes.Email, auth.User.Email),
            new(AuthClaims.AccessToken, auth.AccessToken)
        };
        claims.AddRange(auth.User.Roles.Select(r => new Claim(ClaimTypes.Role, r)));
        if (auth.User.PassengerId is { } pid) claims.Add(new Claim(AuthClaims.PassengerId, pid.ToString()));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties
        {
            IsPersistent = remember,
            ExpiresUtc = new DateTimeOffset(DateTime.SpecifyKind(auth.ExpiresAtUtc, DateTimeKind.Utc))
        });
    }
}
