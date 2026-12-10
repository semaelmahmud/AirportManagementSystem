using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Application.Mappings;
using AirportManagement.Core.Constants;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Services;

public class BaggageService(IApplicationDbContext db) : IBaggageService
{
    public const decimal MaxWeightKg = 32m;   // Tek parça bagaj için iş kuralı sınırı (DB sınırı 50 kg)

    public async Task<PagedResult<BaggageDto>> SearchAsync(string? search, BaggageStatus? status, int? flightId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Baggages.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(b => b.TrackingNumber.Contains(s) || b.Passenger.LastName.Contains(s) || b.Flight.FlightNumber.Contains(s));
        }
        if (status is { } st) q = q.Where(b => b.Status == st);
        if (flightId is { } fid) q = q.Where(b => b.FlightId == fid);
        return await q.OrderByDescending(b => b.CreatedAt).Select(BaggageMappings.ToListDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<BaggageDto> GetByTrackingNumberAsync(string trackingNumber, CancellationToken ct = default)
    {
        var number = trackingNumber.Trim().ToUpperInvariant();
        var dto = await db.Baggages.AsNoTracking().Where(b => b.TrackingNumber == number)
                          .Select(BaggageMappings.ToListDto).FirstOrNotFoundAsync("Bagaj", number, ct);
        var history = await db.BaggageTracking.AsNoTracking().Where(h => h.BaggageId == dto.Id)
            .OrderBy(h => h.Timestamp)
            .Select(h => new BaggageTrackingDto { Status = h.Status, Location = h.Location, Timestamp = h.Timestamp, Notes = h.Notes })
            .ToListAsync(ct);
        return dto with { History = history };
    }

    public async Task<BaggageDto> RegisterAsync(RegisterBaggageRequest request, int? employeeId, CancellationToken ct = default)
    {
        if (request.WeightKg > MaxWeightKg)
            throw new BusinessRuleException($"Tek parça bagaj en fazla {MaxWeightKg} kg olabilir. Fazlası kargo olarak gönderilmelidir.");

        var ticket = await db.Tickets.Include(t => t.Flight).ThenInclude(f => f.DepartureAirport)
                         .FirstOrDefaultAsync(t => t.Id == request.TicketId, ct) ?? throw new NotFoundException("Bilet", request.TicketId);
        if (ticket.Status is not (TicketStatus.Issued or TicketStatus.CheckedIn))
            throw new BusinessRuleException("Bagaj yalnızca geçerli (ödenmiş) bilete kaydedilebilir.");
        if (ticket.Flight.Status is FlightStatus.Departed or FlightStatus.Arrived or FlightStatus.Cancelled)
            throw new BusinessRuleException("Bu uçuş için bagaj kabul edilemez.");

        string tracking;
        do tracking = CodeGenerator.BaggageTrackingNumber(ticket.Flight.FlightNumber);
        while (await db.Baggages.IgnoreQueryFilters().AnyAsync(b => b.TrackingNumber == tracking, ct));

        var now = DateTime.Now;
        var location = $"Check-in bankosu · {ticket.Flight.DepartureAirport.IataCode}";
        var baggage = new Baggage
        {
            TrackingNumber = tracking,
            PassengerId = ticket.PassengerId,
            FlightId = ticket.FlightId,
            TicketId = ticket.Id,
            WeightKg = request.WeightKg,
            Description = request.Description,
            Status = BaggageStatus.CheckedIn,
            CurrentLocation = location
        };
        baggage.TrackingHistory.Add(new BaggageTracking { Status = BaggageStatus.Registered, Location = location, Timestamp = now, EmployeeId = employeeId, Notes = "Bagaj kaydı oluşturuldu" });
        baggage.TrackingHistory.Add(new BaggageTracking { Status = BaggageStatus.CheckedIn, Location = location, Timestamp = now, EmployeeId = employeeId, Notes = $"{request.WeightKg:N1} kg" });
        db.Baggages.Add(baggage);
        await db.SaveChangesAsync(ct);
        return await GetByTrackingNumberAsync(tracking, ct);
    }

    public async Task<BaggageDto> UpdateStatusAsync(int id, UpdateBaggageStatusRequest request, int? employeeId, CancellationToken ct = default)
    {
        var baggage = await db.Baggages.Include(b => b.Passenger).Include(b => b.Flight)
                          .FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("Bagaj", id);
        if (baggage.Status == BaggageStatus.Delivered && request.Status is not (BaggageStatus.Damaged or BaggageStatus.Lost))
            throw new BusinessRuleException("Teslim edilmiş bagajın durumu yalnızca 'Hasarlı' veya 'Kayıp' olarak değiştirilebilir.");

        baggage.Status = request.Status;
        baggage.CurrentLocation = request.Location.Trim();
        db.BaggageTracking.Add(new BaggageTracking
        {
            BaggageId = baggage.Id,
            Status = request.Status,
            Location = baggage.CurrentLocation,
            Timestamp = DateTime.Now,
            Notes = request.Notes,
            EmployeeId = employeeId
        });

        if (request.Status is BaggageStatus.Lost or BaggageStatus.Damaged)
        {
            var text = request.Status == BaggageStatus.Lost ? "kayıp olarak bildirildi" : "hasarlı olarak kaydedildi";
            NotificationFactory.AddForUser(db, baggage.Passenger.UserId, NotificationType.Baggage, "Bagaj bildirimi",
                $"{baggage.TrackingNumber} numaralı bagajınız {text}. Kayıp eşya ofisi sizinle iletişime geçecek.", baggage.FlightId);
            NotificationFactory.AddForRole(db, Roles.BaggageOfficer, NotificationType.Baggage,
                $"Bagaj {text}", $"{baggage.TrackingNumber} · {baggage.Flight.FlightNumber}", baggage.FlightId);
        }

        await db.SaveChangesAsync(ct);
        return await GetByTrackingNumberAsync(baggage.TrackingNumber, ct);
    }
}

public class TerminalService(IApplicationDbContext db) : ITerminalService
{
    public async Task<IReadOnlyList<TerminalDto>> GetTerminalsAsync(CancellationToken ct = default) =>
        await db.Terminals.AsNoTracking().OrderBy(t => t.Code).Select(t => new TerminalDto
        {
            Id = t.Id, Code = t.Code, Name = t.Name, IsInternational = t.IsInternational, IsActive = t.IsActive, GateCount = t.Gates.Count
        }).ToListAsync(ct);

