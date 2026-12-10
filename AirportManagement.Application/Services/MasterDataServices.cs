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
// TEMEL VERİ SERVİSLERİ: Havalimanı, uçak, yolcu
// =====================================================================

public class AirportService(IApplicationDbContext db) : IAirportService
{
    public async Task<IReadOnlyList<AirportDto>> GetAllAsync(string? search = null, int? take = null, CancellationToken ct = default)
    {
        var q = db.Airports.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            var code = s.ToUpperInvariant();
            var like = "%" + s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            var prefix = like[1..];
            // Not: IATA (char 3) / ICAO (char 4) sütunları sabit uzunluktadır; yalnızca uzunluk tutuyorsa kod karşılaştırması yapılır
            if (code.Length == 3)
                q = q.Where(a => a.IataCode == code || EF.Functions.Like(a.City, like) || EF.Functions.Like(a.Name, like) || EF.Functions.Like(a.Country, like));
            else if (code.Length == 4)
                q = q.Where(a => a.IcaoCode == code || EF.Functions.Like(a.City, like) || EF.Functions.Like(a.Name, like) || EF.Functions.Like(a.Country, like));
            else
                q = q.Where(a => EF.Functions.Like(a.City, like) || EF.Functions.Like(a.Name, like) || EF.Functions.Like(a.Country, like));
            // Sıralama: tam IATA eşleşmesi > şehir başı eşleşmesi > büyük havalimanı > şehir adı
            q = q.OrderByDescending(a => code.Length == 3 && a.IataCode == code)
                 .ThenByDescending(a => EF.Functions.Like(a.City, prefix))
                 .ThenByDescending(a => a.IsMajor)
                 .ThenBy(a => a.City);
        }
        else q = q.OrderByDescending(a => a.IsMajor).ThenBy(a => a.City);

        return await q.Take(Math.Clamp(take ?? 5000, 1, 5000)).Select(OperationMappings.AirportToDto).ToListAsync(ct);
    }

    public async Task<double?> GetDistanceKmAsync(string fromIata, string toIata, CancellationToken ct = default)
    {
        var codes = new[] { fromIata.Trim().ToUpperInvariant(), toIata.Trim().ToUpperInvariant() };
        var list = await db.Airports.AsNoTracking().Where(a => codes.Contains(a.IataCode))
            .Select(a => new { a.IataCode, a.Latitude, a.Longitude }).ToListAsync(ct);
        var a = list.FirstOrDefault(x => x.IataCode == codes[0]) ?? throw new NotFoundException("Havalimanı", codes[0]);
        var b = list.FirstOrDefault(x => x.IataCode == codes[1]) ?? throw new NotFoundException("Havalimanı", codes[1]);
        if (a.Latitude is null || a.Longitude is null || b.Latitude is null || b.Longitude is null) return null;
        return Math.Round(GeoMath.DistanceKm(a.Latitude.Value, a.Longitude.Value, b.Latitude.Value, b.Longitude.Value), 1);
    }

    public async Task<AirportDto> CreateAsync(AirportRequest request, CancellationToken ct = default)
    {
        var code = request.IataCode.Trim().ToUpperInvariant();
        if (await db.Airports.AnyAsync(a => a.IataCode == code, ct))
            throw new ConflictException($"{code} kodlu havalimanı zaten kayıtlı.");
        var airport = new Airport();
        Apply(airport, request);
        db.Airports.Add(airport);
        await db.SaveChangesAsync(ct);
        return await db.Airports.Where(a => a.Id == airport.Id).Select(OperationMappings.AirportToDto).FirstAsync(ct);
    }

    public async Task<AirportDto> UpdateAsync(int id, AirportRequest request, CancellationToken ct = default)
    {
        var airport = await db.Airports.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Havalimanı", id);
        var code = request.IataCode.Trim().ToUpperInvariant();
        if (await db.Airports.AnyAsync(a => a.Id != id && a.IataCode == code, ct))
            throw new ConflictException($"{code} kodlu havalimanı zaten kayıtlı.");
        Apply(airport, request);
        await db.SaveChangesAsync(ct);
        return await db.Airports.Where(a => a.Id == id).Select(OperationMappings.AirportToDto).FirstAsync(ct);
    }

    private static void Apply(Airport a, AirportRequest r)
    {
        a.IataCode = r.IataCode.Trim().ToUpperInvariant();
        a.IcaoCode = r.IcaoCode?.Trim().ToUpperInvariant();
        a.Name = r.Name.Trim();
        a.City = r.City.Trim();
        a.Country = r.Country.Trim();
        a.TimeZone = r.TimeZone;
        a.CountryCode = string.IsNullOrWhiteSpace(r.CountryCode) ? null : r.CountryCode.Trim().ToUpperInvariant();
        a.Latitude = r.Latitude;
        a.Longitude = r.Longitude;
        a.IsMajor = r.IsMajor;
    }
}

