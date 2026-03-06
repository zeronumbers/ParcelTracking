using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Common;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Data;

public class ParcelTrackingDbContext(DbContextOptions<ParcelTrackingDbContext> options) : DbContext(options), IParcelTrackingDbContext
{
    public DbSet<Parcel> Parcels => Set<Parcel>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<TrackingEvent> TrackingEvents => Set<TrackingEvent>();
    public DbSet<ParcelContentItem> ParcelContentItems => Set<ParcelContentItem>();
    public DbSet<DeliveryConfirmation> DeliveryConfirmations => Set<DeliveryConfirmation>();
    public DbSet<ParcelWatcher> ParcelWatchers => Set<ParcelWatcher>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ParcelTrackingDbContext).Assembly);

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Automatically set UpdatedAt for modified entities
        var entries = ChangeTracker.Entries<AuditableEntity>()
            .Where(static e => e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            entry.Entity.MarkAsUpdated();
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}

