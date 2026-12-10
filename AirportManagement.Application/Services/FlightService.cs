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

/// <summary>
/// Uçuş yönetimi: oluşturma, güncelleme, durum değişikliği, kapı atama, iptal.
/// İş kuralları:
///  - Kalkış ve varış havalimanı farklı olmalı, varış kalkıştan sonra olmalı (validator)
///  - Bakımdaki / servis dışı uçak uçuşa atanamaz
///  - Aynı uçak çakışan iki uçuşa atanamaz
///  - Bir kapıya, kalkıştan ±45 dakika içinde ikinci bir uçuş atanamaz
///  - Gecikme / iptal / kapı değişikliğinde yolculara bildirim gönderilir
/// </summary>
public class FlightService(IApplicationDbContext db, IPaymentGateway gateway) : IFlightService
{
    private static readonly TimeSpan GateBuffer = TimeSpan.FromMinutes(45);
    private static readonly FlightStatus[] ClosedStatuses = [FlightStatus.Departed, FlightStatus.Arrived, FlightStatus.Cancelled];

    public async Task<PagedResult<FlightDto>> SearchAsync(FlightSearchQuery query, CancellationToken ct = default)
    {
        var q = db.Flights.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(f => f.FlightNumber.Contains(s) || f.Airline.Contains(s)
                          || f.DepartureAirport.IataCode.Contains(s) || f.DepartureAirport.City.Contains(s)
                          || f.ArrivalAirport.IataCode.Contains(s) || f.ArrivalAirport.City.Contains(s));
        }
        if (query.DepartureAirportId is { } depId) q = q.Where(f => f.DepartureAirportId == depId);
        if (query.ArrivalAirportId is { } arrId) q = q.Where(f => f.ArrivalAirportId == arrId);
        if (!string.IsNullOrWhiteSpace(query.From))
        {
            var from = CleanCity(query.From);
            q = q.Where(f => f.DepartureAirport.IataCode == from || f.DepartureAirport.City.Contains(from));
        }
        if (!string.IsNullOrWhiteSpace(query.To))
        {
            var to = CleanCity(query.To);
            q = q.Where(f => f.ArrivalAirport.IataCode == to || f.ArrivalAirport.City.Contains(to));
        }
        if (query.Date is { } date)
        {
            var start = date.ToDateTime(TimeOnly.MinValue);
            var end = start.AddDays(1);
            q = q.Where(f => f.ScheduledDeparture >= start && f.ScheduledDeparture < end);
        }
        if (query.Status is { } status) q = q.Where(f => f.Status == status);

