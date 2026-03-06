using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Analytics;

public record ServiceBreakdownDto
{
    public ServiceType ServiceType { get; set; }
    public int Count { get; set; }
    public double AverageDeliveryTimeHours { get; set; }
}
