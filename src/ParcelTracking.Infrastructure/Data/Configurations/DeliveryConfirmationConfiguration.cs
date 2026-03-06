using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class DeliveryConfirmationConfiguration : IEntityTypeConfiguration<DeliveryConfirmation>
{
    public void Configure(EntityTypeBuilder<DeliveryConfirmation> builder)
    {

        builder.ConfigureAuditableEntity();
        _ = builder.HasKey(static dc => dc.Id);

        _ = builder.Property(static dc => dc.Id)
            .ValueGeneratedOnAdd();

        _ = builder.Property(static dc => dc.ReceivedBy)
            .HasMaxLength(200);

        _ = builder.Property(static dc => dc.DeliveryLocation)
            .HasMaxLength(200);

        // Ensure one confirmation per parcel at the database level
        _ = builder.HasIndex(static dc => dc.ParcelId)
            .IsUnique();
    }
}
