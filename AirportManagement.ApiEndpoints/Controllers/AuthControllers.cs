using AirportManagement.API.Infrastructure;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AirportManagement.API.Controllers;

/// <summary>Giriş, kayıt, parola değiştirme.</summary>
public class AuthController(IAuthService auth, IActivityService activity) : ApiControllerBase
{
    /// <summary>E-posta ve parola ile giriş yapar, JWT döndürür.</summary>
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("auth")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        try
        {
            var result = await auth.LoginAsync(request, ct);
            // Sistem sahibine bildirim: kim giriş yaptı
            await activity.RecordAsync(ActivityType.Login, result.User.Email, result.User.FullName, ClientIp, ClientAgent, ct);
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            await activity.RecordAsync(ActivityType.LoginFailed, request.Email?.Trim().ToLowerInvariant(), null, ClientIp, ClientAgent, ct);
            throw;
        }
    }

    /// <summary>Web sunucusu üzerinden gelen isteklerde gerçek istemci bilgisi X-Client-IP / X-Client-UA başlıklarıyla iletilir.</summary>
    private string? ClientIp => Request.Headers["X-Client-IP"].FirstOrDefault() ?? HttpContext.Connection.RemoteIpAddress?.ToString();
    private string? ClientAgent => Request.Headers["X-Client-UA"].FirstOrDefault() ?? Request.Headers.UserAgent.ToString();

    /// <summary>Yolcu kaydı (web sitesi). KVKK onayı zorunludur.</summary>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterPassengerRequest request, CancellationToken ct)
    {
        var result = await auth.RegisterPassengerAsync(request, ct);
        await activity.RecordAsync(ActivityType.Register, result.User.Email, result.User.FullName, ClientIp, ClientAgent, ct);
        return Ok(result);
    }

    /// <summary>Oturumu açık kullanıcının bilgileri.</summary>
    [HttpGet("me"), Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct) => Ok(await auth.GetUserAsync(RequireUserId(), ct));

    [HttpPost("change-password"), Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(RequireUserId(), request, ct);
        return NoContent();
    }
}

/// <summary>Yolcunun kendi hesabı: profil, rezervasyonlar, biletler ve KVKK veri talebi.</summary>
[Authorize(Roles = Roles.Passenger)]
public class AccountController(IPassengerService passengers, IReservationService reservations, ITicketService tickets) : ApiControllerBase
{
    private int PassengerId => CurrentPassengerId ?? throw new ForbiddenAccessException("Hesabınıza bağlı yolcu kaydı yok.");

    [HttpGet("profile")]
    public async Task<ActionResult<PassengerDto>> Profile(CancellationToken ct) => Ok(await passengers.GetByIdAsync(PassengerId, ct));

    [HttpPut("profile")]
    public async Task<ActionResult<PassengerDto>> UpdateProfile(PassengerRequest request, CancellationToken ct) =>
        Ok(await passengers.UpdateAsync(PassengerId, request, ct));

    [HttpGet("reservations")]
    public async Task<ActionResult<IReadOnlyList<ReservationSummaryDto>>> MyReservations(CancellationToken ct) =>
        Ok(await reservations.GetByPassengerAsync(PassengerId, ct));

    [HttpGet("tickets")]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> MyTickets(CancellationToken ct) =>
        Ok(await tickets.GetByPassengerAsync(PassengerId, ct));

    /// <summary>KVKK: Kişinin sistemde tutulan tüm verilerini indirme hakkı (profil + rezervasyon + bilet geçmişi).</summary>
    [HttpGet("data-export")]
    public async Task<ActionResult<PassengerHistoryDto>> DataExport(CancellationToken ct) =>
        Ok(await passengers.GetHistoryAsync(PassengerId, ct));
}

/// <summary>Kullanıcı ve rol yönetimi (yalnızca Administrator).</summary>
[Authorize(Roles = Roles.Administrator)]
public class UsersController(IUserManagementService users) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> Get([FromQuery] string? search, CancellationToken ct) =>
        Ok(await users.GetUsersAsync(search, ct));

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetRoles(CancellationToken ct) => Ok(await users.GetRolesAsync(ct));

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct) =>
        Ok(await users.CreateUserAsync(request, ct));

    [HttpPut("{id:int}/roles")]
    public async Task<ActionResult<UserDto>> UpdateRoles(int id, UpdateUserRolesRequest request, CancellationToken ct) =>
        Ok(await users.UpdateRolesAsync(id, request, ct));

    [HttpPut("{id:int}/active")]
    public async Task<ActionResult<UserDto>> SetActive(int id, SetUserActiveRequest request, CancellationToken ct) =>
        Ok(await users.SetActiveAsync(id, request.IsActive, ct));
}

/// <summary>İşlem geçmişi (AuditLogs).</summary>
[Authorize(Roles = Roles.Administrator)]
public class AuditLogsController(IAuditService audit) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> Get([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        Ok(await audit.GetLogsAsync(search, page, pageSize, ct));
}

/// <summary>Kurulum / marka ayarları (Web ve WPF başlıkta havalimanı adını buradan alır).</summary>
public class SettingsController(IOptions<AirportSettings> settings) : ApiControllerBase
{
    [HttpGet("branding"), AllowAnonymous]
    public ActionResult<AirportSettings> Branding() => Ok(settings.Value);
}
