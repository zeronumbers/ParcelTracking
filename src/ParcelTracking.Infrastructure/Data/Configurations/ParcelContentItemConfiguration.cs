using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class ParcelContentItemConfiguration : IEntityTypeConfiguration<ParcelContentItem>
{
    public void Configure(EntityTypeBuilder<ParcelContentItem> builder)
    {
        builder.ConfigureAuditableEntity();

        _ = builder.HasKey(static ci => ci.Id);

        _ = builder.Property(static ci => ci.Id)
            .ValueGeneratedOnAdd();

        _ = builder.Property(static ci => ci.HsCode)
            .HasMaxLength(7);
        _ = builder.Property(static ci => ci.Description)
            .HasMaxLength(200);
        _ = builder.Property(static p => p.Currency)
            .HasMaxLength(3)
            .HasDefaultValue("USD");
        _ = builder.Property(static ci => ci.CountryOfOrigin)
            .HasMaxLength(2);
        _ = builder.HasIndex(static ci => ci.ParcelId);
        _ = builder.HasIndex(static ci => ci.HsCode);

        _ = builder.Property(static ci => ci.UnitValue)
            .HasPrecision(12, 2);

        _ = builder.Property(static ci => ci.Weight)
            .HasPrecision(10, 2);
    }
}
