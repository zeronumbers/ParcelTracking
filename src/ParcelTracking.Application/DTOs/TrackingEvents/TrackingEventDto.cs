using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.TrackingEvents;

// same as entity but without auditable fields
public record TrackingEventDto
{
    public int Id { get; set; }
    public int ParcelId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public EventType EventType { get; set; }
    public required string Description { get; set; }
    public string? LocationCity { get; set; }
    public string? LocationState { get; set; }
    public string? LocationCountry { get; set; }
    public string? DelayReason { get; set; }
}
