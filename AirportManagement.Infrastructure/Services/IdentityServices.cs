using System.Security.Claims;
using System.Text;
using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using AirportManagement.Infrastructure.Data;
using AirportManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AirportManagement.Infrastructure.Services;

/// <summary>appsettings.json → "Jwt" bölümü.</summary>
public class JwtSettings
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "AirportManagement.API";
    public string Audience { get; set; } = "AirportManagement.Clients";
    /// <summary>En az 32 karakter. Asla kaynak koda yazılmaz (User Secrets / ortam değişkeni).</summary>
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 120;
}

/// <summary>Token içindeki kısa claim adları (Web ve WPF de bunları okur).</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string PassengerId = "passenger_id";
    public const string EmployeeId = "employee_id";
}

/// <summary>
/// JWT (JSON Web Token) üretir. Giriş başarılı olunca istemciye verilir;
/// istemci sonraki her istekte "Authorization: Bearer {token}" başlığıyla gönderir.
/// Token, sunucunun gizli anahtarıyla imzalıdır: değiştirilirse geçersiz olur.
/// </summary>
public class TokenService(IOptions<JwtSettings> options)
{
    private readonly JwtSettings _settings = options.Value;

    public (string Token, DateTime ExpiresAtUtc) CreateToken(AppUser user, IEnumerable<string> roles, int? passengerId, int? employeeId)
    {
        var claims = new List<Claim>
        {
            new(AppClaims.UserId, user.Id.ToString()),
            new(AppClaims.Email, user.Email ?? string.Empty),
            new(AppClaims.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(r => new Claim(AppClaims.Role, r)));
        if (passengerId is not null) claims.Add(new Claim(AppClaims.PassengerId, passengerId.Value.ToString()));
        if (employeeId is not null) claims.Add(new Claim(AppClaims.EmployeeId, employeeId.Value.ToString()));

        var expires = DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}

public class AuthService(
    UserManager<AppUser> userManager,
    AirportDbContext db,
    TokenService tokenService,
    IAuditService audit) : IAuthService
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        // Güvenlik: "kullanıcı yok" ve "parola yanlış" için AYNI mesaj (hesap varlığı sızdırılmaz)
        const string invalid = "E-posta veya parola hatalı.";
        if (user is null) throw new UnauthorizedAccessException(invalid);
        if (!user.IsActive) throw new UnauthorizedAccessException("Hesabınız pasif durumda. Yöneticinize başvurun.");
        if (await userManager.IsLockedOutAsync(user))
            throw new UnauthorizedAccessException("Çok fazla hatalı deneme. Hesap geçici olarak kilitlendi, birkaç dakika sonra tekrar deneyin.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            await audit.LogAsync("LoginFailed", "User", user.Id.ToString(), null, ct);
            throw new UnauthorizedAccessException(invalid);
        }

        await userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = DateTime.Now;
        await userManager.UpdateAsync(user);
        await audit.LogAsync("Login", "User", user.Id.ToString(), null, ct);
        return await BuildResponseAsync(user, ct);
    }

    public async Task<AuthResponse> RegisterPassengerAsync(RegisterPassengerRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var passport = request.PassportNumber.Trim().ToUpperInvariant();
        if (await userManager.FindByEmailAsync(email) is not null)
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir hesap var.");

        // Gişeden kaydedilmiş, henüz hesabı olmayan yolcu varsa onunla eşleştir
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Email == email || p.PassportNumber == passport, ct);
        if (passenger is { UserId: not null })
            throw new ConflictException("Bu yolcu bilgileriyle zaten bir hesap oluşturulmuş.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = $"{request.FirstName.Trim()} {request.LastName.Trim()}",
            PhoneNumber = request.PhoneNumber,
            IsActive = true
        };
        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded) throw new BusinessRuleException(string.Join(" ", created.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(user, Roles.Passenger);

        passenger ??= new Passenger();
        passenger.FirstName = request.FirstName.Trim();
        passenger.LastName = request.LastName.Trim();
        passenger.Email = email;
        passenger.PhoneNumber = request.PhoneNumber;
        passenger.DateOfBirth = request.DateOfBirth;
        passenger.Nationality = request.Nationality.Trim();
        passenger.PassportNumber = passport;
        passenger.PassportExpiryDate = request.PassportExpiryDate;
        passenger.UserId = user.Id;
        passenger.PrivacyConsentAt = DateTime.Now;
        passenger.MarketingConsent = request.AcceptMarketing;
        if (passenger.Id == 0) db.Passengers.Add(passenger);

        NotificationFactory.AddForUser(db, user.Id, Core.Enums.NotificationType.Admin, "Hoş geldiniz",
            "Hesabınız oluşturuldu. Artık uçuş arayabilir, rezervasyon ve online check-in yapabilirsiniz.");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await audit.LogAsync("Register", "User", user.Id.ToString(), "Passenger self-registration", ct);
        return await BuildResponseAsync(user, ct);
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Kullanıcı", userId);
        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Code == "PasswordMismatch" ? "Mevcut parola hatalı." : e.Description)));
        await audit.LogAsync("ChangePassword", "User", userId.ToString(), null, ct);
    }

    public async Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Kullanıcı", userId);
        return await ToDtoAsync(user, ct);
    }

    private async Task<AuthResponse> BuildResponseAsync(AppUser user, CancellationToken ct)
    {
        var roles = await userManager.GetRolesAsync(user);
        var passengerId = await db.Passengers.Where(p => p.UserId == user.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
        var employeeId = await db.Employees.Where(e => e.UserId == user.Id).Select(e => (int?)e.Id).FirstOrDefaultAsync(ct);
        var (token, expires) = tokenService.CreateToken(user, roles, passengerId, employeeId);
        return new AuthResponse { AccessToken = token, ExpiresAtUtc = expires, User = await ToDtoAsync(user, ct) };
    }

    private async Task<UserDto> ToDtoAsync(AppUser user, CancellationToken ct) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FullName = user.FullName,
        IsActive = user.IsActive,
        Roles = (await userManager.GetRolesAsync(user)).ToList(),
        CreatedAt = user.CreatedAt,
        LastLoginAt = user.LastLoginAt,
        PassengerId = await db.Passengers.Where(p => p.UserId == user.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct)
    };
}

