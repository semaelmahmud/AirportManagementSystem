using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Application.Mappings;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Services;

// =====================================================================
// REZERVASYON → ÖDEME → BİLET → CHECK-IN zinciri
// =====================================================================

public class ReservationService(IApplicationDbContext db, IPaymentGateway gateway) : IReservationService
{
    private static readonly FlightStatus[] BookableStatuses = [FlightStatus.Planned, FlightStatus.Scheduled, FlightStatus.Delayed];

    public async Task<PagedResult<ReservationSummaryDto>> SearchAsync(string? search, ReservationStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Reservations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(r => r.PnrCode.Contains(s) || r.Flight.FlightNumber.Contains(s)
                          || r.Passenger.LastName.Contains(s) || r.Passenger.FirstName.Contains(s));
        }
        if (status is { } st) q = q.Where(r => r.Status == st);
        return await q.OrderByDescending(r => r.ReservationDate)
                      .Select(ReservationMappings.ToSummary).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<ReservationDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var dto = await db.Reservations.AsNoTracking().Where(r => r.Id == id).Select(r => new ReservationDto
        {
            Id = r.Id,
            PnrCode = r.PnrCode,
            PassengerId = r.PassengerId,
            PassengerName = r.Passenger.FirstName + " " + r.Passenger.LastName,
            PassengerEmail = r.Passenger.Email,
            FlightId = r.FlightId,
            FlightNumber = r.Flight.FlightNumber,
            Route = r.Flight.DepartureAirport.IataCode + " → " + r.Flight.ArrivalAirport.IataCode,
            ScheduledDeparture = r.Flight.ScheduledDeparture,
            ReservationDate = r.ReservationDate,
            Status = r.Status,
            TotalAmount = r.TotalAmount,
            PaidAmount = r.Payments.Where(p => p.Status == PaymentStatus.Completed || p.Status == PaymentStatus.PartiallyRefunded)
                                   .Sum(p => p.Amount - p.RefundedAmount),
            Notes = r.Notes
        }).FirstOrNotFoundAsync("Rezervasyon", id, ct);

