using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {

        builder.ConfigureAuditableEntity();

        _ = builder.HasKey(static a => a.Id);

        _ = builder.Property(static a => a.Id)
            .ValueGeneratedOnAdd();

        _ = builder.Property(static a => a.Street1)
            .IsRequired()
            .HasMaxLength(200);

        _ = builder.Property(static a => a.Street2)
            .HasMaxLength(200);

        _ = builder.Property(static a => a.City)
            .IsRequired()
            .HasMaxLength(100);

        _ = builder.Property(static a => a.State)
            .IsRequired()
            .HasMaxLength(100);

        _ = builder.Property(static a => a.PostalCode)
            .IsRequired()
            .HasMaxLength(20);

        _ = builder.Property(static a => a.CountryCode)
            .IsRequired()
            .HasMaxLength(2);

        _ = builder.Property(static a => a.ContactName)
            .HasMaxLength(150);

        _ = builder.Property(static a => a.CompanyName)
            .HasMaxLength(200);

        _ = builder.Property(static a => a.Phone)
            .HasMaxLength(20);

        _ = builder.Property(static a => a.Email)
            .HasMaxLength(254);

        _ = builder.HasIndex(static a => a.PostalCode);
    }
}
