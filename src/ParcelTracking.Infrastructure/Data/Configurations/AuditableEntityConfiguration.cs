using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data.Configurations;

public static class AuditableEntityConfiguration
{
    public static void ConfigureAuditableEntity<T>(this EntityTypeBuilder<T> builder)
        where T : AuditableEntity
    {
        _ = builder.Property(static e => e.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("NOW()"); // PostgreSQL function for current timestamp

        _ = builder.Property(static e => e.UpdatedAt)
            .IsRequired(false);

        _ = builder.Property(static e => e.DeletedAt)
            .IsRequired(false);

        _ = builder.Property(static e => e.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        // Global query filter for soft delete
        _ = builder.HasQueryFilter(static e => !e.IsDeleted);

        // Index for soft delete queries
        _ = builder.HasIndex(static e => e.IsDeleted);
    }
}