        var tickets = await db.Tickets.AsNoTracking().Where(t => t.ReservationId == id)
            .OrderBy(t => t.Id).Select(TicketMappings.ToDto).ToListAsync(ct);
        return dto with { Tickets = tickets };
    }

    public async Task<ReservationDto> GetByPnrAsync(string pnr, CancellationToken ct = default)
    {
        var code = pnr.Trim().ToUpperInvariant();
        var id = await db.Reservations.Where(r => r.PnrCode == code).Select(r => (int?)r.Id).FirstOrDefaultAsync(ct)
                 ?? throw new NotFoundException("Rezervasyon", code);
        return await GetByIdAsync(id, ct);
    }

    public async Task<IReadOnlyList<ReservationSummaryDto>> GetByPassengerAsync(int passengerId, CancellationToken ct = default) =>
        await db.Reservations.AsNoTracking()
            .Where(r => r.PassengerId == passengerId || r.Tickets.Any(t => t.PassengerId == passengerId))
            .OrderByDescending(r => r.Flight.ScheduledDeparture)
            .Select(ReservationMappings.ToSummary).ToListAsync(ct);

    public async Task<ReservationDto> CreateAsync(CreateReservationRequest request, CancellationToken ct = default)
    {
        var flight = await db.Flights.Include(f => f.Aircraft).FirstOrDefaultAsync(f => f.Id == request.FlightId, ct)
                     ?? throw new NotFoundException("Uçuş", request.FlightId);
        if (!BookableStatuses.Contains(flight.Status))
            throw new BusinessRuleException("Bu uçuş için rezervasyon yapılamaz (biniş başlamış, kalkmış veya iptal edilmiş).");
        if (flight.ScheduledDeparture <= DateTime.Now.AddHours(1))
            throw new BusinessRuleException("Kalkışa 1 saatten az kalan uçuşlara rezervasyon yapılamaz.");

        if (!await db.Passengers.AnyAsync(p => p.Id == request.PassengerId, ct))
            throw new NotFoundException("Yolcu", request.PassengerId);

        List<ReservationPassengerRequest> travellers = request.Passengers.Count > 0
            ? request.Passengers
            : [new ReservationPassengerRequest { PassengerId = request.PassengerId, SeatClass = SeatClass.Economy }];

        var passengerIds = travellers.Select(t => t.PassengerId).Distinct().ToList();
        if (passengerIds.Count != travellers.Count)
            throw new BusinessRuleException("Aynı yolcu bir rezervasyonda iki kez yer alamaz.");
        var existingCount = await db.Passengers.CountAsync(p => passengerIds.Contains(p.Id), ct);
        if (existingCount != passengerIds.Count)
            throw new NotFoundException("Yolcu", string.Join(",", passengerIds));

        // Aynı yolcunun bu uçuşta zaten aktif bileti var mı?
        var alreadyBooked = await db.Tickets.AnyAsync(t => t.FlightId == flight.Id && passengerIds.Contains(t.PassengerId)
            && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded, ct);
        if (alreadyBooked)
            throw new ConflictException("Yolculardan biri bu uçuşta zaten bilet sahibi.");

        // Sınıf bazında kapasite kontrolü
        var soldByClass = await db.Tickets
            .Where(t => t.FlightId == flight.Id && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .GroupBy(t => t.SeatClass)
            .Select(g => new { SeatClass = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SeatClass, x => x.Count, ct);
        foreach (var group in travellers.GroupBy(t => t.SeatClass))
        {
            var capacity = SeatLayout.CapacityOf(flight.Aircraft, group.Key);
            var sold = soldByClass.GetValueOrDefault(group.Key);
            if (sold + group.Count() > capacity)
                throw new BusinessRuleException($"{group.Key} sınıfında yeterli boş koltuk yok (kalan: {Math.Max(0, capacity - sold)}).");
        }

        // Koltuk seçimi kontrolü: geçerli mi, sınıfı uyuyor mu, boş mu?
        var layout = new SeatLayout(flight.Aircraft);
        var requestedSeats = travellers.Where(t => !string.IsNullOrWhiteSpace(t.SeatNumber))
                                       .Select(t => SeatLayout.Normalize(t.SeatNumber!)).ToList();
        if (requestedSeats.Count != requestedSeats.Distinct().Count())
            throw new BusinessRuleException("Aynı koltuk iki yolcuya seçilemez.");
        foreach (var traveller in travellers.Where(t => !string.IsNullOrWhiteSpace(t.SeatNumber)))
        {
            var seat = SeatLayout.Normalize(traveller.SeatNumber!);
            if (!layout.TryGetClass(seat, out var seatClass))
                throw new BusinessRuleException($"{seat} bu uçakta geçerli bir koltuk değil.");
            if (seatClass != traveller.SeatClass)
                throw new BusinessRuleException($"{seat} koltuğu {seatClass} sınıfındadır; seçilen sınıf {traveller.SeatClass}.");
        }
        await EnsureSeatsFreeAsync(flight.Id, requestedSeats, excludeTicketIds: [], ct);

        // Rezervasyon + biletler
        var reservation = new Reservation
        {
            PnrCode = await UniquePnrAsync(ct),
            PassengerId = request.PassengerId,
            FlightId = flight.Id,
            ReservationDate = DateTime.Now,
            Status = ReservationStatus.Pending,
            Notes = request.Notes
        };
        foreach (var traveller in travellers)
        {
            reservation.Tickets.Add(new Ticket
            {
                TicketNumber = await UniqueTicketNumberAsync(flight.FlightNumber, ct),
                PassengerId = traveller.PassengerId,
                FlightId = flight.Id,
                SeatClass = traveller.SeatClass,
                SeatNumber = string.IsNullOrWhiteSpace(traveller.SeatNumber) ? null : SeatLayout.Normalize(traveller.SeatNumber),
                Price = Math.Round(flight.BasePrice * SeatLayout.PriceMultiplier(traveller.SeatClass), 2),
                Status = TicketStatus.Reserved
            });
        }
        reservation.TotalAmount = reservation.Tickets.Sum(t => t.Price);
        db.Reservations.Add(reservation);

        var bookerUserId = await db.Passengers.Where(p => p.Id == request.PassengerId).Select(p => p.UserId).FirstAsync(ct);
        NotificationFactory.AddForUser(db, bookerUserId, NotificationType.Reservation, "Rezervasyon oluşturuldu",
            $"PNR: {reservation.PnrCode} · {flight.FlightNumber} · {flight.ScheduledDeparture:dd.MM.yyyy HH:mm}. Biletleriniz ödeme sonrası kesilecektir.", flight.Id);

        await SaveHandlingSeatRaceAsync(ct);
        return await GetByIdAsync(reservation.Id, ct);
    }

    public async Task<ReservationDto> UpdateAsync(int id, UpdateReservationRequest request, CancellationToken ct = default)
    {
        var reservation = await db.Reservations
            .Include(r => r.Tickets).ThenInclude(t => t.CheckIn)
            .Include(r => r.Flight).ThenInclude(f => f.Aircraft)
            .FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rezervasyon", id);
        if (reservation.Status is ReservationStatus.Cancelled or ReservationStatus.Completed)
            throw new BusinessRuleException("İptal edilmiş veya tamamlanmış rezervasyon güncellenemez.");

        reservation.Notes = request.Notes ?? reservation.Notes;

        if (request.SeatChanges.Count > 0)
        {
            var layout = new SeatLayout(reservation.Flight.Aircraft);
            var newSeats = request.SeatChanges.Select(c => SeatLayout.Normalize(c.SeatNumber)).ToList();
            if (newSeats.Count != newSeats.Distinct().Count())
                throw new BusinessRuleException("Aynı koltuk iki yolcuya seçilemez.");

            foreach (var change in request.SeatChanges)
            {
                var ticket = reservation.Tickets.FirstOrDefault(t => t.Id == change.TicketId)
                             ?? throw new NotFoundException("Bilet", change.TicketId);
                if (ticket.CheckIn is not null)
                    throw new BusinessRuleException($"{ticket.TicketNumber} için check-in yapılmış; koltuk değişikliği gişeden yapılmalıdır.");
                var seat = SeatLayout.Normalize(change.SeatNumber);
                if (!layout.TryGetClass(seat, out var seatClass) || seatClass != ticket.SeatClass)
                    throw new BusinessRuleException($"{seat} koltuğu bu biletin sınıfı ({ticket.SeatClass}) için geçerli değil.");
            }
            await EnsureSeatsFreeAsync(reservation.FlightId, newSeats, request.SeatChanges.Select(c => c.TicketId).ToList(), ct);

            foreach (var change in request.SeatChanges)
                reservation.Tickets.First(t => t.Id == change.TicketId).SeatNumber = SeatLayout.Normalize(change.SeatNumber);
        }

        await SaveHandlingSeatRaceAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ReservationDto> CancelAsync(int id, string? reason, CancellationToken ct = default)
    {
        var reservation = await db.Reservations
            .Include(r => r.Tickets).Include(r => r.Payments).Include(r => r.Flight).Include(r => r.Passenger)
            .FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rezervasyon", id);
        if (reservation.Status == ReservationStatus.Cancelled)
            throw new BusinessRuleException("Rezervasyon zaten iptal edilmiş.");
        if (reservation.Flight.Status is FlightStatus.Departed or FlightStatus.Arrived || reservation.Status == ReservationStatus.Completed)
            throw new BusinessRuleException("Gerçekleşmiş bir uçuşun rezervasyonu iptal edilemez.");

        var now = DateTime.Now;
        reservation.Status = ReservationStatus.Cancelled;
        reservation.Notes = string.IsNullOrWhiteSpace(reason) ? reservation.Notes : $"{reservation.Notes} | İptal: {reason}".Trim(' ', '|');

        var hadPayment = false;
        foreach (var payment in reservation.Payments.Where(p => p.Status is PaymentStatus.Completed or PaymentStatus.PartiallyRefunded))
        {
            hadPayment = true;
            await gateway.RefundAsync(payment.TransactionReference, payment.Amount - payment.RefundedAmount, "TRY", ct);
            payment.RefundedAmount = payment.Amount;
            payment.RefundedAt = now;
            payment.RefundReason = reason ?? "Rezervasyon iptali";
            payment.Status = PaymentStatus.Refunded;
        }
        foreach (var ticket in reservation.Tickets.Where(t => t.Status is not (TicketStatus.Cancelled or TicketStatus.Refunded)))
            ticket.Status = hadPayment ? TicketStatus.Refunded : TicketStatus.Cancelled;

        NotificationFactory.AddForUser(db, reservation.Passenger.UserId, NotificationType.Reservation, "Rezervasyon iptal edildi",
            $"PNR {reservation.PnrCode} iptal edildi.{(hadPayment ? " Ödemeniz iade edildi (simülasyon)." : "")}", reservation.FlightId);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    /// <summary>Koltuklar başka bir aktif bilette kullanılıyor mu?</summary>
    private async Task EnsureSeatsFreeAsync(int flightId, List<string> seats, List<int> excludeTicketIds, CancellationToken ct)
    {
        if (seats.Count == 0) return;
        var taken = await db.Tickets
            .Where(t => t.FlightId == flightId && t.SeatNumber != null && seats.Contains(t.SeatNumber)
                        && !excludeTicketIds.Contains(t.Id)
                        && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .Select(t => t.SeatNumber!)
            .ToListAsync(ct);
        if (taken.Count > 0)
            throw new ConflictException($"Seçilen koltuk(lar) dolu: {string.Join(", ", taken)}");
    }

    /// <summary>
    /// İki kişi AYNI ANDA aynı koltuğu seçerse: servis kontrolünü ikisi de geçebilir,
    /// ama veritabanındaki filtreli UNIQUE indeks ikinciyi reddeder. O hatayı
    /// kullanıcıya anlaşılır bir 409 mesajına çeviriyoruz.
    /// </summary>
    private async Task SaveHandlingSeatRaceAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_Tickets_FlightId_SeatNumber") == true)
        {
            throw new ConflictException("Seçtiğiniz koltuk az önce başka bir yolcuya satıldı. Lütfen başka bir koltuk seçin.");
        }
    }

    private async Task<string> UniquePnrAsync(CancellationToken ct)
    {
        string code;
        do code = CodeGenerator.Pnr();
        while (await db.Reservations.IgnoreQueryFilters().AnyAsync(r => r.PnrCode == code, ct));
        return code;
    }

    private async Task<string> UniqueTicketNumberAsync(string flightNumber, CancellationToken ct)
    {
        string number;
        do number = CodeGenerator.TicketNumber(flightNumber);
        while (await db.Tickets.IgnoreQueryFilters().AnyAsync(t => t.TicketNumber == number, ct)
               || db.Tickets.Local.Any(t => t.TicketNumber == number));
        return number;
    }
}

public class TicketService(IApplicationDbContext db) : ITicketService
{
    public async Task<PagedResult<TicketDto>> SearchAsync(string? search, int? flightId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Tickets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(t => t.TicketNumber.Contains(s) || t.Reservation.PnrCode.Contains(s)
                          || t.Passenger.LastName.Contains(s) || t.Flight.FlightNumber.Contains(s));
        }
        if (flightId is { } fid) q = q.Where(t => t.FlightId == fid);
        return await q.OrderByDescending(t => t.Flight.ScheduledDeparture).ThenBy(t => t.SeatNumber)
                      .Select(TicketMappings.ToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public Task<TicketDto> GetByNumberAsync(string ticketNumber, CancellationToken ct = default) =>
        db.Tickets.AsNoTracking().Where(t => t.TicketNumber == ticketNumber.Trim())
          .Select(TicketMappings.ToDto).FirstOrNotFoundAsync("Bilet", ticketNumber, ct);

    public async Task<IReadOnlyList<TicketDto>> GetByPassengerAsync(int passengerId, CancellationToken ct = default) =>
        await db.Tickets.AsNoTracking().Where(t => t.PassengerId == passengerId)
            .OrderByDescending(t => t.Flight.ScheduledDeparture).Select(TicketMappings.ToDto).ToListAsync(ct);
}

public class CheckInService(IApplicationDbContext db) : ICheckInService
{
    /// <summary>Online check-in kalkıştan 24 saat önce açılır, 45 dakika önce kapanır.</summary>
    public static readonly TimeSpan OpensBefore = TimeSpan.FromHours(24);
    public static readonly TimeSpan ClosesBefore = TimeSpan.FromMinutes(45);

    public async Task<IReadOnlyList<TicketDto>> FindTicketsAsync(CheckInRequest request, CancellationToken ct = default)
    {
        var ids = await FindTicketIdsAsync(request, ct);
        return await db.Tickets.AsNoTracking().Where(t => ids.Contains(t.Id)).OrderBy(t => t.Id)
                       .Select(TicketMappings.ToDto).ToListAsync(ct);
    }

    /// <summary>Bilet doğrulama: PNR + soyad veya bilet numarası ile geçerli biletleri bulur.</summary>
    private async Task<List<int>> FindTicketIdsAsync(CheckInRequest r, CancellationToken ct)
    {
        IQueryable<Ticket> q = db.Tickets.Where(t => t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded);
        if (!string.IsNullOrWhiteSpace(r.TicketNumber))
        {
            var number = r.TicketNumber.Trim();
            q = q.Where(t => t.TicketNumber == number);
        }
        else if (!string.IsNullOrWhiteSpace(r.PnrCode) && !string.IsNullOrWhiteSpace(r.LastName))
        {
            var pnr = r.PnrCode.Trim().ToUpperInvariant();
            var last = r.LastName.Trim();
            // Rezervasyondaki yolculardan birinin soyadı eşleşmeli
            q = q.Where(t => t.Reservation.PnrCode == pnr
                             && t.Reservation.Tickets.Any(x => x.Passenger.LastName == last));
        }
        else
        {
            throw new BusinessRuleException("PNR kodu ve soyad ya da bilet numarası girilmelidir.");
        }

        var ids = await q.Select(t => t.Id).ToListAsync(ct);
        if (ids.Count == 0) throw new NotFoundException("Bilet", r.TicketNumber ?? r.PnrCode ?? "-");
        return ids;
    }

    public async Task<BoardingPassDto> CheckInAsync(CheckInRequest request, int? employeeId, CancellationToken ct = default)
    {
        var ids = await FindTicketIdsAsync(request, ct);
        var ticketId = request.TicketId is { } chosen
            ? (ids.Contains(chosen) ? chosen : throw new NotFoundException("Bilet", chosen))
            : await db.Tickets.Where(t => ids.Contains(t.Id) && t.CheckIn == null).Select(t => (int?)t.Id).FirstOrDefaultAsync(ct) ?? ids[0];

        var ticket = await db.Tickets
            .Include(t => t.CheckIn)
            .Include(t => t.Passenger)
            .Include(t => t.Flight).ThenInclude(f => f.Aircraft)
            .FirstAsync(t => t.Id == ticketId, ct);

        // Daha önce check-in yapılmışsa aynı biniş kartını döndür (tekrar basılabilir)
        if (ticket.CheckIn is not null) return await GetBoardingPassAsync(ticket.CheckIn.BoardingPassNumber, ct);

        if (ticket.Status == TicketStatus.Reserved)
            throw new BusinessRuleException("Bu biletin ödemesi tamamlanmamış. Check-in için önce ödeme yapılmalıdır.");
        if (ticket.Status != TicketStatus.Issued)
            throw new BusinessRuleException("Bu bilet check-in için geçerli değil.");

        var flight = ticket.Flight;
        if (flight.Status is FlightStatus.Cancelled or FlightStatus.Departed or FlightStatus.Arrived)
            throw new BusinessRuleException("Uçuş iptal edilmiş veya kalkmış; check-in yapılamaz.");

        var now = DateTime.Now;
        var departure = flight.ScheduledDeparture.AddMinutes(flight.DelayMinutes);
        if (now < departure - OpensBefore)
            throw new BusinessRuleException($"Check-in kalkıştan 24 saat önce açılır ({(departure - OpensBefore):dd.MM.yyyy HH:mm}).");
        if (now > departure - ClosesBefore)
            throw new BusinessRuleException("Check-in kapandı (kalkışa 45 dakikadan az kaldı). Lütfen gişeye başvurun.");

        // Koltuk kontrolü ve atama
        var layout = new SeatLayout(flight.Aircraft);
        var takenSeats = await db.Tickets
            .Where(t => t.FlightId == flight.Id && t.Id != ticket.Id && t.SeatNumber != null
                        && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .Select(t => t.SeatNumber!).ToListAsync(ct);
        var taken = takenSeats.ToHashSet();

        if (!string.IsNullOrWhiteSpace(request.PreferredSeat))
        {
            var preferred = SeatLayout.Normalize(request.PreferredSeat);
            if (!layout.TryGetClass(preferred, out var seatClass) || seatClass != ticket.SeatClass)
                throw new BusinessRuleException($"{preferred} koltuğu bu biletin sınıfı için geçerli değil.");
            if (taken.Contains(preferred))
                throw new ConflictException($"{preferred} koltuğu dolu.");
            ticket.SeatNumber = preferred;
        }
        else if (ticket.SeatNumber is null)
        {
            ticket.SeatNumber = layout.SeatsOf(ticket.SeatClass).FirstOrDefault(s => !taken.Contains(s))
                                ?? throw new BusinessRuleException("Bu sınıfta boş koltuk kalmadı.");
        }

        var seat = ticket.SeatNumber!;
        var boardingPassNumber = await UniqueBoardingPassAsync(now, ct);
        var row = int.Parse(new string(seat.TakeWhile(char.IsDigit).ToArray()));
        var group = ticket.SeatClass != SeatClass.Economy ? 1 : row > layout.TotalRows * 2 / 3 ? 2 : row > layout.TotalRows / 3 ? 3 : 4;

        var checkIn = new CheckIn
        {
            TicketId = ticket.Id,
            CheckInTime = now,
            SeatNumber = seat,
            BoardingPassNumber = boardingPassNumber,
            BoardingGroup = group,
            BoardingTime = departure.AddMinutes(-40),
            IsOnline = request.IsOnline,
            EmployeeId = request.IsOnline ? null : employeeId,
            QrCodeData = $"AMS|{boardingPassNumber}|{ticket.TicketNumber}|{flight.FlightNumber}|{departure:yyyyMMddHHmm}|{seat}|{ticket.Passenger.LastName.ToUpperInvariant()}"
        };
        db.CheckIns.Add(checkIn);
        ticket.Status = TicketStatus.CheckedIn;

        NotificationFactory.AddForUser(db, ticket.Passenger.UserId, NotificationType.CheckIn, "Check-in tamamlandı",
            $"{flight.FlightNumber} · Koltuk {seat} · Biniş {checkIn.BoardingTime:HH:mm}", flight.Id);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_Tickets_FlightId_SeatNumber") == true)
        {
            throw new ConflictException("Seçilen koltuk az önce doldu. Lütfen tekrar deneyin.");
        }
        return await GetBoardingPassAsync(boardingPassNumber, ct);
    }

    public Task<BoardingPassDto> GetBoardingPassAsync(string boardingPassNumber, CancellationToken ct = default) =>
        ProjectPasses(db.CheckIns.Where(c => c.BoardingPassNumber == boardingPassNumber))
            .FirstOrNotFoundAsync("Biniş kartı", boardingPassNumber, ct);

    public async Task<IReadOnlyList<BoardingPassDto>> GetByFlightAsync(int flightId, CancellationToken ct = default) =>
        await ProjectPasses(db.CheckIns.Where(c => c.Ticket.FlightId == flightId).OrderBy(c => c.SeatNumber)).ToListAsync(ct);

    private static IQueryable<BoardingPassDto> ProjectPasses(IQueryable<CheckIn> query) =>
        query.AsNoTracking().Select(c => new BoardingPassDto
        {
            CheckInId = c.Id,
            BoardingPassNumber = c.BoardingPassNumber,
            TicketNumber = c.Ticket.TicketNumber,
            PnrCode = c.Ticket.Reservation.PnrCode,
            PassengerName = c.Ticket.Passenger.FirstName + " " + c.Ticket.Passenger.LastName,
            FlightNumber = c.Ticket.Flight.FlightNumber,
            Airline = c.Ticket.Flight.Airline,
            DepartureCode = c.Ticket.Flight.DepartureAirport.IataCode,
            DepartureCity = c.Ticket.Flight.DepartureAirport.City,
            ArrivalCode = c.Ticket.Flight.ArrivalAirport.IataCode,
            ArrivalCity = c.Ticket.Flight.ArrivalAirport.City,
            ScheduledDeparture = c.Ticket.Flight.ScheduledDeparture,
            BoardingTime = c.BoardingTime,
            SeatNumber = c.SeatNumber,
            SeatClass = c.Ticket.SeatClass,
            GateNumber = c.Ticket.Flight.Gate != null ? c.Ticket.Flight.Gate.GateNumber : null,
            TerminalCode = c.Ticket.Flight.Gate != null ? c.Ticket.Flight.Gate.Terminal.Code : null,
            BoardingGroup = c.BoardingGroup,
            QrCodeData = c.QrCodeData,
            CheckInTime = c.CheckInTime
        });

    private async Task<string> UniqueBoardingPassAsync(DateTime now, CancellationToken ct)
    {
        string code;
        do code = CodeGenerator.BoardingPassNumber(now);
        while (await db.CheckIns.IgnoreQueryFilters().AnyAsync(c => c.BoardingPassNumber == code, ct));
        return code;
    }
}

/// <summary>
/// ÖDEME SİMÜLASYONU: Gerçek bir ödeme kuruluşuna bağlanmaz, kart bilgisi istemez ve saklamaz.
/// Ödeme her zaman başarılı kabul edilir ve bir simülasyon işlem referansı üretilir.
/// </summary>
public class PaymentService(IApplicationDbContext db, IPaymentGateway gateway) : IPaymentService
{
    public async Task<PagedResult<PaymentDto>> SearchAsync(string? search, PaymentStatus? status, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Payments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(p => p.TransactionReference.Contains(s) || p.Reservation.PnrCode.Contains(s) || p.Reservation.Passenger.LastName.Contains(s));
        }
        if (status is { } st) q = q.Where(p => p.Status == st);
        if (from is { } f) { var start = f.ToDateTime(TimeOnly.MinValue); q = q.Where(p => p.CreatedAt >= start); }
        if (to is { } t) { var end = t.ToDateTime(TimeOnly.MinValue).AddDays(1); q = q.Where(p => p.CreatedAt < end); }
        return await q.OrderByDescending(p => p.CreatedAt).Select(OperationMappings.PaymentToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetByReservationAsync(int reservationId, CancellationToken ct = default) =>
        await db.Payments.AsNoTracking().Where(p => p.ReservationId == reservationId)
            .OrderBy(p => p.CreatedAt).Select(OperationMappings.PaymentToDto).ToListAsync(ct);

    public async Task<PaymentDto> PayAsync(CreatePaymentRequest request, CancellationToken ct = default)
    {
        var reservation = await db.Reservations
            .Include(r => r.Payments).Include(r => r.Tickets).Include(r => r.Passenger).Include(r => r.Flight)
            .FirstOrDefaultAsync(r => r.Id == request.ReservationId, ct) ?? throw new NotFoundException("Rezervasyon", request.ReservationId);

        if (reservation.Status == ReservationStatus.Cancelled)
            throw new BusinessRuleException("İptal edilmiş rezervasyon için ödeme alınamaz.");
        if (reservation.Flight.Status is FlightStatus.Cancelled or FlightStatus.Departed or FlightStatus.Arrived)
            throw new BusinessRuleException("Bu uçuş için artık ödeme alınamaz.");

        var paid = reservation.Payments.Where(p => p.Status is PaymentStatus.Completed or PaymentStatus.PartiallyRefunded)
                                       .Sum(p => p.Amount - p.RefundedAmount);
        var outstanding = reservation.TotalAmount - paid;
        if (outstanding <= 0)
            throw new BusinessRuleException("Bu rezervasyonun ödenecek tutarı kalmadı.");

        var now = DateTime.Now;
        var charge = await gateway.ChargeAsync(new PaymentGatewayRequest(outstanding, "TRY", request.Method, reservation.PnrCode), ct);

        var payment = new Payment
        {
            ReservationId = reservation.Id,
            Amount = outstanding,
            Method = request.Method,
            Status = charge.Success ? PaymentStatus.Completed : PaymentStatus.Failed,
            TransactionReference = charge.TransactionReference,
            PaidAt = charge.Success ? now : null
        };
        db.Payments.Add(payment);

        if (!charge.Success)
        {
            // Başarısız deneme de kayıt altına alınır (raporlama ve denetim için)
            await db.SaveChangesAsync(ct);
            throw new BusinessRuleException($"Ödeme alınamadı: {charge.ErrorMessage ?? "Ödeme kuruluşu işlemi reddetti."}");
        }

        // Ödeme tamamlandı → rezervasyon onaylanır, biletler kesilir
        reservation.Status = ReservationStatus.Confirmed;
        foreach (var ticket in reservation.Tickets.Where(t => t.Status == TicketStatus.Reserved))
            ticket.Status = TicketStatus.Issued;

        NotificationFactory.AddForUser(db, reservation.Passenger.UserId, NotificationType.Payment, "Ödeme alındı",
            $"PNR {reservation.PnrCode} için {outstanding:N2} ₺ ödeme alındı. Biletleriniz hazır.", reservation.FlightId);

        await db.SaveChangesAsync(ct);
        return await db.Payments.AsNoTracking().Where(p => p.Id == payment.Id).Select(OperationMappings.PaymentToDto).FirstAsync(ct);
    }

    public async Task<PaymentDto> RefundAsync(int paymentId, RefundRequest request, CancellationToken ct = default)
    {
        var payment = await db.Payments.Include(p => p.Reservation).ThenInclude(r => r.Passenger)
                          .FirstOrDefaultAsync(p => p.Id == paymentId, ct) ?? throw new NotFoundException("Ödeme", paymentId);
        if (payment.Status is not (PaymentStatus.Completed or PaymentStatus.PartiallyRefunded))
            throw new BusinessRuleException("Yalnızca tamamlanmış ödemeler iade edilebilir.");

        var refundable = payment.Amount - payment.RefundedAmount;
        var amount = request.Amount ?? refundable;
        if (amount <= 0 || amount > refundable)
            throw new BusinessRuleException($"İade tutarı 0'dan büyük ve en fazla {refundable:N2} ₺ olmalıdır.");

        var refund = await gateway.RefundAsync(payment.TransactionReference, amount, "TRY", ct);
        if (!refund.Success)
            throw new BusinessRuleException($"İade yapılamadı: {refund.ErrorMessage ?? "Ödeme kuruluşu işlemi reddetti."}");

        payment.RefundedAmount += amount;
        payment.RefundedAt = DateTime.Now;
        payment.RefundReason = request.Reason;
        payment.Status = payment.RefundedAmount >= payment.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;

        NotificationFactory.AddForUser(db, payment.Reservation.Passenger.UserId, NotificationType.Payment, "İade yapıldı",
            $"PNR {payment.Reservation.PnrCode} için {amount:N2} ₺ iade edildi (simülasyon).", payment.Reservation.FlightId);

        await db.SaveChangesAsync(ct);
        return await db.Payments.AsNoTracking().Where(p => p.Id == paymentId).Select(OperationMappings.PaymentToDto).FirstAsync(ct);
    }
}
