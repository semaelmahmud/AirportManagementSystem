using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

public class AirportConfiguration : IEntityTypeConfiguration<Airport>
{
    public void Configure(EntityTypeBuilder<Airport> b)
    {
        b.ToTable("Airports", t => t.HasCheckConstraint("CK_Airports_IataLength", "LEN([IataCode]) = 3"));
        b.Property(a => a.IataCode).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(a => a.IcaoCode).HasMaxLength(4).IsFixedLength();
        b.Property(a => a.Name).HasMaxLength(150).IsRequired();
        b.Property(a => a.City).HasMaxLength(100).IsRequired();
        b.Property(a => a.Country).HasMaxLength(100).IsRequired();
        b.Property(a => a.TimeZone).HasMaxLength(60);
        b.Property(a => a.CountryCode).HasMaxLength(2).IsFixedLength();
        b.HasIndex(a => a.IataCode).IsUnique().HasFilter("[IsDeleted] = 0");
        // Arama ekranları şehir ve ülkeye göre süzer
        b.HasIndex(a => a.City);
        b.HasIndex(a => a.CountryCode);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Airports_Latitude", "[Latitude] IS NULL OR ([Latitude] >= -90 AND [Latitude] <= 90)");
            t.HasCheckConstraint("CK_Airports_Longitude", "[Longitude] IS NULL OR ([Longitude] >= -180 AND [Longitude] <= 180)");
        });
    }
}

public class TerminalConfiguration : IEntityTypeConfiguration<Terminal>
{
    public void Configure(EntityTypeBuilder<Terminal> b)
    {
        b.ToTable("Terminals");
        b.Property(t => t.Code).HasMaxLength(5).IsRequired();
        b.Property(t => t.Name).HasMaxLength(100).IsRequired();
        b.HasIndex(t => t.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public class GateConfiguration : IEntityTypeConfiguration<Gate>
{
    public void Configure(EntityTypeBuilder<Gate> b)
    {
        b.ToTable("Gates");
        b.Property(g => g.GateNumber).HasMaxLength(6).IsRequired();
        // Aynı terminalde aynı kapı numarası iki kez olamaz
        b.HasIndex(g => new { g.TerminalId, g.GateNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne(g => g.Terminal).WithMany(t => t.Gates).HasForeignKey(g => g.TerminalId);
    }
}

public class AircraftConfiguration : IEntityTypeConfiguration<Aircraft>
{
    public void Configure(EntityTypeBuilder<Aircraft> b)
    {
        b.ToTable("Aircrafts", t =>
        {
            t.HasCheckConstraint("CK_Aircrafts_Capacity", "[Capacity] > 0 AND [Capacity] = [EconomySeats] + [BusinessSeats] + [FirstClassSeats]");
            t.HasCheckConstraint("CK_Aircrafts_Seats", "[EconomySeats] >= 0 AND [BusinessSeats] >= 0 AND [FirstClassSeats] >= 0");
            t.HasCheckConstraint("CK_Aircrafts_SeatsPerRow", "[SeatsPerRow] BETWEEN 2 AND 10");
        });
        b.Property(a => a.RegistrationNumber).HasMaxLength(10).IsRequired();
        b.Property(a => a.Airline).HasMaxLength(3).IsRequired().HasDefaultValue("TK");
        b.Property(a => a.Manufacturer).HasMaxLength(60).IsRequired();
        b.Property(a => a.Model).HasMaxLength(60).IsRequired();
        b.HasIndex(a => a.RegistrationNumber).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

/// <summary>FlightStatuses tablosu: enum değerleriyle otomatik doldurulur (HasData → migration'a yazılır).</summary>
public class FlightStatusConfiguration : IEntityTypeConfiguration<FlightStatusLookup>
{
    public void Configure(EntityTypeBuilder<FlightStatusLookup> b)
    {
        b.ToTable("FlightStatuses");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Name).HasMaxLength(30).IsRequired();
        b.Property(s => s.DisplayNameTr).HasMaxLength(50).IsRequired();
        b.Property(s => s.Description).HasMaxLength(200);
        b.HasData(
            new FlightStatusLookup { Id = FlightStatus.Planned, Name = "Planned", DisplayNameTr = "Planlandı", Description = "Sefer planlandı, satış henüz açılmamış olabilir" },
            new FlightStatusLookup { Id = FlightStatus.Scheduled, Name = "Scheduled", DisplayNameTr = "Zamanında", Description = "Tarifeli, satışa açık" },
            new FlightStatusLookup { Id = FlightStatus.Boarding, Name = "Boarding", DisplayNameTr = "Biniş başladı", Description = "Yolcular uçağa alınıyor" },
            new FlightStatusLookup { Id = FlightStatus.Departed, Name = "Departed", DisplayNameTr = "Kalktı", Description = "Uçak kalkış yaptı" },
            new FlightStatusLookup { Id = FlightStatus.Arrived, Name = "Arrived", DisplayNameTr = "İndi", Description = "Uçak varış noktasına indi" },
            new FlightStatusLookup { Id = FlightStatus.Delayed, Name = "Delayed", DisplayNameTr = "Gecikmeli", Description = "Kalkış ertelendi" },
            new FlightStatusLookup { Id = FlightStatus.Cancelled, Name = "Cancelled", DisplayNameTr = "İptal", Description = "Sefer iptal edildi" });
    }
}

public class FlightConfiguration : IEntityTypeConfiguration<Flight>
{
    public void Configure(EntityTypeBuilder<Flight> b)
    {
        b.ToTable("Flights", t =>
        {
            t.HasCheckConstraint("CK_Flights_ArrivalAfterDeparture", "[ScheduledArrival] > [ScheduledDeparture]");
            t.HasCheckConstraint("CK_Flights_DifferentAirports", "[DepartureAirportId] <> [ArrivalAirportId]");
            t.HasCheckConstraint("CK_Flights_DelayMinutes", "[DelayMinutes] >= 0");
            t.HasCheckConstraint("CK_Flights_BasePrice", "[BasePrice] > 0");
        });
        b.Property(f => f.FlightNumber).HasMaxLength(10).IsRequired();
        b.Property(f => f.Airline).HasMaxLength(80).IsRequired();
        b.Property(f => f.DelayReason).HasMaxLength(300);

        // Durum: FlightStatuses tablosuna Foreign Key (sütun adı FlightStatusId)
        b.Property(f => f.Status).HasColumnName("FlightStatusId");
        b.HasOne<FlightStatusLookup>().WithMany().HasForeignKey(f => f.Status).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(f => f.DepartureAirport).WithMany(a => a.DepartingFlights).HasForeignKey(f => f.DepartureAirportId);
        b.HasOne(f => f.ArrivalAirport).WithMany(a => a.ArrivingFlights).HasForeignKey(f => f.ArrivalAirportId);
        b.HasOne(f => f.Aircraft).WithMany(a => a.Flights).HasForeignKey(f => f.AircraftId);
        b.HasOne(f => f.Gate).WithMany(g => g.Flights).HasForeignKey(f => f.GateId);

        // Aynı uçuş numarası aynı kalkış saatinde iki kez olamaz
        b.HasIndex(f => new { f.FlightNumber, f.ScheduledDeparture }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(f => f.ScheduledDeparture);
        b.HasIndex(f => f.Status);
        b.HasIndex(f => new { f.GateId, f.ScheduledDeparture });
    }
}
