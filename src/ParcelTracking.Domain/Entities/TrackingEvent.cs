using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Entities;

public class TrackingEvent : AuditableEntity
{
    public int Id { get; set; }
    public int ParcelId { get; set; }
    public Parcel Parcel { get; set; } = null!;
    public DateTimeOffset Timestamp { get; set; }
    public EventType EventType { get; set; }
    public required string Description { get; set; } = string.Empty;
    public string? LocationCity { get; set; }
    public string? LocationState { get; set; }
    public string? LocationCountry { get; set; }
    public string? DelayReason { get; set; }
}
