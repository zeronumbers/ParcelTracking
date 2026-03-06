using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public record DeliveryEstimateResult
{
    public DateTimeOffset EarliestDelivery { get; init; }
    public DateTimeOffset LatestDelivery { get; init; }
    // Note that C# has TimeZoneInfo, but string is better here because its easier to store in db and its what consumers will use.
    public required string TimeZoneId { get; init; }
    public DeliveryConfidenceLevel Confidence { get; init; }
    public bool IsTimeSensitive { get; init; }
}
