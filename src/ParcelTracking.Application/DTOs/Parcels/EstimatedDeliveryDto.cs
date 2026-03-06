namespace ParcelTracking.Application.DTOs.Parcels;

public record EstimatedDeliveryDto
{
    public DateTimeOffset EarliestDelivery { get; init; }
    public DateTimeOffset LatestDelivery { get; init; }
    // Note that C# has TimeZoneInfo, but string is better here because its easier to store in db and its what consumers will use.
    public string TimeZoneId { get; init; } = string.Empty;
    public string Confidence { get; init; } = string.Empty;
    public string ServiceType { get; init; } = string.Empty;
    public bool IsInternational { get; init; }
    public bool IsTimeSensitive { get; init; }
}
