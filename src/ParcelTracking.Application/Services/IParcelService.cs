using Microsoft.AspNetCore.JsonPatch;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public interface IParcelService
{
    Task<Result<ParcelDto>> GetByIdAsync(int id);
    Task<Result<ParcelTrackingDto>> GetByTrackingNumberAsync(string trackingNumber);
    Task<Result<ParcelDto>> RegisterAsync(RegisterParcelRequest request);


    Task<Result<ParcelDto>> UpdateStatusAsync(int id, JsonPatchDocument<Parcel> patchDoc);
    Task<Result<ParcelDto>> UpdateAddressAsync(int id, UpdateParcelRecipientAddressRequest newAddress);

    Task<CursorPagedResult<ParcelDto>> SearchParcelsAsync(ParcelSearchParams searchParams);

    Task<Result<ParcelResponse>> ReportException(
        int id,
        ExceptionReason reason
    );

    Task<Result<ParcelResponse>> RetryDelivery(
        int id,
        DateTimeOffset newEstimatedDeliveryDate
    );

    Task<Result<EstimatedDeliveryDto>> CalculateEstimatedDeliveryAsync(int parcelId);
    Task<Result<EstimatedDeliveryDto>> RecalculateEstimatedDeliveryAsync(int parcelId);
}
