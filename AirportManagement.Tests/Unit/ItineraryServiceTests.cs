using AirportManagement.Application.Services;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using AirportManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AirportManagement.Tests.Unit;

/// <summary>Aktarmalı yolculuk arama kuralları (minimum bağlantı süresi, fiyat indirimi).</summary>
public class ItineraryServiceTests
{
    private static AirportDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AirportDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new AirportDbContext(options);
    }

    [Fact]
    public async Task Connection_ViaIstanbul_IsFound_WhenLayoverIsValid()
    {
        await using var db = NewDb();
        var cdg = new Airport { IataCode = "CDG", Name = "Charles de Gaulle", City = "Paris", Country = "Fransa", Latitude = 49.0097, Longitude = 2.5479 };
        var ist = new Airport { IataCode = "IST", Name = "İstanbul", City = "İstanbul", Country = "Türkiye", Latitude = 41.275, Longitude = 28.752 };
        var icn = new Airport { IataCode = "ICN", Name = "Incheon", City = "Seoul", Country = "Güney Kore", Latitude = 37.469, Longitude = 126.451 };
        var plane = new Aircraft { RegistrationNumber = "TC-TST", Manufacturer = "Airbus", Model = "A321", Capacity = 180, EconomySeats = 180, SeatsPerRow = 6, ManufactureYear = 2020 };
        db.AddRange(cdg, ist, icn, plane);
        var day = DateTime.Today.AddDays(3);
        db.Flights.AddRange(
            new Flight { FlightNumber = "TK 1821", Airline = "Türk Hava Yolları", DepartureAirport = cdg, ArrivalAirport = ist, ScheduledDeparture = day.AddHours(8), ScheduledArrival = day.AddHours(11.5), Aircraft = plane, BasePrice = 5000, Status = FlightStatus.Scheduled },
            new Flight { FlightNumber = "TK 90", Airline = "Türk Hava Yolları", DepartureAirport = ist, ArrivalAirport = icn, ScheduledDeparture = day.AddHours(13), ScheduledArrival = day.AddHours(23), Aircraft = plane, BasePrice = 20000, Status = FlightStatus.Scheduled },
            // 30 dk bağlantı: minimum aktarma süresinin altında → sonuç olmamalı
            new Flight { FlightNumber = "TK 92", Airline = "Türk Hava Yolları", DepartureAirport = ist, ArrivalAirport = icn, ScheduledDeparture = day.AddHours(12), ScheduledArrival = day.AddHours(22), Aircraft = plane, BasePrice = 18000, Status = FlightStatus.Scheduled });
        await db.SaveChangesAsync();

        var result = await new ItineraryService(db).SearchAsync("CDG", "ICN", DateOnly.FromDateTime(day));

        var only = Assert.Single(result);
        Assert.Equal(1, only.Stops);
        Assert.Equal("IST", only.ConnectionAirport);
        Assert.Equal(90, only.LayoverMinutes);
        Assert.Equal(25000m, only.TotalPrice);        // 5000 + 20000
        Assert.InRange(only.DistanceKm ?? 0, 8800, 9100);
    }

    [Fact]
    public async Task SameAirport_IsRejected()
    {
        await using var db = NewDb();
        await Assert.ThrowsAsync<AirportManagement.Core.Exceptions.BusinessRuleException>(() =>
            new ItineraryService(db).SearchAsync("IST", "IST", DateOnly.FromDateTime(DateTime.Today)));
    }
}
