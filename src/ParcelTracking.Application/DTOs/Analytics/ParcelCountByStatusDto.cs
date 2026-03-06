using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Analytics;

public record ParcelCountByStatusDto
{
    public ParcelStatus Status { get; set; }
    public int Count { get; set; }
}