public class AircraftService(IApplicationDbContext db) : IAircraftService
{
    public async Task<IReadOnlyList<AircraftDto>> GetAllAsync(string? search, CancellationToken ct = default)
    {
        var q = db.Aircrafts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(a => a.RegistrationNumber.Contains(search) || a.Model.Contains(search) || a.Manufacturer.Contains(search));
        return await q.OrderBy(a => a.RegistrationNumber).Select(AircraftMappings.ToDto).ToListAsync(ct);
    }

    public Task<AircraftDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Aircrafts.AsNoTracking().Where(a => a.Id == id).Select(AircraftMappings.ToDto).FirstOrNotFoundAsync("Uçak", id, ct);

    public async Task<AircraftDto> CreateAsync(AircraftRequest request, CancellationToken ct = default)
    {
        await EnsureUniqueAsync(request.RegistrationNumber, null, ct);
        var aircraft = new Aircraft();
        aircraft.Apply(request);
        db.Aircrafts.Add(aircraft);
        await db.SaveChangesAsync(ct);
        return AircraftMappings.ToDtoFunc(aircraft);
    }

    public async Task<AircraftDto> UpdateAsync(int id, AircraftRequest request, CancellationToken ct = default)
    {
        var aircraft = await db.Aircrafts.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Uçak", id);
        await EnsureUniqueAsync(request.RegistrationNumber, id, ct);

        // Kapasite, gelecekteki uçuşlarda satılmış biletlerden az olamaz
        var newCapacity = request.EconomySeats + request.BusinessSeats + request.FirstClassSeats;
        var maxSold = await db.Flights
            .Where(f => f.AircraftId == id && f.ScheduledDeparture > DateTime.Now && f.Status != FlightStatus.Cancelled)
            .Select(f => (int?)f.Tickets.Count(t => t.Status != TicketStatus.Cancelled && t.Status != TicketStatus.Refunded))
            .MaxAsync(ct) ?? 0;
        if (newCapacity < maxSold)
            throw new BusinessRuleException($"Yeni kapasite ({newCapacity}), planlı bir uçuştaki satılmış bilet sayısından ({maxSold}) az olamaz.");

        aircraft.Apply(request);
        await db.SaveChangesAsync(ct);
        return AircraftMappings.ToDtoFunc(aircraft);
    }

    /// <summary>Uçak silinmez, pasifleştirilir (soft delete). Gelecekte uçuşu varsa engellenir.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var aircraft = await db.Aircrafts.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Uçak", id);
        var hasFutureFlights = await db.Flights.AnyAsync(f => f.AircraftId == id && f.ScheduledDeparture > DateTime.Now
                                                             && f.Status != FlightStatus.Cancelled, ct);
        if (hasFutureFlights)
            throw new BusinessRuleException("Bu uçağa atanmış gelecek uçuşlar var. Önce uçuşları başka uçağa aktarın.");
        db.Aircrafts.Remove(aircraft);   // DbContext bunu soft delete'e çevirir
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureUniqueAsync(string registration, int? id, CancellationToken ct)
    {
        var reg = registration.Trim().ToUpperInvariant();
        if (await db.Aircrafts.AnyAsync(a => a.RegistrationNumber == reg && a.Id != id, ct))
            throw new ConflictException($"{reg} tescil numaralı uçak zaten kayıtlı.");
    }
}

