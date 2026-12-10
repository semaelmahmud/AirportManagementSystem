namespace AirportManagement.Core.DTOs;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

/// <summary>Web sitesinden yolcu kaydı: kullanıcı hesabı + yolcu profili birlikte oluşturulur.</summary>
public class RegisterPassengerRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string Nationality { get; set; } = string.Empty;
    public string PassportNumber { get; set; } = string.Empty;
    public DateOnly PassportExpiryDate { get; set; }

    /// <summary>KVKK aydınlatma metni ve açık rıza onayı (zorunlu).</summary>
    public bool AcceptPrivacyPolicy { get; set; }
    /// <summary>Kampanya / ticari ileti izni (isteğe bağlı).</summary>
    public bool AcceptMarketing { get; set; }
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>Yöneticinin personel hesabı oluşturması.</summary>
public class CreateUserRequest
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
}

public class UpdateUserRolesRequest
{
    public List<string> Roles { get; set; } = [];
}

public class SetUserActiveRequest
{
    public bool IsActive { get; set; }
}

public record UserDto
{
    public int Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public DateTime? LastLoginAt { get; init; }
    public int? PassengerId { get; init; }
}

public record AuthResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public DateTime ExpiresAtUtc { get; init; }
    public UserDto User { get; init; } = new();
}

public record AuditLogDto
{
    public long Id { get; init; }
    public string? UserName { get; init; }
    public string Action { get; init; } = string.Empty;
    public string EntityName { get; init; } = string.Empty;
    public string? EntityId { get; init; }
    public string? Details { get; init; }
    public string? IpAddress { get; init; }
    public DateTime Timestamp { get; init; }
}