    public async Task<TerminalDto> CreateTerminalAsync(TerminalRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Terminals.AnyAsync(t => t.Code == code, ct)) throw new ConflictException($"{code} terminali zaten var.");
        var terminal = new Terminal { Code = code, Name = request.Name.Trim(), IsInternational = request.IsInternational, IsActive = request.IsActive };
        db.Terminals.Add(terminal);
        await db.SaveChangesAsync(ct);
        return (await GetTerminalsAsync(ct)).First(t => t.Id == terminal.Id);
    }

    public async Task<TerminalDto> UpdateTerminalAsync(int id, TerminalRequest request, CancellationToken ct = default)
    {
        var terminal = await db.Terminals.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Terminal", id);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Terminals.AnyAsync(t => t.Id != id && t.Code == code, ct)) throw new ConflictException($"{code} terminali zaten var.");
        terminal.Code = code;
        terminal.Name = request.Name.Trim();
        terminal.IsInternational = request.IsInternational;
        terminal.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return (await GetTerminalsAsync(ct)).First(t => t.Id == id);
    }

    public async Task<IReadOnlyList<GateDto>> GetGatesAsync(int? terminalId, CancellationToken ct = default)
    {
        var since = DateTime.Now.AddHours(-1);
        var q = db.Gates.AsNoTracking();
        if (terminalId is { } tid) q = q.Where(g => g.TerminalId == tid);
        return await q.OrderBy(g => g.Terminal.Code).ThenBy(g => g.GateNumber).Select(g => new GateDto
        {
            Id = g.Id,
            GateNumber = g.GateNumber,
            TerminalId = g.TerminalId,
            TerminalCode = g.Terminal.Code,
            Status = g.Status,
            CurrentFlightNumber = g.Flights
                .Where(f => f.ScheduledDeparture >= since && f.Status != FlightStatus.Cancelled
                            && f.Status != FlightStatus.Departed && f.Status != FlightStatus.Arrived)
                .OrderBy(f => f.ScheduledDeparture).Select(f => f.FlightNumber).FirstOrDefault(),
            CurrentFlightDeparture = g.Flights
                .Where(f => f.ScheduledDeparture >= since && f.Status != FlightStatus.Cancelled
                            && f.Status != FlightStatus.Departed && f.Status != FlightStatus.Arrived)
                .OrderBy(f => f.ScheduledDeparture).Select(f => (DateTime?)f.ScheduledDeparture).FirstOrDefault()
        }).ToListAsync(ct);
    }

