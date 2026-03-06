using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Services;

public interface IDeliveryEstimationService
{
    DeliveryEstimateResult Calculate(DeliveryEstimateInput input);
    DeliveryEstimateResult Recalculate(DeliveryEstimateInput input, DateOnly fromDate);
}
