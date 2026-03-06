using System.ComponentModel.DataAnnotations;
using ParcelTracking.Domain.Enums;

public record CreateTrackingEventRequest
{
    [Required]
    public DateTimeOffset Timestamp { get; set; }
    [Required]
    public EventType EventType { get; set; }
    [Required]
    [MaxLength(500)]
    public required string Description { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string LocationCity { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string LocationState { get; set; } = string.Empty;
    [Required]
    [MaxLength(100)]
    public string LocationCountry { get; set; } = string.Empty;
    [MaxLength(500)]
    public string? DelayReason { get; set; }
}