    public async Task<GateDto> CreateGateAsync(GateRequest request, CancellationToken ct = default)
    {
        await ValidateGateAsync(request, null, ct);
        var gate = new Gate { GateNumber = request.GateNumber.Trim().ToUpperInvariant(), TerminalId = request.TerminalId, Status = request.Status };
        db.Gates.Add(gate);
        await db.SaveChangesAsync(ct);
        return (await GetGatesAsync(null, ct)).First(g => g.Id == gate.Id);
    }

    public async Task<GateDto> UpdateGateAsync(int id, GateRequest request, CancellationToken ct = default)
    {
        var gate = await db.Gates.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw new NotFoundException("Kapı", id);
        await ValidateGateAsync(request, id, ct);
        if (request.Status is GateStatus.Maintenance or GateStatus.Closed)
        {
            var upcoming = await db.Flights.AnyAsync(f => f.GateId == id && f.ScheduledDeparture > DateTime.Now
                && f.Status != FlightStatus.Cancelled && f.Status != FlightStatus.Departed, ct);
            if (upcoming) throw new BusinessRuleException("Bu kapıya atanmış yaklaşan uçuşlar var; önce uçuşları başka kapıya taşıyın.");
        }
        gate.GateNumber = request.GateNumber.Trim().ToUpperInvariant();
        gate.TerminalId = request.TerminalId;
        gate.Status = request.Status;
        await db.SaveChangesAsync(ct);
        return (await GetGatesAsync(null, ct)).First(g => g.Id == id);
    }

    private async Task ValidateGateAsync(GateRequest r, int? id, CancellationToken ct)
    {
        if (!await db.Terminals.AnyAsync(t => t.Id == r.TerminalId, ct)) throw new NotFoundException("Terminal", r.TerminalId);
        var number = r.GateNumber.Trim().ToUpperInvariant();
        if (await db.Gates.AnyAsync(g => g.Id != id && g.TerminalId == r.TerminalId && g.GateNumber == number, ct))
            throw new ConflictException($"{number} kapısı bu terminalde zaten var.");
    }

    public async Task<IReadOnlyList<FlightDto>> GetGateScheduleAsync(int gateId, DateOnly date, CancellationToken ct = default)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        return await db.Flights.AsNoTracking()
            .Where(f => f.GateId == gateId && f.ScheduledDeparture >= start && f.ScheduledDeparture < end)
            .OrderBy(f => f.ScheduledDeparture).Select(FlightMappings.ToDto).ToListAsync(ct);
    }
}

public class EmployeeService(IApplicationDbContext db) : IEmployeeService
{
    public async Task<PagedResult<EmployeeDto>> SearchAsync(string? search, int? departmentId, EmploymentStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Employees.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(e => e.FirstName.Contains(s) || e.LastName.Contains(s) || e.EmployeeNumber.Contains(s)
                          || e.Email.Contains(s) || e.Position.Contains(s));
        }
        if (departmentId is { } d) q = q.Where(e => e.DepartmentId == d);
        if (status is { } st) q = q.Where(e => e.Status == st);
        return await q.OrderBy(e => e.LastName).Select(EmployeeMappings.ToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public Task<EmployeeDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Employees.AsNoTracking().Where(e => e.Id == id).Select(EmployeeMappings.ToDto).FirstOrNotFoundAsync("Personel", id, ct);

    public async Task<EmployeeDto> CreateAsync(EmployeeRequest request, CancellationToken ct = default)
    {
        await ValidateAsync(request, null, ct);
        var employee = new Employee();
        employee.Apply(request);
        db.Employees.Add(employee);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(employee.Id, ct);
    }

    public async Task<EmployeeDto> UpdateAsync(int id, EmployeeRequest request, CancellationToken ct = default)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Personel", id);
        await ValidateAsync(request, id, ct);
        employee.Apply(request);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    /// <summary>Personel silinmez; durumu "Terminated" yapılır ve kayıt pasifleştirilir.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Personel", id);
        employee.Status = EmploymentStatus.Terminated;
        db.Employees.Remove(employee);
        await db.SaveChangesAsync(ct);
    }

