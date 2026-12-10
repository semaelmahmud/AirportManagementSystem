using AirportManagement.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportManagement.Infrastructure.Data.Configurations;

public class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> b)
    {
        b.ToTable("ExchangeRates", t =>
        {
            t.HasCheckConstraint("CK_ExchangeRates_Code", "LEN([CurrencyCode]) = 3");
            t.HasCheckConstraint("CK_ExchangeRates_Unit", "[Unit] > 0");
            t.HasCheckConstraint("CK_ExchangeRates_Selling", "[ForexSelling] > 0");
        });
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.CurrencyName).HasMaxLength(80).IsRequired();
        b.Property(x => x.Source).HasMaxLength(20).IsRequired();
        // Kurlar 4-6 ondalıklıdır (örn. KRW 0,03868) → DECIMAL(18,6)
        b.Property(x => x.ForexBuying).HasPrecision(18, 6);
        b.Property(x => x.ForexSelling).HasPrecision(18, 6);
        // Aynı gün aynı para biriminden tek kur
        b.HasIndex(x => new { x.CurrencyCode, x.RateDate }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => x.RateDate);
    }
}
