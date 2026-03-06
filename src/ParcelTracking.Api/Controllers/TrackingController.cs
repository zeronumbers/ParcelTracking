using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Tracking")]
public class TrackingController(IParcelService parcelService) : AppControllerBase
{

    [HttpGet("{trackingNumber}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TrackingResponse>> GetByTrackingNumber(string trackingNumber)
    {
        var result = await parcelService.GetByTrackingNumberAsync(trackingNumber);
        return FromResult<ParcelTrackingDto, TrackingResponse>(
            result,
            value => Ok(MapToTrackingResponse(value))
        );
    }

    static TrackingResponse MapToTrackingResponse(ParcelTrackingDto dto) => new()
    {
        TrackingNumber = dto.TrackingNumber,
        Status = dto.Status,
        RecipientCity = dto.RecipientCity,
        RecipientState = dto.RecipientState,
        RecipientCountry = dto.RecipientCountry,
        Weight = dto.Weight,
        WeightUnit = dto.WeightUnit,
        // FIXME: it can be in transit many times, which one matters? first or last?
        // I guess last is better for user.
        ShippedAt = dto.TrackingEvents
        .Where(static t => t.EventType == EventType.InTransit)
        .MaxBy(static t => t.Timestamp)
        ?.Timestamp,
        DeliveredAt = dto.DeliveredAt?.DateTime,
        DaysInTransit = CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
        IsDelivered = dto.Status == ParcelStatus.Delivered
    };

    static int CalculateDaysInTransit(DateTimeOffset createdAt, DateTimeOffset? deliveredAt)
    {
        var endDate = deliveredAt ?? DateTimeOffset.UtcNow;
        return (int)(endDate - createdAt).TotalDays;
    }
}
