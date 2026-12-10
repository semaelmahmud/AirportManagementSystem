using AirportManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> b)
    {
        b.ToTable("Reviews", t => t.HasCheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5"));
        b.Property(x => x.Title).HasMaxLength(120).IsRequired();
        b.Property(x => x.Comment).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.Property(x => x.AuthorName).HasMaxLength(100).IsRequired();
        b.Property(x => x.AuthorEmail).HasMaxLength(256);
        b.Property(x => x.Language).HasMaxLength(5).IsRequired();
        b.Property(x => x.ModeratorNote).HasMaxLength(300);
        b.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}

public class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> b)
    {
        b.ToTable("Feedbacks");
        b.Property(x => x.ReferenceNumber).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.ReferenceNumber).IsUnique();
        b.Property(x => x.Subject).HasMaxLength(150).IsRequired();
        b.Property(x => x.Message).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.PnrCode).HasMaxLength(6);
        b.Property(x => x.Response).HasMaxLength(4000);
        b.Property(x => x.RespondedBy).HasMaxLength(150);
        b.HasIndex(x => new { x.Status, x.Type });
    }
}

public class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
{
    public void Configure(EntityTypeBuilder<ActivityLog> b)
    {
        b.ToTable("ActivityLogs");
        b.Property(x => x.Path).HasMaxLength(300);
        b.Property(x => x.UserEmail).HasMaxLength(256);
        b.Property(x => x.UserName).HasMaxLength(150);
        b.Property(x => x.VisitorHash).HasMaxLength(64);
        b.Property(x => x.UserAgent).HasMaxLength(300);
        b.Property(x => x.Language).HasMaxLength(10);
        b.Property(x => x.Referrer).HasMaxLength(300);
        b.Property(x => x.Timestamp).HasDefaultValueSql("GETDATE()");
        b.HasIndex(x => new { x.Type, x.Timestamp });
        b.HasIndex(x => x.Timestamp);
    }
}
