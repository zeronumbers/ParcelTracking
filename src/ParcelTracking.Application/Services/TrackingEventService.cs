using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services.Helpers;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class TrackingEventService(
    IParcelTrackingDbContext context,
    ILogger<TrackingEventService> logger) : ITrackingEventService
{
    public async Task<Result<TrackingEventDto>> CreateAsync(int parcelId, CreateTrackingEventRequest request)
    {
        var parcel = await context.Parcels
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            return new ServiceError(ErrorType.NotFound, "parcel_not_found", $"Parcel with ID {parcelId} was not found.");

        var latestEvent = await context.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefaultAsync();

        // out-of-order timestamps are a client error, not a server error
        if (latestEvent is not null && request.Timestamp < latestEvent.Timestamp)
        {
            return new ServiceError(
                ErrorType.Validation,
                "invalid_event_timestamp",
                $"Event timestamp {request.Timestamp:O} is earlier than the most recent event at {latestEvent.Timestamp:O}. Events must be in chronological order.");
        }

        // We must check if parcel status can be transitioned to the new status
        // For that we first find new status
        var newParcelStatus = request.EventType switch
        {
            EventType.PickedUp => ParcelStatus.PickedUp,
            EventType.DepartedFacility => ParcelStatus.InTransit,
            EventType.ArrivedAtFacility => ParcelStatus.InTransit,
            EventType.InTransit => ParcelStatus.InTransit,
            EventType.OutForDelivery => ParcelStatus.OutForDelivery,
            EventType.DeliveryAttempted => ParcelStatus.OutForDelivery,
            EventType.Delivered => ParcelStatus.Delivered,
            EventType.Exception => ParcelStatus.Exception,
            EventType.Returned => ParcelStatus.Returned,
            _ => parcel.Status
        };
        // Check if we can transition
        if (!ParcelStatusRules.CanTransition(parcel.Status, newParcelStatus))
        {
            return new ServiceError(
                ErrorType.Validation,
                "wrong_parcel_status",
                $"Cannot change parcel status. Parcel status is '{parcel.Status}'. " +
                $"Parcel must be in status: {string.Join(", ", ParcelStatusRules.GetAllowedTransitions(parcel.Status))}"
            );
        }

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcelId,
            Timestamp = request.Timestamp,
            EventType = request.EventType,
            Description = request.Description,
            LocationCity = request.LocationCity,
            LocationState = request.LocationState,
            LocationCountry = request.LocationCountry,
            DelayReason = request.DelayReason
        };

        _ = context.TrackingEvents.Add(trackingEvent);

        parcel.Status = newParcelStatus;

        try
        {
            _ = await context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while creating tracking event for parcel {ParcelId}", parcelId);
            return new ServiceError(ErrorType.Infrastructure, "tracking_event_create_failed", "Failed to create tracking event due to a database error.");
        }

        return new TrackingEventDto
        {
            Id = trackingEvent.Id,
            ParcelId = trackingEvent.ParcelId,
            Timestamp = trackingEvent.Timestamp,
            EventType = trackingEvent.EventType,
            Description = trackingEvent.Description,
            LocationCity = trackingEvent.LocationCity,
            LocationState = trackingEvent.LocationState,
            LocationCountry = trackingEvent.LocationCountry,
            DelayReason = trackingEvent.DelayReason
        };
    }

    public async Task<Result<IEnumerable<TrackingEventDto>>> GetByParcelIdAsync(
        int parcelId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null)
    {
        bool parcelExists = await context.Parcels
            .AnyAsync(p => p.Id == parcelId);

        if (!parcelExists)
            return new ServiceError(ErrorType.NotFound, "parcel_not_found", $"Parcel with ID {parcelId} was not found.");

        // invalid date range is a client error
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            return new ServiceError(ErrorType.Validation, "invalid_date_range", "'from' date must be earlier than or equal to 'to' date.");

        var query = context.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(e => e.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.Timestamp <= to.Value);

        return await query
            .OrderBy(e => e.Timestamp)
            .Select(e => new TrackingEventDto
            {
                Id = e.Id,
                ParcelId = e.ParcelId,
                Timestamp = e.Timestamp,
                EventType = e.EventType,
                Description = e.Description,
                LocationCity = e.LocationCity,
                LocationState = e.LocationState,
                LocationCountry = e.LocationCountry,
                DelayReason = e.DelayReason
            })
            .ToListAsync();
    }
}