/// <summary>Yöneticinin kullanıcı hesaplarını yönetmesi (rol atama, aktif/pasif).</summary>
public class UserManagementService(
    UserManager<AppUser> userManager,
    RoleManager<AppRole> roleManager,
    AirportDbContext db,
    IAuditService audit,
    ICurrentUserService currentUser) : IUserManagementService
{
    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(string? search, CancellationToken ct = default)
    {
        var q = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(u => u.FullName.Contains(search) || (u.Email != null && u.Email.Contains(search)));

        var users = await q.OrderBy(u => u.FullName).Take(500).ToListAsync(ct);
        var userIds = users.Select(u => u.Id).ToList();
        var roleMap = await (from ur in db.UserRoles
                             join r in db.Roles on ur.RoleId equals r.Id
                             where userIds.Contains(ur.UserId)
                             select new { ur.UserId, RoleName = r.Name! }).ToListAsync(ct);
        var passengerMap = await db.Passengers.Where(p => p.UserId != null && userIds.Contains(p.UserId.Value))
            .Select(p => new { UserId = p.UserId!.Value, p.Id }).ToDictionaryAsync(x => x.UserId, x => x.Id, ct);

        return users.Select(u => new UserDto
        {
            Id = u.Id,
            Email = u.Email ?? string.Empty,
            FullName = u.FullName,
            IsActive = u.IsActive,
            Roles = roleMap.Where(x => x.UserId == u.Id).Select(x => x.RoleName).ToList(),
            CreatedAt = u.CreatedAt,
            LastLoginAt = u.LastLoginAt,
            PassengerId = passengerMap.TryGetValue(u.Id, out var pid) ? pid : null
        }).ToList();
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(email) is not null)
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir hesap var.");

        var user = new AppUser { UserName = email, Email = email, FullName = request.FullName.Trim(), EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded) throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRolesAsync(user, request.Roles.Distinct());

        // Aynı e-postaya sahip personel kaydı varsa hesabı ona bağla
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.Email == email && e.UserId == null, ct);
        if (employee is not null)
        {
            employee.UserId = user.Id;
            await db.SaveChangesAsync(ct);
        }

        await audit.LogAsync("CreateUser", "User", user.Id.ToString(), $"Roles: {string.Join(",", request.Roles)}", ct);
        return (await GetUsersAsync(email, ct)).First(u => u.Id == user.Id);
    }

    public async Task<UserDto> UpdateRolesAsync(int userId, UpdateUserRolesRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Kullanıcı", userId);
        var current = await userManager.GetRolesAsync(user);
        var target = request.Roles.Distinct().ToList();

        if (currentUser.UserId == userId && current.Contains(Roles.Administrator) && !target.Contains(Roles.Administrator))
            throw new BusinessRuleException("Kendi yönetici yetkinizi kaldıramazsınız.");

        await userManager.RemoveFromRolesAsync(user, current.Except(target));
        await userManager.AddToRolesAsync(user, target.Except(current));
        await audit.LogAsync("UpdateRoles", "User", userId.ToString(), $"Roles: {string.Join(",", target)}", ct);
        return (await GetUsersAsync(user.Email, ct)).First(u => u.Id == userId);
    }

    public async Task<UserDto> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default)
    {
        if (currentUser.UserId == userId && !isActive)
            throw new BusinessRuleException("Kendi hesabınızı pasifleştiremezsiniz.");
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("Kullanıcı", userId);
        user.IsActive = isActive;
        await userManager.UpdateAsync(user);
        // Pasif kullanıcının mevcut oturumlarını geçersiz kıl
        if (!isActive) await userManager.UpdateSecurityStampAsync(user);
        await audit.LogAsync(isActive ? "ActivateUser" : "DeactivateUser", "User", userId.ToString(), null, ct);
        return (await GetUsersAsync(user.Email, ct)).First(u => u.Id == userId);
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(CancellationToken ct = default) =>
        await roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync(ct);
}

public class AuditService(AirportDbContext db, ICurrentUserService currentUser) : IAuditService
{
    public async Task LogAsync(string action, string entityName, string? entityId, string? details = null, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUser.UserId,
            UserName = currentUser.UserName ?? "anonymous",
            IpAddress = currentUser.IpAddress,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details,
            Timestamp = DateTime.Now
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<AuditLogDto>> GetLogsAsync(string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(a => a.Action.Contains(search) || a.EntityName.Contains(search)
                          || (a.UserName != null && a.UserName.Contains(search)) || (a.EntityId != null && a.EntityId == search));
        return await q.OrderByDescending(a => a.Timestamp).Select(a => new AuditLogDto
        {
            Id = a.Id,
            UserName = a.UserName,
            Action = a.Action,
            EntityName = a.EntityName,
            EntityId = a.EntityId,
            Details = a.Details,
            IpAddress = a.IpAddress,
            Timestamp = a.Timestamp
        }).ToPagedResultAsync(page, pageSize, ct);
    }
}
