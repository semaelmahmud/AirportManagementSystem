using AirportManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace AirportManagement.Application.Common.Interfaces;

/// <summary>
/// Application katmanının veritabanını gördüğü pencere.
/// Gerçek uygulaması Infrastructure'daki AirportDbContext'tir.
///
/// Neden Repository yerine bu arayüz? DbSet zaten bir "repository",
/// SaveChanges ise "unit of work" görevi görür. Her tablo için ayrı
/// repository sınıfı yazmak yerine LINQ sorgularını doğrudan servislerde
/// yazarız; servisler yine de SQL Server'ın varlığından habersizdir.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Passenger> Passengers { get; }
    DbSet<ExchangeRate> ExchangeRates { get; }
    DbSet<Review> Reviews { get; }
    DbSet<Feedback> Feedbacks { get; }
    DbSet<ActivityLog> ActivityLogs { get; }
    DbSet<Employee> Employees { get; }
    DbSet<Department> Departments { get; }
    DbSet<Shift> Shifts { get; }
    DbSet<EmployeeShift> EmployeeShifts { get; }
    DbSet<Airport> Airports { get; }
    DbSet<Aircraft> Aircrafts { get; }
    DbSet<FlightStatusLookup> FlightStatuses { get; }
    DbSet<Flight> Flights { get; }
    DbSet<Terminal> Terminals { get; }
    DbSet<Gate> Gates { get; }
    DbSet<Reservation> Reservations { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<CheckIn> CheckIns { get; }
    DbSet<Baggage> Baggages { get; }
    DbSet<BaggageTracking> BaggageTracking { get; }
    DbSet<SecurityCheck> SecurityChecks { get; }
    DbSet<LostItem> LostItems { get; }
    DbSet<LostItemClaim> LostItemClaims { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }

    /// <summary>Transaction (işlem bütünlüğü) gerektiğinde kullanılır.</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
