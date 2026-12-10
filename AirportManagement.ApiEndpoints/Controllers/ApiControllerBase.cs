using AirportManagement.Core.Constants;
using AirportManagement.Core.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace AirportManagement.API.Controllers;

/// <summary>
/// Tüm API controller'larının ortak tabanı.
/// JWT içindeki kullanıcı bilgilerine kolay erişim ve "kendi kaydı mı?" kontrolleri sağlar.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[ServiceFilter(typeof(AirportManagement.API.Infrastructure.ValidationFilter))]   // FluentValidation yalnızca API controller'larında
public abstract class ApiControllerBase : ControllerBase
{
    protected int? CurrentUserId => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;
    protected int? CurrentPassengerId => int.TryParse(User.FindFirst("passenger_id")?.Value, out var id) ? id : null;
    protected int? CurrentEmployeeId => int.TryParse(User.FindFirst("employee_id")?.Value, out var id) ? id : null;
    protected IReadOnlyList<string> CurrentRoles => User.FindAll("role").Select(c => c.Value).ToList();

    /// <summary>Yolcu dışında herhangi bir role sahip mi (personel)?</summary>
    protected bool IsStaff => CurrentRoles.Any(r => r != Roles.Passenger);

    protected int RequireUserId() => CurrentUserId ?? throw new UnauthorizedAccessException("Oturum bulunamadı.");

    /// <summary>Personel değilse, yalnızca kendi yolcu kaydına erişebilir.</summary>
    protected void EnsureOwnPassengerOrStaff(params int[] passengerIds)
    {
        if (IsStaff) return;
        if (CurrentPassengerId is not { } own || !passengerIds.Contains(own))
            throw new ForbiddenAccessException("Yalnızca kendi kayıtlarınıza erişebilirsiniz.");
    }
}
