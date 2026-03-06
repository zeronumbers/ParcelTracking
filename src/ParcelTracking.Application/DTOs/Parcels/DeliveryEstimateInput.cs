using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public record DeliveryEstimateInput
{
    public required DateOnly StartDate { get; init; }
    public required ServiceType ServiceType { get; init; }
    public required string ShipperCountryCode { get; init; }
    public required Address RecipientAddress { get; init; }
    public bool IsTimeSensitive { get; init; }
    public ParcelStatus Status { get; init; } = ParcelStatus.LabelCreated;
}
