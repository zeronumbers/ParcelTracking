using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public class ParcelWatcherConfiguration : IEntityTypeConfiguration<ParcelWatcher>
{
    public void Configure(EntityTypeBuilder<ParcelWatcher> builder)
    {
        builder.ConfigureAuditableEntity();

        _ = builder.HasKey(static w => w.Id);

        _ = builder.Property(static w => w.Id)
            .ValueGeneratedOnAdd();
        _ = builder.Property(static w => w.Email)
            .HasMaxLength(254);

        _ = builder.Property(static w => w.Name)
            .HasMaxLength(150);

        _ = builder.HasIndex(static w => w.Email);
    }
}
