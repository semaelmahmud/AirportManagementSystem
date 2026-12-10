using Microsoft.AspNetCore.Identity;

namespace AirportManagement.Infrastructure.Identity;

/// <summary>
/// Sisteme giriş yapan kullanıcı (Users tablosu).
/// IdentityUser; e-posta, parola HASH'i (düz metin DEĞİL), kilitlenme sayacı gibi
/// güvenlik alanlarını hazır getirir. Biz yalnızca ek alanları tanımlıyoruz.
/// </summary>
public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = string.Empty;

    /// <summary>Hesap aktif/pasif. Pasif kullanıcı giriş yapamaz.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }
}

/// <summary>Rol (Roles tablosu). Örn: Administrator, CheckInOfficer.</summary>
public class AppRole : IdentityRole<int>
{
    public string? Description { get; set; }

    public AppRole() { }
    public AppRole(string name, string? description = null) : base(name) => Description = description;
}
