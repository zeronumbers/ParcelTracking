using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class ParcelConfiguration : IEntityTypeConfiguration<Parcel>
{
    public void Configure(EntityTypeBuilder<Parcel> builder)
    {
        builder.ConfigureAuditableEntity();

        _ = builder.HasKey(static p => p.Id);

        _ = builder.Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        // Unique tracking number
        _ = builder.HasIndex(static p => p.TrackingNumber)
            .IsUnique();

        _ = builder.Property(static p => p.TrackingNumber)
            .HasMaxLength(15)
            .IsRequired();

        _ = builder.Property(static p => p.ServiceType)
            .HasMaxLength(20)
            .IsRequired();
        _ = builder.Property(static p => p.Status)
            .HasMaxLength(30)
            .IsRequired();


        _ = builder.Property(static p => p.Description)
            .HasMaxLength(500);
        _ = builder.Property(static p => p.Currency)
            .HasMaxLength(3)
            .HasDefaultValue("USD");

        // Shipper address (many-to-one)
        _ = builder.HasOne(static p => p.ShipperAddress)
            .WithMany()
            .HasForeignKey(static p => p.ShipperAddressId)
            .OnDelete(DeleteBehavior.Restrict);

        // Recipient address (many-to-one)
        _ = builder.HasOne(static p => p.RecipientAddress)
            .WithMany()
            .HasForeignKey(static p => p.RecipientAddressId)
            .OnDelete(DeleteBehavior.Restrict);

        // Tracking events (one-to-many)
        _ = builder.HasMany(static p => p.TrackingEvents)
            .WithOne(static te => te.Parcel)
            .HasForeignKey(static te => te.ParcelId)
            .OnDelete(DeleteBehavior.Cascade);

        // Content items (one-to-many)
        _ = builder.HasMany(static p => p.ContentItems)
            .WithOne(static ci => ci.Parcel)
            .HasForeignKey(static ci => ci.ParcelId)
            .OnDelete(DeleteBehavior.Cascade);

        // Delivery confirmation (one-to-one optional)
        _ = builder.HasOne(static p => p.DeliveryConfirmation)
            .WithOne(static dc => dc.Parcel)
            .HasForeignKey<DeliveryConfirmation>(static dc => dc.ParcelId)
            .OnDelete(DeleteBehavior.Cascade);

        // Parcel watchers (many-to-many)
        _ = builder.HasMany(static p => p.Watchers)
            .WithMany(static w => w.Parcels);

        // Indexes for common queries
        _ = builder.HasIndex(static p => p.Status);
        _ = builder.HasIndex(static p => p.ServiceType);
        _ = builder.HasIndex(static p => p.CreatedAt);
        _ = builder.HasIndex(static p => new { p.Status, p.ServiceType });

        // Decimal precision
        _ = builder.Property(static p => p.Weight)
            .HasPrecision(10, 2);

        _ = builder.Property(static p => p.Length)
            .HasPrecision(10, 2);

        _ = builder.Property(static p => p.Width)
            .HasPrecision(10, 2);

        _ = builder.Property(static p => p.Height)
            .HasPrecision(10, 2);

        _ = builder.Property(static p => p.DeclaredValue)
            .HasPrecision(12, 2);
    }
}
