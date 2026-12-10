using AirportManagement.API.Infrastructure;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AirportManagement.API.Controllers;

public class BaggageController(IBaggageService baggage) : ApiControllerBase
{
    /// <summary>
    /// Bagaj takibi (herkese açık, takip numarasıyla).
    /// KVKK: Oturum açmamış kişilere yolcu adı maskelenerek gösterilir (örn. "A*** Y***").
    /// </summary>
    [HttpGet("{trackingNumber}"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<BaggageDto>> Track(string trackingNumber, CancellationToken ct)
    {
        var dto = await baggage.GetByTrackingNumberAsync(trackingNumber, ct);
        return Ok(IsStaff ? dto : dto with { PassengerName = Mask(dto.PassengerName) });
    }

    [HttpGet, Authorize(Roles = RoleGroups.Baggage + "," + Roles.SecurityOfficer)]
    public async Task<ActionResult<PagedResult<BaggageDto>>> Search([FromQuery] string? search, [FromQuery] BaggageStatus? status,
        [FromQuery] int? flightId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await baggage.SearchAsync(search, status, flightId, page, pageSize, ct));

    [HttpPost, Authorize(Roles = RoleGroups.Baggage)]
    public async Task<ActionResult<BaggageDto>> Register(RegisterBaggageRequest request, CancellationToken ct) =>
        Ok(await baggage.RegisterAsync(request, CurrentEmployeeId, ct));

    /// <summary>Durum güncelleme: her değişiklik hareket geçmişine (BaggageTracking) eklenir.</summary>
    [HttpPatch("{id:int}/status"), Authorize(Roles = RoleGroups.Baggage)]
    public async Task<ActionResult<BaggageDto>> UpdateStatus(int id, UpdateBaggageStatusRequest request, CancellationToken ct) =>
        Ok(await baggage.UpdateStatusAsync(id, request, CurrentEmployeeId, ct));

    private static string Mask(string fullName) =>
        string.Join(' ', fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p[0] + "***"));
}

[Authorize(Roles = RoleGroups.HumanResources)]
public class EmployeesController(IEmployeeService employees) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<EmployeeDto>>> Search([FromQuery] string? search, [FromQuery] int? departmentId,
        [FromQuery] EmploymentStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await employees.SearchAsync(search, departmentId, status, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmployeeDto>> Get(int id, CancellationToken ct) => Ok(await employees.GetByIdAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<EmployeeDto>> Create(EmployeeRequest request, CancellationToken ct)
    {
        var created = await employees.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EmployeeDto>> Update(int id, EmployeeRequest request, CancellationToken ct) => Ok(await employees.UpdateAsync(id, request, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await employees.DeleteAsync(id, ct);
        return NoContent();
    }

    // ---- Departmanlar
    [HttpGet("departments"), Authorize(Roles = RoleGroups.Staff)]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> Departments(CancellationToken ct) => Ok(await employees.GetDepartmentsAsync(ct));

    [HttpPost("departments")]
    public async Task<ActionResult<DepartmentDto>> CreateDepartment(DepartmentRequest request, CancellationToken ct) => Ok(await employees.CreateDepartmentAsync(request, ct));

    [HttpPut("departments/{id:int}")]
    public async Task<ActionResult<DepartmentDto>> UpdateDepartment(int id, DepartmentRequest request, CancellationToken ct) => Ok(await employees.UpdateDepartmentAsync(id, request, ct));

    // ---- Vardiyalar
    [HttpGet("shifts"), Authorize(Roles = RoleGroups.Staff)]
    public async Task<ActionResult<IReadOnlyList<ShiftDto>>> Shifts(CancellationToken ct) => Ok(await employees.GetShiftsAsync(ct));

    [HttpPost("shifts")]
    public async Task<ActionResult<ShiftDto>> CreateShift(ShiftRequest request, CancellationToken ct) => Ok(await employees.CreateShiftAsync(request, ct));

    /// <summary>Vardiya planı (tarih aralığı). Personel kendi planını employeeId ile görebilir.</summary>
    [HttpGet("schedule"), Authorize(Roles = RoleGroups.Staff)]
    public async Task<ActionResult<IReadOnlyList<EmployeeShiftDto>>> Schedule([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int? employeeId, CancellationToken ct)
    {
        var start = from ?? DateOnly.FromDateTime(DateTime.Today);
        return Ok(await employees.GetScheduleAsync(start, to ?? start.AddDays(6), employeeId, ct));
    }

    [HttpPost("schedule")]
    public async Task<ActionResult<EmployeeShiftDto>> AssignShift(AssignShiftRequest request, CancellationToken ct) => Ok(await employees.AssignShiftAsync(request, ct));

    [HttpDelete("schedule/{assignmentId:int}")]
    public async Task<IActionResult> RemoveShift(int assignmentId, CancellationToken ct)
    {
        await employees.RemoveShiftAssignmentAsync(assignmentId, ct);
        return NoContent();
    }
}

[Route("api/security")]
[Authorize(Roles = RoleGroups.Security)]
public class SecurityChecksController(ISecurityService security) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SecurityCheckDto>>> Search([FromQuery] int? flightId, [FromQuery] SecurityCheckResult? result,
        [FromQuery] DateOnly? date, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await security.SearchAsync(flightId, result, date, page, pageSize, ct));

    /// <summary>Kontrol kaydı. Personel kendi adına kaydeder (EmployeeId token'dan alınır).</summary>
    [HttpPost]
    public async Task<ActionResult<SecurityCheckDto>> Create(CreateSecurityCheckRequest request, CancellationToken ct)
    {
        if (CurrentEmployeeId is { } employeeId) request.EmployeeId = employeeId;
        return Ok(await security.CreateAsync(request, ct));
    }

    [HttpGet("passenger/{passengerId:int}")]
    public async Task<ActionResult<IReadOnlyList<SecurityCheckDto>>> PassengerHistory(int passengerId, CancellationToken ct) =>
        Ok(await security.GetPassengerHistoryAsync(passengerId, ct));
}

[Route("api/lost-items")]
public class LostItemsController(ILostItemService lostItems) : ApiControllerBase
{
    private const string Desk = RoleGroups.Baggage + "," + Roles.SecurityOfficer;

    /// <summary>Web sitesi için: bulunan ve sahibini bekleyen eşyalar (kişisel bilgi içermez).</summary>
    [HttpGet("found"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<PagedResult<LostItemDto>>> PublicFound([FromQuery] string? search, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        var result = await lostItems.SearchAsync(search, LostItemType.Found, LostItemStatus.Open, page, 24, ct);
        return Ok(result with { Items = result.Items.Select(i => i with { StorageLocation = null, PassengerId = null, PassengerName = null }).ToList() });
    }

    [HttpGet, Authorize(Roles = Desk)]
    public async Task<ActionResult<PagedResult<LostItemDto>>> Search([FromQuery] string? search, [FromQuery] LostItemType? type,
        [FromQuery] LostItemStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await lostItems.SearchAsync(search, type, status, page, pageSize, ct));

    [HttpGet("{id:int}"), Authorize(Roles = Desk)]
    public async Task<ActionResult<LostItemDto>> Get(int id, CancellationToken ct) => Ok(await lostItems.GetByIdAsync(id, ct));

    /// <summary>Kayıp bildirimi (yolcu) veya bulunan eşya kaydı (personel).</summary>
    [HttpPost, Authorize]
    public async Task<ActionResult<LostItemDto>> Create(CreateLostItemRequest request, CancellationToken ct)
    {
        if (!IsStaff)
        {
            request.Type = LostItemType.Lost;
            request.PassengerId = CurrentPassengerId ?? throw new ForbiddenAccessException("Hesabınıza bağlı yolcu kaydı yok.");
            request.FoundByEmployeeId = null;
        }
        else if (request.Type == LostItemType.Found)
        {
            request.FoundByEmployeeId ??= CurrentEmployeeId;
        }
        return Ok(await lostItems.CreateAsync(request, ct));
    }

    [HttpPatch("{id:int}/status"), Authorize(Roles = Desk)]
    public async Task<ActionResult<LostItemDto>> UpdateStatus(int id, UpdateLostItemStatusRequest request, CancellationToken ct) =>
        Ok(await lostItems.UpdateStatusAsync(id, request, ct));

    [HttpGet("claims"), Authorize(Roles = Desk)]
    public async Task<ActionResult<IReadOnlyList<LostItemClaimDto>>> Claims([FromQuery] int? lostItemId, [FromQuery] ClaimStatus? status, CancellationToken ct) =>
        Ok(await lostItems.GetClaimsAsync(lostItemId, status, ct));

    /// <summary>Sahiplik talebi. Yolcu yalnızca kendi adına talep oluşturabilir.</summary>
    [HttpPost("claims"), Authorize]
    public async Task<ActionResult<LostItemClaimDto>> CreateClaim(CreateClaimRequest request, CancellationToken ct)
    {
        if (!IsStaff) request.PassengerId = CurrentPassengerId ?? throw new ForbiddenAccessException("Hesabınıza bağlı yolcu kaydı yok.");
        return Ok(await lostItems.CreateClaimAsync(request, ct));
    }

    [HttpPost("claims/{claimId:int}/resolve"), Authorize(Roles = Desk)]
    public async Task<ActionResult<LostItemClaimDto>> ResolveClaim(int claimId, ResolveClaimRequest request, CancellationToken ct)
    {
        request.EmployeeId ??= CurrentEmployeeId;
        return Ok(await lostItems.ResolveClaimAsync(claimId, request, ct));
    }
}

[Authorize]
public class NotificationsController(INotificationService notifications) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> Get([FromQuery] bool unreadOnly = false, CancellationToken ct = default) =>
        Ok(await notifications.GetForUserAsync(RequireUserId(), CurrentRoles, unreadOnly, ct));

    [HttpPost, Authorize(Roles = RoleGroups.Managers)]
    public async Task<ActionResult<NotificationDto>> Create(CreateNotificationRequest request, CancellationToken ct) =>
        Ok(await notifications.CreateAsync(request, ct));

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken ct)
    {
        var visible = await notifications.GetForUserAsync(RequireUserId(), CurrentRoles, false, ct);
        if (visible.All(n => n.Id != id)) throw new NotFoundException("Bildirim", id);
        await notifications.MarkAsReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken ct)
    {
        await notifications.MarkAllAsReadAsync(RequireUserId(), CurrentRoles, ct);
        return NoContent();
    }
}

[Authorize(Roles = RoleGroups.Staff)]
public class DashboardController(IDashboardService dashboard) : ApiControllerBase
{
    /// <summary>Yönetici paneli istatistikleri (tek istekte).</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(CancellationToken ct) => Ok(await dashboard.GetAsync(ct));
}

/// <summary>Raporlar (JSON). PDF/Excel çıktısı DevExpress Reporting ile istemci tarafında üretilir.</summary>
[Authorize(Roles = RoleGroups.Reporting)]
public class ReportsController(IReportService reports, IReportExportService exporter) : ApiControllerBase
{
    /// <summary>
    /// Raporu PDF veya Excel olarak indirir (DevExpress Reporting).
    /// report: daily | passengers | revenue | reservations | employees | baggage · format: pdf | xlsx
    /// </summary>
    [HttpGet("export/{report}")]
    public async Task<IActionResult> Export(string report, [FromQuery] string format = "pdf", [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var f = from ?? (report == "daily" ? today : today.AddDays(-30));
        var (content, type, name) = await exporter.ExportAsync(report, format, f, to ?? today, ct);
        return File(content, type, name);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Günlük uçuş raporu.</summary>
    [HttpGet("daily")]
    public async Task<ActionResult<DailyFlightReportDto>> Daily([FromQuery] DateOnly? date, CancellationToken ct) =>
        Ok(await reports.GetDailyFlightReportAsync(date ?? Today, ct));

    [HttpGet("monthly")]
    public async Task<ActionResult<MonthlyFlightReportDto>> Monthly([FromQuery] int? year, [FromQuery] int? month, CancellationToken ct)
    {
        var y = year ?? Today.Year;
        var m = month ?? Today.Month;
        if (m is < 1 or > 12) throw new BusinessRuleException("Ay 1-12 arasında olmalıdır.");
        return Ok(await reports.GetMonthlyFlightReportAsync(y, m, ct));
    }

    [HttpGet("passengers")]
    public async Task<ActionResult<IReadOnlyList<PassengerReportRowDto>>> Passengers([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await reports.GetPassengerReportAsync(from ?? Today.AddDays(-30), to ?? Today, ct));

    [HttpGet("revenue")]
    public async Task<ActionResult<RevenueReportDto>> Revenue([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await reports.GetRevenueReportAsync(from ?? Today.AddDays(-30), to ?? Today, ct));

    [HttpGet("baggage")]
    public async Task<ActionResult<BaggageReportDto>> Baggage([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await reports.GetBaggageReportAsync(from ?? Today.AddDays(-7), to ?? Today, ct));

    [HttpGet("employees")]
    public async Task<ActionResult<IReadOnlyList<EmployeeReportRowDto>>> Employees([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await reports.GetEmployeeReportAsync(from ?? Today.AddDays(-30), to ?? Today, ct));

    [HttpGet("reservations")]
    public async Task<ActionResult<ReservationReportDto>> Reservations([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await reports.GetReservationReportAsync(from ?? Today.AddDays(-30), to ?? Today, ct));
}
