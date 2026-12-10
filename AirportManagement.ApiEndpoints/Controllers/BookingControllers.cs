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

[Authorize(Roles = RoleGroups.FrontDesk)]
public class PassengersController(IPassengerService passengers) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PassengerDto>>> Search([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await passengers.SearchAsync(search, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PassengerDto>> Get(int id, CancellationToken ct) => Ok(await passengers.GetByIdAsync(id, ct));

    /// <summary>Rezervasyon ve bilet geçmişi.</summary>
    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<PassengerHistoryDto>> History(int id, CancellationToken ct) => Ok(await passengers.GetHistoryAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<PassengerDto>> Create(PassengerRequest request, CancellationToken ct)
    {
        var created = await passengers.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PassengerDto>> Update(int id, PassengerRequest request, CancellationToken ct) => Ok(await passengers.UpdateAsync(id, request, ct));

    /// <summary>Yolcuyu pasifleştirir (soft delete).</summary>
    [HttpDelete("{id:int}"), Authorize(Roles = RoleGroups.Managers)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await passengers.DeleteAsync(id, ct);
        return NoContent();
    }
}

[Authorize]
public class ReservationsController(IReservationService reservations, ITicketDocumentService documents) : ApiControllerBase
{
    /// <summary>
    /// E-bilet / seyahat makbuzu PDF'i. Oturum açmış yolcu kendi rezervasyonunu, personel tümünü indirir;
    /// oturumsuz erişimde (e-postadaki bağlantı, "Rezervasyonum" sayfası) PNR + soyad doğrulaması istenir.
    /// </summary>
    [HttpGet("pnr/{pnr}/eticket.pdf"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<IActionResult> ETicketPdf(string pnr, [FromQuery] string? lastName, CancellationToken ct)
    {
        var r = await reservations.GetByPnrAsync(pnr, ct);
        var authorized = false;
        if (User.Identity?.IsAuthenticated == true)
        {
            try { EnsureAccess(r); authorized = true; } catch (ForbiddenAccessException) { }
        }
        if (!authorized && !SurnameMatches(r, lastName))
            throw new ForbiddenAccessException("PNR ve soyad eşleşmedi.");
        var pdf = await documents.ETicketPdfAsync(r.PnrCode, ct);
        return File(pdf, "application/pdf", $"e-bilet-{r.PnrCode}.pdf");
    }

    private static bool SurnameMatches(ReservationDto r, string? lastName)
    {
        if (string.IsNullOrWhiteSpace(lastName)) return false;
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        var want = lastName.Trim().ToUpper(tr);
        return new[] { r.PassengerName }.Concat(r.Tickets.Select(t => t.PassengerName))
            .Any(n => n.Trim().ToUpper(tr).EndsWith(" " + want, StringComparison.Ordinal) || n.Trim().ToUpper(tr) == want);
    }

    [HttpGet, Authorize(Roles = RoleGroups.FrontDesk + "," + Roles.FinanceOfficer)]
    public async Task<ActionResult<PagedResult<ReservationSummaryDto>>> Search([FromQuery] string? search, [FromQuery] ReservationStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await reservations.SearchAsync(search, status, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReservationDto>> Get(int id, CancellationToken ct) => Ok(EnsureAccess(await reservations.GetByIdAsync(id, ct)));

    [HttpGet("pnr/{pnr}")]
    public async Task<ActionResult<ReservationDto>> GetByPnr(string pnr, CancellationToken ct) => Ok(EnsureAccess(await reservations.GetByPnrAsync(pnr, ct)));

    /// <summary>
    /// Rezervasyon oluşturur. Yolcu rolü yalnızca kendisi için rezervasyon yapabilir;
    /// başka yolcular adına rezervasyonu gişe personeli yapar.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        if (!IsStaff)
        {
            var own = CurrentPassengerId ?? throw new ForbiddenAccessException("Hesabınıza bağlı yolcu kaydı yok.");
            if (request.PassengerId != own || request.Passengers.Any(p => p.PassengerId != own))
                throw new ForbiddenAccessException("Web üzerinden yalnızca kendiniz için rezervasyon yapabilirsiniz.");
        }
        var created = await reservations.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Not ve koltuk değişikliği.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ReservationDto>> Update(int id, UpdateReservationRequest request, CancellationToken ct)
    {
        EnsureAccess(await reservations.GetByIdAsync(id, ct));
        return Ok(await reservations.UpdateAsync(id, request, ct));
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<ReservationDto>> Cancel(int id, CancelReservationRequest request, CancellationToken ct)
    {
        EnsureAccess(await reservations.GetByIdAsync(id, ct));
        return Ok(await reservations.CancelAsync(id, request.Reason, ct));
    }

    private ReservationDto EnsureAccess(ReservationDto dto)
    {
        EnsureOwnPassengerOrStaff([dto.PassengerId, .. dto.Tickets.Select(t => t.PassengerId)]);
        return dto;
    }
}

[Authorize]
public class TicketsController(ITicketService tickets) : ApiControllerBase
{
    [HttpGet, Authorize(Roles = RoleGroups.FrontDesk)]
    public async Task<ActionResult<PagedResult<TicketDto>>> Search([FromQuery] string? search, [FromQuery] int? flightId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await tickets.SearchAsync(search, flightId, page, pageSize, ct));

    [HttpGet("{ticketNumber}")]
    public async Task<ActionResult<TicketDto>> Get(string ticketNumber, CancellationToken ct)
    {
        var ticket = await tickets.GetByNumberAsync(ticketNumber, ct);
        EnsureOwnPassengerOrStaff(ticket.PassengerId);
        return Ok(ticket);
    }
}

/// <summary>
/// Check-in. Online check-in PNR + soyad ile oturum açmadan yapılabilir (havayollarındaki gibi).
/// Gişe check-in'i (IsOnline=false) yalnızca personel yapabilir.
/// </summary>
[Route("api/checkin")]
public class CheckInController(ICheckInService checkIn, ITicketDocumentService documents) : ApiControllerBase
{
    /// <summary>Biniş kartı PDF'i (gerçek QR kod). Biniş kartı numarası tahmin edilemeyen rastgele bir koddur.</summary>
    [HttpGet("boarding-pass/{boardingPassNumber}/pdf"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<IActionResult> BoardingPassPdf(string boardingPassNumber, CancellationToken ct)
    {
        var pdf = await documents.BoardingPassPdfAsync(boardingPassNumber, ct);
        return File(pdf, "application/pdf", $"binis-karti-{boardingPassNumber}.pdf");
    }

    /// <summary>Bilet doğrulama: check-in yapılabilecek biletleri listeler.</summary>
    [HttpPost("lookup"), AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> Lookup(CheckInRequest request, CancellationToken ct) =>
        Ok(await checkIn.FindTicketsAsync(request, ct));

    /// <summary>Check-in yapar, koltuk atar ve QR kodlu biniş kartı üretir.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("public")]
    public async Task<ActionResult<BoardingPassDto>> CheckIn(CheckInRequest request, CancellationToken ct)
    {
        if (!request.IsOnline && !(User.IsInRole(Roles.CheckInOfficer) || User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.AirportManager)))
            throw new ForbiddenAccessException("Gişe check-in'i yalnızca check-in personeli tarafından yapılabilir.");
        return Ok(await checkIn.CheckInAsync(request, CurrentEmployeeId, ct));
    }

    [HttpGet("boarding-pass/{boardingPassNumber}"), AllowAnonymous]
    public async Task<ActionResult<BoardingPassDto>> BoardingPass(string boardingPassNumber, CancellationToken ct) =>
        Ok(await checkIn.GetBoardingPassAsync(boardingPassNumber, ct));

    [HttpGet("flight/{flightId:int}"), Authorize(Roles = RoleGroups.FrontDesk)]
    public async Task<ActionResult<IReadOnlyList<BoardingPassDto>>> ByFlight(int flightId, CancellationToken ct) =>
        Ok(await checkIn.GetByFlightAsync(flightId, ct));
}

/// <summary>Ödemeler (SİMÜLASYON — gerçek para çekilmez).</summary>
[Authorize]
public class PaymentsController(IPaymentService payments, IReservationService reservations) : ApiControllerBase
{
    [HttpGet, Authorize(Roles = RoleGroups.Finance)]
    public async Task<ActionResult<PagedResult<PaymentDto>>> Search([FromQuery] string? search, [FromQuery] PaymentStatus? status,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await payments.SearchAsync(search, status, from, to, page, pageSize, ct));

    [HttpGet("reservation/{reservationId:int}")]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> ByReservation(int reservationId, CancellationToken ct)
    {
        await EnsureReservationAccessAsync(reservationId, ct);
        return Ok(await payments.GetByReservationAsync(reservationId, ct));
    }

    /// <summary>Rezervasyonun kalan tutarını öder (simülasyon). Biletler kesilir.</summary>
    [HttpPost]
    public async Task<ActionResult<PaymentDto>> Pay(CreatePaymentRequest request, CancellationToken ct)
    {
        await EnsureReservationAccessAsync(request.ReservationId, ct);
        return Ok(await payments.PayAsync(request, ct));
    }

    [HttpPost("{id:int}/refund"), Authorize(Roles = RoleGroups.Finance)]
    public async Task<ActionResult<PaymentDto>> Refund(int id, RefundRequest request, CancellationToken ct) =>
        Ok(await payments.RefundAsync(id, request, ct));

    private async Task EnsureReservationAccessAsync(int reservationId, CancellationToken ct)
    {
        if (IsStaff) return;
        var reservation = await reservations.GetByIdAsync(reservationId, ct);
        EnsureOwnPassengerOrStaff([reservation.PassengerId, .. reservation.Tickets.Select(t => t.PassengerId)]);
    }
}