public class PassengerService(IApplicationDbContext db) : IPassengerService
{
    public async Task<PagedResult<PassengerDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Passengers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(p => p.FirstName.Contains(s) || p.LastName.Contains(s) || p.Email.Contains(s)
                          || p.PassportNumber.Contains(s) || (p.PhoneNumber != null && p.PhoneNumber.Contains(s)));
        }
        return await q.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
                      .Select(PassengerMappings.ToDto).ToPagedResultAsync(page, pageSize, ct);
    }

    public Task<PassengerDto> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Passengers.AsNoTracking().Where(p => p.Id == id).Select(PassengerMappings.ToDto).FirstOrNotFoundAsync("Yolcu", id, ct);

    public async Task<PassengerDto?> GetByUserIdAsync(int userId, CancellationToken ct = default) =>
        await db.Passengers.AsNoTracking().Where(p => p.UserId == userId).Select(PassengerMappings.ToDto).FirstOrDefaultAsync(ct);

    public async Task<PassengerDto> CreateAsync(PassengerRequest request, CancellationToken ct = default)
    {
        await EnsureUniqueAsync(request, null, ct);
        var passenger = new Passenger();
        passenger.Apply(request);
        db.Passengers.Add(passenger);
        await db.SaveChangesAsync(ct);
        return PassengerMappings.ToDtoFunc(passenger);
    }

    public async Task<PassengerDto> UpdateAsync(int id, PassengerRequest request, CancellationToken ct = default)
    {
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Yolcu", id);
        await EnsureUniqueAsync(request, id, ct);
        passenger.Apply(request);
        await db.SaveChangesAsync(ct);
        return PassengerMappings.ToDtoFunc(passenger);
    }

    /// <summary>Yolcu pasifleştirilir (soft delete). Aktif rezervasyonu varsa engellenir.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Yolcu", id);
        var hasActive = await db.Tickets.AnyAsync(t => t.PassengerId == id && t.Flight.ScheduledDeparture > DateTime.Now
            && (t.Status == TicketStatus.Reserved || t.Status == TicketStatus.Issued || t.Status == TicketStatus.CheckedIn), ct);
        if (hasActive)
            throw new BusinessRuleException("Yolcunun gelecekte aktif bileti var; önce rezervasyonları iptal edin.");
        db.Passengers.Remove(passenger);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PassengerHistoryDto> GetHistoryAsync(int id, CancellationToken ct = default)
    {
        var passenger = await GetByIdAsync(id, ct);
        var reservations = await db.Reservations.AsNoTracking()
            .Where(r => r.PassengerId == id || r.Tickets.Any(t => t.PassengerId == id))
            .OrderByDescending(r => r.ReservationDate)
            .Select(ReservationMappings.ToSummary)
            .ToListAsync(ct);
        var tickets = await db.Tickets.AsNoTracking()
            .Where(t => t.PassengerId == id)
            .OrderByDescending(t => t.Flight.ScheduledDeparture)
            .Select(TicketMappings.ToDto)
            .ToListAsync(ct);
        return new PassengerHistoryDto { Passenger = passenger, Reservations = reservations, Tickets = tickets };
    }

    private async Task EnsureUniqueAsync(PassengerRequest r, int? id, CancellationToken ct)
    {
        var email = r.Email.Trim().ToLowerInvariant();
        var passport = r.PassportNumber.Trim().ToUpperInvariant();
        if (await db.Passengers.AnyAsync(p => p.Id != id && p.Email == email, ct))
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir yolcu var.");
        if (await db.Passengers.AnyAsync(p => p.Id != id && p.PassportNumber == passport, ct))
            throw new ConflictException("Bu pasaport numarasıyla kayıtlı bir yolcu var.");
    }
}
