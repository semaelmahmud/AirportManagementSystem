using System.Linq.Expressions;
using AirportManagement.Application.Common.Interfaces;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Entities.Common;
using AirportManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AirportManagement.Infrastructure.Data;

/// <summary>
/// Veritabanının C# karşılığı (EF Core Code First).
/// - Her DbSet bir tabloyu temsil eder
/// - Tablo kuralları (PK, FK, UNIQUE, CHECK, indeks) Configurations klasöründedir
/// - IdentityDbContext: Users, Roles, UserRoles tablolarını hazır getirir
/// - SaveChanges'i ezerek: tarih alanları, soft delete ve otomatik AuditLog sağlanır
/// </summary>
public class AirportDbContext(DbContextOptions<AirportDbContext> options, ICurrentUserService? currentUser = null)
    : IdentityDbContext<AppUser, AppRole, int>(options), IApplicationDbContext
{
    public DbSet<Passenger> Passengers => Set<Passenger>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<EmployeeShift> EmployeeShifts => Set<EmployeeShift>();
    public DbSet<Airport> Airports => Set<Airport>();
    public DbSet<Aircraft> Aircrafts => Set<Aircraft>();
    public DbSet<FlightStatusLookup> FlightStatuses => Set<FlightStatusLookup>();
    public DbSet<Flight> Flights => Set<Flight>();
    public DbSet<Terminal> Terminals => Set<Terminal>();
    public DbSet<Gate> Gates => Set<Gate>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();
    public DbSet<Baggage> Baggages => Set<Baggage>();
    public DbSet<BaggageTracking> BaggageTracking => Set<BaggageTracking>();
    public DbSet<SecurityCheck> SecurityChecks => Set<SecurityCheck>();
    public DbSet<LostItem> LostItems => Set<LostItem>();
    public DbSet<LostItemClaim> LostItemClaims => Set<LostItemClaim>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    /// <summary>Değişiklikleri AuditLogs tablosuna otomatik yazılacak kritik tablolar.</summary>
    private static readonly HashSet<Type> AuditedTypes =
    [
        typeof(Flight), typeof(Reservation), typeof(Ticket), typeof(Payment), typeof(CheckIn),
        typeof(Baggage), typeof(Passenger), typeof(Employee), typeof(Aircraft), typeof(Gate),
        typeof(Terminal), typeof(SecurityCheck), typeof(LostItem), typeof(LostItemClaim)
    ];

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Tüm para alanları DECIMAL(18,2) olsun (tek tek yazmaya gerek kalmaz)
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity tablolarına şartnamedeki isimleri ver
        builder.Entity<AppUser>(b =>
        {
            b.ToTable("Users");
            b.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        });
        builder.Entity<AppRole>(b =>
        {
            b.ToTable("Roles");
            b.Property(r => r.Description).HasMaxLength(200);
        });
        builder.Entity<IdentityUserRole<int>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<int>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<int>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<int>>().ToTable("UserTokens");

        // Configurations klasöründeki tüm IEntityTypeConfiguration sınıflarını uygula
        builder.ApplyConfigurationsFromAssembly(typeof(AirportDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;

            // 1) SOFT DELETE: IsDeleted = true olan kayıtlar sorgulara otomatik olarak gelmez
            if (typeof(BaseEntity).IsAssignableFrom(clr) && entityType.BaseType is null)
            {
                var parameter = Expression.Parameter(clr, "e");
                var body = Expression.Equal(
                    Expression.Property(parameter, nameof(BaseEntity.IsDeleted)),
                    Expression.Constant(false));
                builder.Entity(clr).HasQueryFilter(Expression.Lambda(body, parameter));
                builder.Entity(clr).Property(nameof(BaseEntity.CreatedAt)).HasDefaultValueSql("GETDATE()");
            }

            // 2) İLİŞKİSEL BÜTÜNLÜK: Kendi tablolarımızda zincirleme silme (CASCADE) yok.
            //    İlişkili kaydı olan bir satır yanlışlıkla fiziksel olarak silinemez.
            if (clr.Assembly == typeof(BaseEntity).Assembly)
            {
                foreach (var fk in entityType.GetForeignKeys().Where(fk => fk.DeleteBehavior == DeleteBehavior.Cascade))
                    fk.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        SaveChangesAsync(acceptAllChangesOnSuccess).GetAwaiter().GetResult();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    break;
                case EntityState.Deleted:
                    // Fiziksel silme yerine soft delete
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAt = now;
                    break;
            }
        }

        var audits = CollectAuditEntries();
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        if (audits.Count > 0)
        {
            foreach (var (entry, action, details) in audits)
            {
                AuditLogs.Add(new AuditLog
                {
                    UserId = currentUser?.UserId,
                    UserName = currentUser?.UserName ?? "system",
                    IpAddress = currentUser?.IpAddress,
                    Action = action,
                    EntityName = entry.Metadata.ClrType.Name,
                    EntityId = (entry.Entity as BaseEntity)?.Id.ToString(),
                    Details = details,
                    Timestamp = now
                });
            }
            await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        return result;
    }

    /// <summary>
    /// Kritik tablolardaki değişiklikleri toplar. GÜVENLİK: Değerler yazılmaz,
    /// yalnızca değişen ALAN ADLARI yazılır (pasaport, maaş gibi hassas veriler loga düşmez).
    /// İstisna: "Status" alanlarının eski → yeni değeri yazılır (hassas değil, raporlama için faydalı).
    /// </summary>
    private List<(EntityEntry Entry, string Action, string? Details)> CollectAuditEntries()
    {
        var list = new List<(EntityEntry, string, string?)>();
        foreach (var entry in ChangeTracker.Entries().Where(e => AuditedTypes.Contains(e.Metadata.ClrType)))
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    list.Add((entry, "Create", null));
                    break;
                case EntityState.Modified:
                    var isSoftDelete = entry.Entity is BaseEntity { IsDeleted: true }
                                       && entry.Property(nameof(BaseEntity.IsDeleted)).IsModified;
                    if (isSoftDelete)
                    {
                        list.Add((entry, "Delete", "Soft delete"));
                        break;
                    }
                    var changed = entry.Properties
                        .Where(p => p.IsModified && p.Metadata.Name is not (nameof(BaseEntity.UpdatedAt)))
                        .Select(p => p.Metadata.Name == "Status"
                            ? $"Status: {p.OriginalValue} → {p.CurrentValue}"
                            : p.Metadata.Name)
                        .ToList();
                    if (changed.Count > 0)
                        list.Add((entry, "Update", string.Join(", ", changed)));
                    break;
            }
        }
        return list;
    }
}
