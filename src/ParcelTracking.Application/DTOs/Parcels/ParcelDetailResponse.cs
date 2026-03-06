using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public record ParcelDetailResponse
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public ParcelStatus Status { get; set; }
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public string Description { get; set; } = string.Empty;

    public AddressDto ShipperAddress { get; set; } = null!;
    public AddressDto RecipientAddress { get; set; } = null!;
    public List<ContentItemDto> ContentItems { get; set; } = new();

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int DaysInTransit { get; set; }
    public bool IsDelivered { get; set; }
}
