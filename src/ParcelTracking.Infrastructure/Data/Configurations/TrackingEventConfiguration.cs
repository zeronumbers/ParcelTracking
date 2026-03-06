using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class TrackingEventConfiguration : IEntityTypeConfiguration<TrackingEvent>
{
    public void Configure(EntityTypeBuilder<TrackingEvent> builder)
    {
        builder.ConfigureAuditableEntity();

        _ = builder.HasKey(static te => te.Id);

        _ = builder.Property(static te => te.Id)
            .ValueGeneratedOnAdd();

        _ = builder.Property(static te => te.Description)
            .HasMaxLength(500);
        _ = builder.Property(static te => te.LocationCity)
            .HasMaxLength(100);
        _ = builder.Property(static te => te.LocationState)
            .HasMaxLength(100);
        _ = builder.Property(static te => te.LocationCountry)
            .HasMaxLength(100);
        _ = builder.Property(static te => te.DelayReason)
            .HasMaxLength(500);


        _ = builder.HasIndex(static te => te.ParcelId);
        _ = builder.HasIndex(static te => te.Timestamp);
        _ = builder.HasIndex(static te => te.EventType);

        _ = builder.HasIndex(static te => new { te.ParcelId, te.Timestamp });
        _ = builder.HasIndex(static te => new { te.EventType, te.Timestamp });
    }
}
