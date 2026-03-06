using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Common;

namespace ParcelTracking.Application.Services;

public interface IDeliveryConfirmationService
{
    Task<Result<DeliveryConfirmationDto>> CreateAsync(string trackingNumber, CreateDeliveryConfirmationRequest request);
    Task<Result<DeliveryConfirmationDetailDto>> GetDetailByParcelIdAsync(string trackingNumber);
}