    private async Task ValidateAsync(EmployeeRequest r, int? id, CancellationToken ct)
    {
        if (!await db.Departments.AnyAsync(d => d.Id == r.DepartmentId, ct)) throw new NotFoundException("Departman", r.DepartmentId);
        var number = r.EmployeeNumber.Trim().ToUpperInvariant();
        var email = r.Email.Trim().ToLowerInvariant();
        if (await db.Employees.AnyAsync(e => e.Id != id && e.EmployeeNumber == number, ct)) throw new ConflictException($"{number} sicil numarası kullanılıyor.");
        if (await db.Employees.AnyAsync(e => e.Id != id && e.Email == email, ct)) throw new ConflictException("Bu e-posta başka bir personelde kayıtlı.");
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct = default) =>
        await db.Departments.AsNoTracking().OrderBy(d => d.Name).Select(d => new DepartmentDto
        {
            Id = d.Id, Name = d.Name, Description = d.Description, EmployeeCount = d.Employees.Count
        }).ToListAsync(ct);

    public async Task<DepartmentDto> CreateDepartmentAsync(DepartmentRequest request, CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        if (await db.Departments.AnyAsync(d => d.Name == name, ct)) throw new ConflictException($"{name} departmanı zaten var.");
        var department = new Department { Name = name, Description = request.Description };
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        return new DepartmentDto { Id = department.Id, Name = department.Name, Description = department.Description };
    }

    public async Task<DepartmentDto> UpdateDepartmentAsync(int id, DepartmentRequest request, CancellationToken ct = default)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException("Departman", id);
        var name = request.Name.Trim();
        if (await db.Departments.AnyAsync(d => d.Id != id && d.Name == name, ct)) throw new ConflictException($"{name} departmanı zaten var.");
        department.Name = name;
        department.Description = request.Description;
        await db.SaveChangesAsync(ct);
        return (await GetDepartmentsAsync(ct)).First(d => d.Id == id);
    }

    public async Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(CancellationToken ct = default) =>
        await db.Shifts.AsNoTracking().OrderBy(s => s.StartTime)
            .Select(s => new ShiftDto { Id = s.Id, Name = s.Name, StartTime = s.StartTime, EndTime = s.EndTime }).ToListAsync(ct);

    public async Task<ShiftDto> CreateShiftAsync(ShiftRequest request, CancellationToken ct = default)
    {
        var shift = new Shift { Name = request.Name.Trim(), StartTime = request.StartTime, EndTime = request.EndTime };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync(ct);
        return new ShiftDto { Id = shift.Id, Name = shift.Name, StartTime = shift.StartTime, EndTime = shift.EndTime };
    }

    public async Task<IReadOnlyList<EmployeeShiftDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? employeeId, CancellationToken ct = default)
    {
        var q = db.EmployeeShifts.AsNoTracking().Where(s => s.WorkDate >= from && s.WorkDate <= to);
        if (employeeId is { } eid) q = q.Where(s => s.EmployeeId == eid);
        return await q.OrderBy(s => s.WorkDate).ThenBy(s => s.Shift.StartTime).Select(EmployeeMappings.ShiftToDto).ToListAsync(ct);
    }

    public async Task<EmployeeShiftDto> AssignShiftAsync(AssignShiftRequest request, CancellationToken ct = default)
    {
        var employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct)
                       ?? throw new NotFoundException("Personel", request.EmployeeId);
        if (employee.Status != EmploymentStatus.Active)
            throw new BusinessRuleException("Yalnızca aktif personele vardiya atanabilir.");
        if (!await db.Shifts.AnyAsync(s => s.Id == request.ShiftId, ct)) throw new NotFoundException("Vardiya", request.ShiftId);
        if (await db.EmployeeShifts.AnyAsync(s => s.EmployeeId == request.EmployeeId && s.WorkDate == request.WorkDate, ct))
            throw new ConflictException("Bu personelin o gün zaten bir vardiyası var.");

        var assignment = new EmployeeShift { EmployeeId = request.EmployeeId, ShiftId = request.ShiftId, WorkDate = request.WorkDate, Notes = request.Notes };
        db.EmployeeShifts.Add(assignment);
        await db.SaveChangesAsync(ct);
        return await db.EmployeeShifts.AsNoTracking().Where(s => s.Id == assignment.Id).Select(EmployeeMappings.ShiftToDto).FirstAsync(ct);
    }

    public async Task RemoveShiftAssignmentAsync(int assignmentId, CancellationToken ct = default)
    {
        var assignment = await db.EmployeeShifts.FirstOrDefaultAsync(s => s.Id == assignmentId, ct)
                         ?? throw new NotFoundException("Vardiya ataması", assignmentId);
        db.EmployeeShifts.Remove(assignment);
        await db.SaveChangesAsync(ct);
    }
}