        return await q.OrderBy(f => f.ScheduledDeparture)
                      .Select(FlightMappings.ToDto)
                      .ToPagedResultAsync(query.Page, query.PageSize, ct);
    }

    /// <summary>"Paris (CDG)" gibi girişlerden "CDG" kodunu ya da şehir adını çıkarır.</summary>
    private static string CleanCity(string input)
    {
        var text = input.Trim();
        var open = text.LastIndexOf('(');
        var close = text.LastIndexOf(')');
        return open >= 0 && close > open ? text[(open + 1)..close].Trim().ToUpperInvariant() : text;
    }

    public Task<FlightDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Flights.AsNoTracking().Where(f => f.Id == id).Select(FlightMappings.ToDto)
          .FirstOrNotFoundAsync("Uçuş", id, ct);

    public async Task<FlightDto> CreateAsync(FlightRequest request, CancellationToken ct = default)
    {
        var flight = new Flight();
        await ApplyAndValidateAsync(flight, request, isNew: true, ct);
        db.Flights.Add(flight);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(flight.Id, ct);
    }

    public async Task<FlightDto> UpdateAsync(int id, FlightRequest request, CancellationToken ct = default)
    {
        var flight = await db.Flights.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Uçuş", id);
        if (ClosedStatuses.Contains(flight.Status))
            throw new BusinessRuleException("Kalkmış, inmiş veya iptal edilmiş bir uçuş düzenlenemez.");

        var oldGate = flight.GateId;
        var oldDeparture = flight.ScheduledDeparture;
        await ApplyAndValidateAsync(flight, request, isNew: false, ct);

        if (oldGate != flight.GateId && flight.GateId is not null)
            await NotifyGateChangeAsync(flight, ct);
        if (flight.ScheduledDeparture != oldDeparture)
            await NotificationFactory.AddForFlightPassengersAsync(db, flight.Id, NotificationType.FlightDelay,
                $"{flight.FlightNumber} saat değişikliği",
                $"Yeni kalkış saati: {flight.ScheduledDeparture:dd.MM.yyyy HH:mm}", ct);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    private async Task ApplyAndValidateAsync(Flight flight, FlightRequest r, bool isNew, CancellationToken ct)
    {
        var flightNumber = r.FlightNumber.Trim().ToUpperInvariant();

        if (!await db.Airports.AnyAsync(a => a.Id == r.DepartureAirportId, ct))
            throw new NotFoundException("Kalkış havalimanı", r.DepartureAirportId);
        if (!await db.Airports.AnyAsync(a => a.Id == r.ArrivalAirportId, ct))
            throw new NotFoundException("Varış havalimanı", r.ArrivalAirportId);

        var aircraft = await db.Aircrafts.FirstOrDefaultAsync(a => a.Id == r.AircraftId, ct)
                       ?? throw new NotFoundException("Uçak", r.AircraftId);
        if (aircraft.MaintenanceStatus is MaintenanceStatus.InMaintenance or MaintenanceStatus.OutOfService)
            throw new BusinessRuleException($"{aircraft.RegistrationNumber} şu an bakımda veya servis dışı; uçuşa atanamaz.");

        // Aynı uçak, zaman aralığı çakışan başka bir uçuşta mı?
        var aircraftBusy = await db.Flights.AnyAsync(f =>
            f.Id != flight.Id && f.AircraftId == r.AircraftId && f.Status != FlightStatus.Cancelled
            && f.ScheduledDeparture < r.ScheduledArrival && f.ScheduledArrival > r.ScheduledDeparture, ct);
        if (aircraftBusy)
            throw new ConflictException($"{aircraft.RegistrationNumber} bu saatlerde başka bir uçuşa atanmış.");

        // Aynı uçuş numarası aynı kalkış saatinde zaten var mı?
        var duplicate = await db.Flights.AnyAsync(f =>
            f.Id != flight.Id && f.FlightNumber == flightNumber && f.ScheduledDeparture == r.ScheduledDeparture, ct);
        if (duplicate)
            throw new ConflictException($"{flightNumber} için bu kalkış saatinde zaten bir uçuş var.");

        // Kapasite küçültülürse satılmış biletler sığmalı
        if (!isNew)
        {
            var sold = await db.Tickets.CountAsync(t => t.FlightId == flight.Id
                && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded, ct);
            if (sold > aircraft.Capacity)
                throw new BusinessRuleException($"Seçilen uçağın kapasitesi ({aircraft.Capacity}) satılmış bilet sayısından ({sold}) az.");
        }

        if (r.GateId is { } gateId)
            await EnsureGateAvailableAsync(gateId, flight.Id, r.ScheduledDeparture, ct);

        flight.FlightNumber = flightNumber;
        flight.Airline = r.Airline.Trim();
        flight.DepartureAirportId = r.DepartureAirportId;
        flight.ArrivalAirportId = r.ArrivalAirportId;
        flight.ScheduledDeparture = r.ScheduledDeparture;
        flight.ScheduledArrival = r.ScheduledArrival;
        flight.AircraftId = r.AircraftId;
        flight.GateId = r.GateId;
        flight.BasePrice = r.BasePrice;
        if (isNew) flight.Status = r.Status is FlightStatus.Planned ? FlightStatus.Planned : FlightStatus.Scheduled;
    }

    private async Task EnsureGateAvailableAsync(int gateId, int flightId, DateTime departure, CancellationToken ct)
    {
        var gate = await db.Gates.AsNoTracking().FirstOrDefaultAsync(g => g.Id == gateId, ct)
                   ?? throw new NotFoundException("Kapı", gateId);
        if (gate.Status is GateStatus.Maintenance or GateStatus.Closed)
            throw new BusinessRuleException($"{gate.GateNumber} kapısı bakımda veya kapalı.");

        var from = departure - GateBuffer;
        var to = departure + GateBuffer;
        var clash = await db.Flights.AsNoTracking()
            .Where(f => f.Id != flightId && f.GateId == gateId && f.Status != FlightStatus.Cancelled
                        && f.ScheduledDeparture > from && f.ScheduledDeparture < to)
            .Select(f => f.FlightNumber)
            .FirstOrDefaultAsync(ct);
        if (clash is not null)
            throw new ConflictException($"{gate.GateNumber} kapısı bu saatte {clash} uçuşuna ayrılmış (kapı doluluk kontrolü).");
    }

    public async Task<FlightDto> UpdateStatusAsync(int id, UpdateFlightStatusRequest request, CancellationToken ct = default)
    {
        var flight = await db.Flights.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Uçuş", id);

        if (flight.Status is FlightStatus.Cancelled or FlightStatus.Arrived)
            throw new BusinessRuleException("İptal edilmiş veya inmiş bir uçuşun durumu değiştirilemez.");
        if (request.Status == FlightStatus.Cancelled)
        {
            await CancelInternalAsync(flight, request.DelayReason, ct);
            await db.SaveChangesAsync(ct);
            return await GetByIdAsync(id, ct);
        }
        if (request.Status == FlightStatus.Arrived && flight.Status != FlightStatus.Departed)
            throw new BusinessRuleException("Uçuş 'İndi' olarak işaretlenmeden önce 'Kalktı' olmalıdır.");

        var now = DateTime.Now;
        switch (request.Status)
        {
            case FlightStatus.Delayed:
                flight.DelayMinutes = request.DelayMinutes ?? 0;
                flight.DelayReason = request.DelayReason;
                await NotificationFactory.AddForFlightPassengersAsync(db, flight.Id, NotificationType.FlightDelay,
                    $"{flight.FlightNumber} gecikmeli",
                    $"Uçuşunuz yaklaşık {flight.DelayMinutes} dakika gecikecek. Yeni tahmini kalkış: {flight.ScheduledDeparture.AddMinutes(flight.DelayMinutes):HH:mm}.", ct);
                NotificationFactory.AddForManagers(db, NotificationType.FlightDelay,
                    $"{flight.FlightNumber} gecikti", $"{flight.DelayMinutes} dk gecikme. Neden: {flight.DelayReason ?? "belirtilmedi"}", flight.Id);
                break;

            case FlightStatus.Boarding:
                await NotificationFactory.AddForFlightPassengersAsync(db, flight.Id, NotificationType.CheckIn,
                    $"{flight.FlightNumber} biniş başladı", "Lütfen biniş kapınıza ilerleyin.", ct);
                break;

            case FlightStatus.Departed:
                flight.ActualDeparture = now;
                // Check-in yapmış yolcular uçağa binmiş sayılır
                var checkedIn = await db.Tickets.Where(t => t.FlightId == id && t.Status == TicketStatus.CheckedIn).ToListAsync(ct);
                checkedIn.ForEach(t => t.Status = TicketStatus.Boarded);
                break;

            case FlightStatus.Arrived:
                flight.ActualArrival = now;
                var reservations = await db.Reservations.Where(r => r.FlightId == id && r.Status == ReservationStatus.Confirmed).ToListAsync(ct);
                reservations.ForEach(r => r.Status = ReservationStatus.Completed);
                break;
        }

        flight.Status = request.Status;
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<FlightDto> AssignGateAsync(int id, int gateId, CancellationToken ct = default)
    {
        var flight = await db.Flights.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Uçuş", id);
        if (ClosedStatuses.Contains(flight.Status))
            throw new BusinessRuleException("Bu uçuşa kapı atanamaz.");

        await EnsureGateAvailableAsync(gateId, id, flight.ScheduledDeparture, ct);
        var changed = flight.GateId is not null && flight.GateId != gateId;
        flight.GateId = gateId;
        if (changed) await NotifyGateChangeAsync(flight, ct);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    private async Task NotifyGateChangeAsync(Flight flight, CancellationToken ct)
    {
        var gateNo = await db.Gates.Where(g => g.Id == flight.GateId).Select(g => g.GateNumber).FirstAsync(ct);
        await NotificationFactory.AddForFlightPassengersAsync(db, flight.Id, NotificationType.GateChange,
            $"{flight.FlightNumber} kapı değişikliği", $"Uçuşunuz artık {gateNo} kapısından kalkacak.", ct);
    }

    public async Task CancelAsync(int id, string? reason, CancellationToken ct = default)
    {
        var flight = await db.Flights.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Uçuş", id);
        await CancelInternalAsync(flight, reason, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Uçuş iptali: uçuş → Cancelled, biletler → Refunded, rezervasyonlar → Cancelled,
    /// tamamlanmış ödemeler → tam iade (simülasyon). Hepsi TEK SaveChanges ile kaydedilir.
    /// </summary>
    private async Task CancelInternalAsync(Flight flight, string? reason, CancellationToken ct)
    {
        if (ClosedStatuses.Contains(flight.Status))
            throw new BusinessRuleException("Kalkmış, inmiş veya zaten iptal edilmiş uçuş iptal edilemez.");

        // Bildirimleri yolcu listesi değişmeden ÖNCE ekle
        await NotificationFactory.AddForFlightPassengersAsync(db, flight.Id, NotificationType.FlightCancellation,
            $"{flight.FlightNumber} iptal edildi",
            $"{flight.ScheduledDeparture:dd.MM.yyyy HH:mm} uçuşunuz iptal edildi. Ödemeniz iade edilecektir. {reason}".Trim(), ct);
        NotificationFactory.AddForManagers(db, NotificationType.FlightCancellation,
            $"{flight.FlightNumber} iptal edildi", reason ?? "Neden belirtilmedi", flight.Id);

        flight.Status = FlightStatus.Cancelled;
        flight.DelayReason = reason;

        var now = DateTime.Now;
        var reservations = await db.Reservations
            .Include(r => r.Tickets)
            .Include(r => r.Payments)
            .Where(r => r.FlightId == flight.Id && r.Status != ReservationStatus.Cancelled)
            .ToListAsync(ct);

        foreach (var reservation in reservations)
        {
            reservation.Status = ReservationStatus.Cancelled;
            foreach (var ticket in reservation.Tickets.Where(t => t.Status is not (TicketStatus.Cancelled or TicketStatus.Refunded)))
                ticket.Status = ticket.Status == TicketStatus.Reserved ? TicketStatus.Cancelled : TicketStatus.Refunded;

            foreach (var payment in reservation.Payments.Where(p => p.Status is PaymentStatus.Completed or PaymentStatus.PartiallyRefunded))
            {
                await gateway.RefundAsync(payment.TransactionReference, payment.Amount - payment.RefundedAmount, "TRY", ct);
                payment.RefundedAmount = payment.Amount;
                payment.RefundedAt = now;
                payment.RefundReason = "Uçuş iptali";
                payment.Status = PaymentStatus.Refunded;
            }
        }
    }

    public async Task<SeatMapDto> GetSeatMapAsync(int id, CancellationToken ct = default)
    {
        var flight = await db.Flights.AsNoTracking().Include(f => f.Aircraft)
                         .FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Uçuş", id);
        var layout = new SeatLayout(flight.Aircraft);
        var taken = await db.Tickets.AsNoTracking()
            .Where(t => t.FlightId == id && t.SeatNumber != null
                        && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .Select(t => t.SeatNumber!)
            .ToListAsync(ct);

        return new SeatMapDto
        {
            FlightId = id,
            Rows = layout.TotalRows,
            SeatsPerRow = layout.SeatsPerRow,
            FirstClassRows = layout.FirstRows,
            BusinessRows = layout.BusinessRows,
            TakenSeats = taken
        };
    }

    public async Task<IReadOnlyList<TicketDto>> GetPassengerManifestAsync(int id, CancellationToken ct = default)
    {
        if (!await db.Flights.AnyAsync(f => f.Id == id, ct)) throw new NotFoundException("Uçuş", id);
        return await db.Tickets.AsNoTracking()
            .Where(t => t.FlightId == id && t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded)
            .OrderBy(t => t.SeatNumber)
            .Select(TicketMappings.ToDto)
            .ToListAsync(ct);
    }
}
