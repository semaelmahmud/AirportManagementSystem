using AirportManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> b)
    {
        b.ToTable("Reservations", t => t.HasCheckConstraint("CK_Reservations_TotalAmount", "[TotalAmount] >= 0"));
        b.Property(r => r.PnrCode).HasMaxLength(6).IsFixedLength().IsRequired();
        b.Property(r => r.Notes).HasMaxLength(500);
        b.HasIndex(r => r.PnrCode).IsUnique();
        b.HasIndex(r => r.ReservationDate);
        b.HasOne(r => r.Passenger).WithMany(p => p.Reservations).HasForeignKey(r => r.PassengerId);
        b.HasOne(r => r.Flight).WithMany(f => f.Reservations).HasForeignKey(r => r.FlightId);
    }
}

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> b)
    {
        b.ToTable("Tickets", t => t.HasCheckConstraint("CK_Tickets_Price", "[Price] >= 0"));
        b.Property(t => t.TicketNumber).HasMaxLength(13).IsFixedLength().IsRequired();
        b.Property(t => t.SeatNumber).HasMaxLength(4);
        b.HasIndex(t => t.TicketNumber).IsUnique();

        // *** AYNI UÇUŞTA AYNI KOLTUK İKİ KEZ SATILAMAZ ***
        // Filtreli benzersiz indeks: koltuk atanmış, silinmemiş ve iptal (5) / iade (6)
        // edilmemiş biletler arasında (FlightId, SeatNumber) tekrar edemez.
        // Not: SQL Server filtreli indekste NOT IN desteklemez; bu yüzden geçerli durumlar
        // (Reserved=1, Issued=2, CheckedIn=3, Boarded=4) IN ile listelenir.
        // Servis katmanı da kontrol eder; bu indeks aynı anda gelen iki isteğe karşı son savunma hattıdır.
        b.HasIndex(t => new { t.FlightId, t.SeatNumber })
         .IsUnique()
         .HasDatabaseName("IX_Tickets_FlightId_SeatNumber")
         .HasFilter("[SeatNumber] IS NOT NULL AND [IsDeleted] = 0 AND [Status] IN (1, 2, 3, 4)");

        b.HasIndex(t => t.Status);
        b.HasOne(t => t.Reservation).WithMany(r => r.Tickets).HasForeignKey(t => t.ReservationId);
        b.HasOne(t => t.Passenger).WithMany(p => p.Tickets).HasForeignKey(t => t.PassengerId);
        b.HasOne(t => t.Flight).WithMany(f => f.Tickets).HasForeignKey(t => t.FlightId);
    }
}

public class CheckInConfiguration : IEntityTypeConfiguration<CheckIn>
{
    public void Configure(EntityTypeBuilder<CheckIn> b)
    {
        b.ToTable("CheckIns", t => t.HasCheckConstraint("CK_CheckIns_BoardingGroup", "[BoardingGroup] BETWEEN 1 AND 5"));
        b.Property(c => c.SeatNumber).HasMaxLength(4).IsRequired();
        b.Property(c => c.BoardingPassNumber).HasMaxLength(20).IsRequired();
        b.Property(c => c.QrCodeData).HasMaxLength(300).IsRequired();
        b.HasIndex(c => c.BoardingPassNumber).IsUnique();

        // Bire-bir ilişki: bir biletin en fazla bir check-in kaydı olur (TicketId UNIQUE)
        b.HasOne(c => c.Ticket).WithOne(t => t.CheckIn).HasForeignKey<CheckIn>(c => c.TicketId);
        b.HasOne(c => c.Employee).WithMany().HasForeignKey(c => c.EmployeeId);
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments", t =>
        {
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Payments_Refund", "[RefundedAmount] >= 0 AND [RefundedAmount] <= [Amount]");
        });
        b.Property(p => p.TransactionReference).HasMaxLength(40).IsRequired();
        b.Property(p => p.RefundReason).HasMaxLength(300);
        b.HasIndex(p => p.TransactionReference).IsUnique();
        b.HasIndex(p => p.PaidAt);
        b.HasOne(p => p.Reservation).WithMany(r => r.Payments).HasForeignKey(p => p.ReservationId);
    }
}