public class SecurityService(IApplicationDbContext db) : ISecurityService
{
    public async Task<PagedResult<SecurityCheckDto>> SearchAsync(int? flightId, SecurityCheckResult? result, DateOnly? date, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.SecurityChecks.AsNoTracking();
        if (flightId is { } fid) q = q.Where(s => s.FlightId == fid);
        if (result is { } r) q = q.Where(s => s.Result == r);
        if (date is { } d)
        {
            var start = d.ToDateTime(TimeOnly.MinValue);
            var end = start.AddDays(1);
            q = q.Where(s => s.CheckTime >= start && s.CheckTime < end);
        }
        return await q.OrderByDescending(s => s.CheckTime).Select(OperationMappings.SecurityToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<SecurityCheckDto> CreateAsync(CreateSecurityCheckRequest request, CancellationToken ct = default)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == request.EmployeeId, ct)) throw new NotFoundException("Personel", request.EmployeeId);

        Baggage? baggage = null;
        if (request.CheckType == SecurityCheckType.Baggage)
        {
            baggage = await db.Baggages.FirstOrDefaultAsync(b => b.Id == request.BaggageId, ct)
                      ?? throw new NotFoundException("Bagaj", request.BaggageId ?? 0);
        }
        else if (!await db.Passengers.AnyAsync(p => p.Id == request.PassengerId, ct))
        {
            throw new NotFoundException("Yolcu", request.PassengerId ?? 0);
        }

        var now = DateTime.Now;
        var check = new SecurityCheck
        {
            CheckType = request.CheckType,
            PassengerId = request.CheckType == SecurityCheckType.Passenger ? request.PassengerId : baggage?.PassengerId,
            BaggageId = baggage?.Id,
            FlightId = request.FlightId ?? baggage?.FlightId,
            EmployeeId = request.EmployeeId,
            CheckTime = now,
            Result = request.Result,
            Checkpoint = request.Checkpoint,
            Notes = request.Notes
        };
        db.SecurityChecks.Add(check);

        // Bagaj kontrolden geçtiyse bagaj durumu otomatik ilerler
        if (baggage is not null && request.Result == SecurityCheckResult.Passed && baggage.Status is BaggageStatus.Registered or BaggageStatus.CheckedIn)
        {
            baggage.Status = BaggageStatus.SecurityChecked;
            baggage.CurrentLocation = request.Checkpoint ?? "Bagaj güvenlik taraması";
            db.BaggageTracking.Add(new BaggageTracking
            {
                BaggageId = baggage.Id, Status = BaggageStatus.SecurityChecked, Location = baggage.CurrentLocation,
                Timestamp = now, EmployeeId = request.EmployeeId, Notes = "Güvenlik kontrolünden geçti"
            });
        }

        if (request.Result == SecurityCheckResult.Failed)
        {
            NotificationFactory.AddForRole(db, Roles.SecurityOfficer, NotificationType.Admin, "Güvenlik kontrolü başarısız",
                $"{request.CheckType} kontrolü · {request.Checkpoint ?? "-"} · {request.Notes ?? ""}".Trim(), check.FlightId);
            NotificationFactory.AddForManagers(db, NotificationType.Admin, "Güvenlik uyarısı",
                $"Başarısız {request.CheckType} kontrolü kaydedildi.", check.FlightId);
        }

        await db.SaveChangesAsync(ct);
        return await db.SecurityChecks.AsNoTracking().Where(s => s.Id == check.Id).Select(OperationMappings.SecurityToDto).FirstAsync(ct);
    }

    public async Task<IReadOnlyList<SecurityCheckDto>> GetPassengerHistoryAsync(int passengerId, CancellationToken ct = default) =>
        await db.SecurityChecks.AsNoTracking().Where(s => s.PassengerId == passengerId)
            .OrderByDescending(s => s.CheckTime).Select(OperationMappings.SecurityToDto).ToListAsync(ct);
}

