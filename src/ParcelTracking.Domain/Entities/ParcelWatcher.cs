namespace ParcelTracking.Domain.Entities;

// likely unused, except parcel class.
public class ParcelWatcher : AuditableEntity
{
    public int Id { get; set; }

    public required string Email { get; set; } = string.Empty;

    public string? Name { get; set; }

    //   public DateTimeOffset CreatedAt { get; set; }

    // Many-to-many navigation
    public ICollection<Parcel> Parcels { get; set; } = new List<Parcel>();
}
