using AirportManagement.Application.Common;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Application.Mappings;
using AirportManagement.Core.DTOs;
using AirportManagement.Core.Enums;
using AirportManagement.Core.Exceptions;
using AirportManagement.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Application.Services;

/// <summary>
/// Yolculuk arama. Kural:
/// - Direkt: seçilen gün, iki nokta arasındaki iptal edilmemiş ve kalkışı geçmemiş seferler
/// - Aktarmalı: kalkış → IST ve IST → varış; bağlantı süresi 60 dk – 12 saat (minimum aktarma süresi kuralı)
/// - Aktarmalı fiyat iki bacağın taban fiyatlarının toplamıdır (her bacak ayrı rezervasyon/bilettir)
/// </summary>
public class ItineraryService(IApplicationDbContext db) : IItineraryService
{
    public const string Hub = "IST";
    public const int MinConnectMinutes = 60;
    public const int MaxConnectMinutes = 720;

    public async Task<IReadOnlyList<ItineraryDto>> SearchAsync(string from, string to, DateOnly date, CancellationToken ct = default)
    {
        from = (from ?? "").Trim().ToUpperInvariant();
        to = (to ?? "").Trim().ToUpperInvariant();
        if (from.Length != 3 || to.Length != 3) throw new BusinessRuleException("Kalkış ve varış için 3 harfli IATA kodu girin.");
        if (from == to) throw new BusinessRuleException("Kalkış ve varış havalimanı aynı olamaz.");

        var codes = new[] { from, to };
        var ap = await db.Airports.AsNoTracking().Where(a => codes.Contains(a.IataCode))
            .Select(a => new { a.IataCode, a.Latitude, a.Longitude }).ToListAsync(ct);
        if (ap.All(a => a.IataCode != from)) throw new NotFoundException("Havalimanı", from);
        if (ap.All(a => a.IataCode != to)) throw new NotFoundException("Havalimanı", to);
        var a1 = ap.First(a => a.IataCode == from); var a2 = ap.First(a => a.IataCode == to);
        double? km = a1.Latitude is null || a2.Latitude is null ? null
            : Math.Round(GeoMath.DistanceKm(a1.Latitude.Value, a1.Longitude!.Value, a2.Latitude.Value, a2.Longitude!.Value));

        var start = date.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var now = DateTime.Now;
        var bookable = db.Flights.AsNoTracking()
            .Where(f => f.Status != FlightStatus.Cancelled && f.Status != FlightStatus.Departed && f.Status != FlightStatus.Arrived
                        && f.ScheduledDeparture > now);

        var direct = await bookable
            .Where(f => f.DepartureAirport.IataCode == from && f.ArrivalAirport.IataCode == to
                        && f.ScheduledDeparture >= start && f.ScheduledDeparture < end)
            .OrderBy(f => f.ScheduledDeparture).Select(FlightMappings.ToDto).ToListAsync(ct);

        var result = direct.Select(f => new ItineraryDto { Segments = [f], TotalPrice = f.BasePrice, DistanceKm = km }).ToList();

        if (from != Hub && to != Hub)
        {
            var first = await bookable
                .Where(f => f.DepartureAirport.IataCode == from && f.ArrivalAirport.IataCode == Hub
                            && f.ScheduledDeparture >= start && f.ScheduledDeparture < end)
                .Select(FlightMappings.ToDto).ToListAsync(ct);
            if (first.Count > 0)
            {
                var minDep = first.Min(f => f.ScheduledArrival).AddMinutes(MinConnectMinutes);
                var maxDep = first.Max(f => f.ScheduledArrival).AddMinutes(MaxConnectMinutes);
                var second = await bookable
                    .Where(f => f.DepartureAirport.IataCode == Hub && f.ArrivalAirport.IataCode == to
                                && f.ScheduledDeparture >= minDep && f.ScheduledDeparture <= maxDep)
                    .Select(FlightMappings.ToDto).ToListAsync(ct);

                foreach (var f1 in first)
                foreach (var f2 in second)
                {
                    var layover = (int)(f2.ScheduledDeparture - f1.ScheduledArrival).TotalMinutes;
                    if (layover is < MinConnectMinutes or > MaxConnectMinutes) continue;
                    result.Add(new ItineraryDto
                    {
                        Segments = [f1, f2], LayoverMinutes = layover, ConnectionAirport = Hub,
                        TotalPrice = f1.BasePrice + f2.BasePrice, DistanceKm = km
                    });
                }
            }
        }

        return result.Where(i => i.AvailableSeats > 0)
            .OrderBy(i => i.Stops).ThenBy(i => i.Departure)
            .Take(40).ToList();
    }
}
