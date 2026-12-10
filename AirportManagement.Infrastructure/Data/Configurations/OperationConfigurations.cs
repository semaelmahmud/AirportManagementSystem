using AirportManagement.Core.Entities;
using AirportManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

public class BaggageConfiguration : IEntityTypeConfiguration<Baggage>
{
    public void Configure(EntityTypeBuilder<Baggage> b)
    {
        b.ToTable("Baggages", t => t.HasCheckConstraint("CK_Baggages_Weight", "[WeightKg] > 0 AND [WeightKg] <= 50"));
        b.Property(x => x.TrackingNumber).HasMaxLength(12).IsRequired();
        b.Property(x => x.WeightKg).HasPrecision(5, 2);
        b.Property(x => x.Description).HasMaxLength(200);
        b.Property(x => x.CurrentLocation).HasMaxLength(150).IsRequired();
        b.HasIndex(x => x.TrackingNumber).IsUnique();
        b.HasIndex(x => x.Status);
        b.HasOne(x => x.Passenger).WithMany(p => p.Baggages).HasForeignKey(x => x.PassengerId);
        b.HasOne(x => x.Flight).WithMany(f => f.Baggages).HasForeignKey(x => x.FlightId);
        b.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId);
    }
}

public class BaggageTrackingConfiguration : IEntityTypeConfiguration<BaggageTracking>
{
    public void Configure(EntityTypeBuilder<BaggageTracking> b)
    {
        b.ToTable("BaggageTracking");
        b.Property(x => x.Location).HasMaxLength(150).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(300);
        b.HasIndex(x => new { x.BaggageId, x.Timestamp });
        b.HasOne(x => x.Baggage).WithMany(g => g.TrackingHistory).HasForeignKey(x => x.BaggageId);
        b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId);
    }
}

public class SecurityCheckConfiguration : IEntityTypeConfiguration<SecurityCheck>
{
    public void Configure(EntityTypeBuilder<SecurityCheck> b)
    {
        b.ToTable("SecurityChecks", t =>
            t.HasCheckConstraint("CK_SecurityChecks_Subject", "[PassengerId] IS NOT NULL OR [BaggageId] IS NOT NULL"));
        b.Property(x => x.Checkpoint).HasMaxLength(60);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.HasIndex(x => x.CheckTime);
        b.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId);
        b.HasOne(x => x.Baggage).WithMany().HasForeignKey(x => x.BaggageId);
        b.HasOne(x => x.Flight).WithMany().HasForeignKey(x => x.FlightId);
        b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId);
    }
}

public class LostItemConfiguration : IEntityTypeConfiguration<LostItem>
{
    public void Configure(EntityTypeBuilder<LostItem> b)
    {
        b.ToTable("LostItems");
        b.Property(x => x.ReferenceCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Category).HasMaxLength(60).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Color).HasMaxLength(30);
        b.Property(x => x.Location).HasMaxLength(150).IsRequired();
        b.Property(x => x.StorageLocation).HasMaxLength(100);
        b.HasIndex(x => x.ReferenceCode).IsUnique();
        b.HasIndex(x => new { x.Type, x.Status });
        b.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId);
        b.HasOne(x => x.FoundByEmployee).WithMany().HasForeignKey(x => x.FoundByEmployeeId);
    }
}

public class LostItemClaimConfiguration : IEntityTypeConfiguration<LostItemClaim>
{
    public void Configure(EntityTypeBuilder<LostItemClaim> b)
    {
        b.ToTable("LostItemClaims");
        b.Property(x => x.ProofDescription).HasMaxLength(500).IsRequired();
        b.Property(x => x.ResolutionNotes).HasMaxLength(300);
        b.HasOne(x => x.LostItem).WithMany(l => l.Claims).HasForeignKey(x => x.LostItemId);
        b.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId);
        b.HasOne(x => x.ResolvedByEmployee).WithMany().HasForeignKey(x => x.ResolvedByEmployeeId);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("Notifications");
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        b.Property(x => x.TargetRole).HasMaxLength(50);
        b.HasIndex(x => new { x.UserId, x.IsRead });
        b.HasIndex(x => x.CreatedAt);
        b.HasOne(x => x.Flight).WithMany().HasForeignKey(x => x.FlightId);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs");
        b.HasKey(x => x.Id);
        b.Property(x => x.UserName).HasMaxLength(256);
        b.Property(x => x.Action).HasMaxLength(50).IsRequired();
        b.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityId).HasMaxLength(50);
        b.Property(x => x.Details).HasMaxLength(2000);
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.HasIndex(x => x.Timestamp);
        b.HasIndex(x => new { x.EntityName, x.EntityId });
    }
}
