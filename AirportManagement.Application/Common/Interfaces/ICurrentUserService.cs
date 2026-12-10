namespace AirportManagement.Application.Common.Interfaces;

/// <summary>
/// İsteği yapan kullanıcının bilgileri (JWT token içinden okunur).
/// Uygulaması API projesindedir (HttpContext'e erişir).
/// </summary>
public interface ICurrentUserService
{
    int? UserId { get; }
    string? UserName { get; }
    string? IpAddress { get; }
    IReadOnlyList<string> Roles { get; }
    bool IsInRole(string role);
}
