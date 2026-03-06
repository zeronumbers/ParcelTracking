using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services.Helpers;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class DeliveryConfirmationService(IParcelTrackingDbContext db) : IDeliveryConfirmationService
{
    public async Task<Result<DeliveryConfirmationDto>> CreateAsync(
        string trackingNumber,
        CreateDeliveryConfirmationRequest request
    )
    {
        var parcel = await db.Parcels
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with trackingNumber '{trackingNumber}' was not found."
            );
        }

        if (!ParcelStatusRules.CanTransition(parcel.Status, ParcelStatus.Delivered))
        {
            return new ServiceError(
                ErrorType.Validation,
                "wrong_parcel_status",
                $"Cannot confirm delivery. Parcel status is '{parcel.Status}'. " +
                $"Parcel must be in status: {string.Join(", ", ParcelStatusRules.GetAllowedTransitions(parcel.Status))}"
            );
        }

        bool existingConfirmation = await db.DeliveryConfirmations
            .AnyAsync(dc => dc.ParcelId == parcel.Id);

        if (existingConfirmation)
        {
            return new ServiceError(
                ErrorType.Conflict,
                "parcel_already_has_delivery_confirmation",
                "Delivery confirmation already exists for this parcel."
            );
        }

        var confirmation = new DeliveryConfirmation
        {
            ParcelId = parcel.Id,
            ReceivedBy = request.ReceivedBy,
            DeliveryLocation = request.DeliveryLocation,
            SignatureImage = request.SignatureImage,
            DeliveredAt = request.DeliveredAt,
        };

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.Delivered,
            Timestamp = request.DeliveredAt,
            Description = $"Delivered to {request.ReceivedBy} at {request.DeliveryLocation}",
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode,
        };

        _ = db.DeliveryConfirmations.Add(confirmation);
        _ = db.TrackingEvents.Add(trackingEvent);

        parcel.Status = ParcelStatus.Delivered;
        parcel.ActualDeliveryDate = request.DeliveredAt;

        _ = await db.SaveChangesAsync();

        return new DeliveryConfirmationDto
        {
            Id = confirmation.Id,
            TrackingNumber = parcel.TrackingNumber,
            ReceivedBy = confirmation.ReceivedBy,
            DeliveryLocation = confirmation.DeliveryLocation,
            HasSignature = confirmation.SignatureImage is not null,
            DeliveredAt = confirmation.DeliveredAt,
            CreatedAt = confirmation.CreatedAt
        };
    }

    public async Task<Result<DeliveryConfirmationDetailDto>> GetDetailByParcelIdAsync(string trackingNumber)
    {
        var parcel = await db.Parcels
            .Include(p => p.DeliveryConfirmation)
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel?.DeliveryConfirmation is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with trackingNumber '{trackingNumber}' was not found."
            );
        }

        var confirmation = parcel.DeliveryConfirmation;

        bool isOnTime = parcel.EstimatedDeliveryDate.HasValue &&
            confirmation.DeliveredAt.Date <= parcel.EstimatedDeliveryDate.Value.Date;

        return new DeliveryConfirmationDetailDto
        {
            Id = confirmation.Id,
            TrackingNumber = parcel.TrackingNumber,
            ReceivedBy = confirmation.ReceivedBy,
            DeliveryLocation = confirmation.DeliveryLocation,
            SignatureImage = confirmation.SignatureImage,
            DeliveredAt = confirmation.DeliveredAt,
            EstimatedDeliveryDate = parcel.EstimatedDeliveryDate,
            IsOnTime = isOnTime,
            CreatedAt = confirmation.CreatedAt
        };
    }
}