public class LostItemService(IApplicationDbContext db) : ILostItemService
{
    public async Task<PagedResult<LostItemDto>> SearchAsync(string? search, LostItemType? type, LostItemStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.LostItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(l => l.ReferenceCode.Contains(s) || l.Description.Contains(s) || l.Category.Contains(s) || l.Location.Contains(s));
        }
        if (type is { } t) q = q.Where(l => l.Type == t);
        if (status is { } st) q = q.Where(l => l.Status == st);
        return await q.OrderByDescending(l => l.ReportedAt).Select(OperationMappings.LostItemToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public Task<LostItemDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.LostItems.AsNoTracking().Where(l => l.Id == id).Select(OperationMappings.LostItemToDto).FirstOrNotFoundAsync("Kayıp eşya", id, ct);

    public async Task<LostItemDto> CreateAsync(CreateLostItemRequest request, CancellationToken ct = default)
    {
        if (request.PassengerId is { } pid && !await db.Passengers.AnyAsync(p => p.Id == pid, ct)) throw new NotFoundException("Yolcu", pid);
        if (request.FoundByEmployeeId is { } eid && !await db.Employees.AnyAsync(e => e.Id == eid, ct)) throw new NotFoundException("Personel", eid);

        var now = DateTime.Now;
        string code;
        do code = CodeGenerator.LostItemReference(now);
        while (await db.LostItems.IgnoreQueryFilters().AnyAsync(l => l.ReferenceCode == code, ct));

        var item = new LostItem
        {
            ReferenceCode = code,
            Type = request.Type,
            Category = request.Category.Trim(),
            Description = request.Description.Trim(),
            Color = request.Color,
            Location = request.Location.Trim(),
            ReportedAt = request.ReportedAt ?? now,
            StorageLocation = request.StorageLocation,
            PassengerId = request.PassengerId,
            FoundByEmployeeId = request.FoundByEmployeeId,
            Status = LostItemStatus.Open
        };
        db.LostItems.Add(item);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(item.Id, ct);
    }

    public async Task<LostItemDto> UpdateStatusAsync(int id, UpdateLostItemStatusRequest request, CancellationToken ct = default)
    {
        var item = await db.LostItems.FirstOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Kayıp eşya", id);
        item.Status = request.Status;
        if (request.StorageLocation is not null) item.StorageLocation = request.StorageLocation;
        if (request.Status == LostItemStatus.Returned) item.ReturnedAt ??= DateTime.Now;
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<IReadOnlyList<LostItemClaimDto>> GetClaimsAsync(int? lostItemId, ClaimStatus? status, CancellationToken ct = default)
    {
        var q = db.LostItemClaims.AsNoTracking();
        if (lostItemId is { } lid) q = q.Where(c => c.LostItemId == lid);
        if (status is { } st) q = q.Where(c => c.Status == st);
        return await q.OrderByDescending(c => c.ClaimDate).Select(OperationMappings.ClaimToDto).ToListAsync(ct);
    }

    public async Task<LostItemClaimDto> CreateClaimAsync(CreateClaimRequest request, CancellationToken ct = default)
    {
        var item = await db.LostItems.FirstOrDefaultAsync(l => l.Id == request.LostItemId, ct) ?? throw new NotFoundException("Kayıp eşya", request.LostItemId);
        if (item.Type != LostItemType.Found)
            throw new BusinessRuleException("Sahiplik talebi yalnızca 'bulunan eşya' kayıtları için oluşturulabilir.");
        if (item.Status is LostItemStatus.Returned or LostItemStatus.Disposed)
            throw new BusinessRuleException("Bu eşya teslim edilmiş veya imha edilmiş.");
        if (!await db.Passengers.AnyAsync(p => p.Id == request.PassengerId, ct)) throw new NotFoundException("Yolcu", request.PassengerId);
        if (await db.LostItemClaims.AnyAsync(c => c.LostItemId == item.Id && c.PassengerId == request.PassengerId && c.Status == ClaimStatus.Pending, ct))
            throw new ConflictException("Bu eşya için zaten bekleyen bir talebiniz var.");

        var claim = new LostItemClaim
        {
            LostItemId = item.Id,
            PassengerId = request.PassengerId,
            ClaimDate = DateTime.Now,
            ProofDescription = request.ProofDescription.Trim(),
            Status = ClaimStatus.Pending
        };
        db.LostItemClaims.Add(claim);
        item.Status = LostItemStatus.Claimed;
        await db.SaveChangesAsync(ct);
        return await db.LostItemClaims.AsNoTracking().Where(c => c.Id == claim.Id).Select(OperationMappings.ClaimToDto).FirstAsync(ct);
    }

    public async Task<LostItemClaimDto> ResolveClaimAsync(int claimId, ResolveClaimRequest request, CancellationToken ct = default)
    {
        var claim = await db.LostItemClaims.Include(c => c.LostItem).ThenInclude(l => l.Claims).Include(c => c.Passenger)
                        .FirstOrDefaultAsync(c => c.Id == claimId, ct) ?? throw new NotFoundException("Sahiplik talebi", claimId);
        if (claim.Status != ClaimStatus.Pending) throw new BusinessRuleException("Bu talep zaten sonuçlandırılmış.");

        var now = DateTime.Now;
        claim.Status = request.Approve ? ClaimStatus.Approved : ClaimStatus.Rejected;
        claim.ResolvedAt = now;
        claim.ResolvedByEmployeeId = request.EmployeeId;
        claim.ResolutionNotes = request.Notes;

        var item = claim.LostItem;
        if (request.Approve)
        {
            item.Status = LostItemStatus.Returned;
            item.ReturnedAt = now;
            foreach (var other in item.Claims.Where(c => c.Id != claim.Id && c.Status == ClaimStatus.Pending))
            {
                other.Status = ClaimStatus.Rejected;
                other.ResolvedAt = now;
                other.ResolutionNotes = "Eşya başka bir talep sahibine teslim edildi.";
            }
        }
        else if (!item.Claims.Any(c => c.Id != claim.Id && c.Status == ClaimStatus.Pending))
        {
            item.Status = LostItemStatus.Open;
        }

        NotificationFactory.AddForUser(db, claim.Passenger.UserId, NotificationType.Admin, "Kayıp eşya talebiniz",
            request.Approve ? $"{item.ReferenceCode} talebiniz onaylandı. Eşyanızı Kayıp Eşya Ofisi'nden teslim alabilirsiniz."
                            : $"{item.ReferenceCode} talebiniz reddedildi. {request.Notes}".Trim());

        await db.SaveChangesAsync(ct);
        return await db.LostItemClaims.AsNoTracking().Where(c => c.Id == claimId).Select(OperationMappings.ClaimToDto).FirstAsync(ct);
    }
}

public class NotificationService(IApplicationDbContext db) : INotificationService
{
    private IQueryable<Notification> ForUser(int userId, IEnumerable<string> roles)
    {
        var roleList = roles.ToList();
        return db.Notifications.Where(n => n.UserId == userId
            || (n.UserId == null && (n.TargetRole == null || roleList.Contains(n.TargetRole))));
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(int userId, IEnumerable<string> roles, bool unreadOnly, CancellationToken ct = default)
    {
        var q = ForUser(userId, roles).AsNoTracking();
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        return await q.OrderByDescending(n => n.CreatedAt).Take(100).Select(OperationMappings.NotificationToDto).ToListAsync(ct);
    }

    public async Task<NotificationDto> CreateAsync(CreateNotificationRequest request, CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = request.UserId,
            TargetRole = request.TargetRole,
            Type = request.Type,
            Title = request.Title.Trim(),
            Message = request.Message.Trim(),
            FlightId = request.FlightId
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);
        return await db.Notifications.AsNoTracking().Where(n => n.Id == notification.Id).Select(OperationMappings.NotificationToDto).FirstAsync(ct);
    }

    public async Task MarkAsReadAsync(int id, CancellationToken ct = default)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct) ?? throw new NotFoundException("Bildirim", id);
        notification.IsRead = true;
        notification.ReadAt = DateTime.Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(int userId, IEnumerable<string> roles, CancellationToken ct = default)
    {
        var items = await ForUser(userId, roles).Where(n => !n.IsRead).ToListAsync(ct);
        var now = DateTime.Now;
        foreach (var n in items) { n.IsRead = true; n.ReadAt = now; }
        await db.SaveChangesAsync(ct);
    }
}
