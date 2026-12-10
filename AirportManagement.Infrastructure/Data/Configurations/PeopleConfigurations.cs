using AirportManagement.Core.Entities;
using AirportManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

// =====================================================================
// FLUENT API: Tablo kuralları C# ile tanımlanır, migration bunları SQL'e çevirir.
//   HasMaxLength  → NVARCHAR(n)        IsRequired → NOT NULL
//   HasIndex().IsUnique() → UNIQUE     HasCheckConstraint → CHECK
//   HasFilter("[IsDeleted] = 0") → silinmiş kayıtlar benzersizlik kontrolüne girmez
// =====================================================================

public class PassengerConfiguration : IEntityTypeConfiguration<Passenger>
{
    public void Configure(EntityTypeBuilder<Passenger> b)
    {
        b.ToTable("Passengers", t =>
        {
            t.HasCheckConstraint("CK_Passengers_PassportAfterBirth", "[PassportExpiryDate] > [DateOfBirth]");
        });
        b.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
        b.Property(p => p.LastName).HasMaxLength(100).IsRequired();
        b.Property(p => p.Email).HasMaxLength(256).IsRequired();
        b.Property(p => p.PhoneNumber).HasMaxLength(30);
        b.Property(p => p.Gender).HasMaxLength(20);
        b.Property(p => p.Nationality).HasMaxLength(60).IsRequired();
        b.Property(p => p.PassportNumber).HasMaxLength(20).IsRequired();
        b.Property(p => p.Address).HasMaxLength(300);

        b.HasIndex(p => p.Email).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(p => p.PassportNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(p => new { p.LastName, p.FirstName });
        b.HasIndex(p => p.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");

        // Kullanıcı hesabı silinirse yolcu kaydı kalır, bağlantı boşalır
        b.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> b)
    {
        b.ToTable("Departments");
        b.Property(d => d.Name).HasMaxLength(100).IsRequired();
        b.Property(d => d.Description).HasMaxLength(300);
        b.HasIndex(d => d.Name).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> b)
    {
        b.ToTable("Employees", t =>
        {
            t.HasCheckConstraint("CK_Employees_Salary", "[Salary] > 0");
        });
        b.Property(e => e.EmployeeNumber).HasMaxLength(20).IsRequired();
        b.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
        b.Property(e => e.LastName).HasMaxLength(100).IsRequired();
        b.Property(e => e.Email).HasMaxLength(256).IsRequired();
        b.Property(e => e.PhoneNumber).HasMaxLength(30);
        b.Property(e => e.Position).HasMaxLength(100).IsRequired();

        b.HasIndex(e => e.EmployeeNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(e => e.Email).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(e => e.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");

        b.HasOne(e => e.Department).WithMany(d => d.Employees).HasForeignKey(e => e.DepartmentId);
        b.HasOne<AppUser>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> b)
    {
        b.ToTable("Shifts", t => t.HasCheckConstraint("CK_Shifts_Times", "[StartTime] <> [EndTime]"));
        b.Property(s => s.Name).HasMaxLength(50).IsRequired();
    }
}

public class EmployeeShiftConfiguration : IEntityTypeConfiguration<EmployeeShift>
{
    public void Configure(EntityTypeBuilder<EmployeeShift> b)
    {
        b.ToTable("EmployeeShifts");
        b.Property(s => s.Notes).HasMaxLength(200);
        // Bir personel aynı gün iki vardiyaya atanamaz
        b.HasIndex(s => new { s.EmployeeId, s.WorkDate }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne(s => s.Employee).WithMany(e => e.ShiftAssignments).HasForeignKey(s => s.EmployeeId);
        b.HasOne(s => s.Shift).WithMany(s => s.Assignments).HasForeignKey(s => s.ShiftId);
    }
}
