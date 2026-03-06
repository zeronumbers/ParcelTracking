using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Parcels")]
[Authorize]
public class ParcelsController(
    IParcelService parcelService,
    IDeliveryConfirmationService deliveryConfirmationService

) : AppControllerBase
{

    [HttpPost("{id}/exception")]
    public async Task<ActionResult<ParcelResponse>> ReportException(
        int id,
        ReportExceptionRequest request
    )
    {
        var result = await parcelService.ReportException(id, request.Reason);
        return FromResult(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ParcelDetailResponse>> GetById(int id)
    {
        var result = await parcelService.GetByIdAsync(id);
        return result.Match<ActionResult<ParcelDetailResponse>>(
            onSuccess: response => Ok(
                MapToDetailResponse(response)),
            onFailure: error => ToProblemResult(error)
        );
    }

    [HttpPost]
    [ProducesResponseType(typeof(ParcelDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParcelDto>> Register(RegisterParcelRequest request)
    {
        var result = await parcelService.RegisterAsync(request);
        return result.Match<ActionResult<ParcelDto>>(
            onSuccess: response => CreatedAtAction(
                nameof(GetById),
                new { id = response.Id },
                response),
            onFailure: error => ToProblemResult(error)
        );
    }

    [HttpGet]
    [ResponseCache(Duration = 30, VaryByQueryKeys = ["*"])]
    public async Task<ActionResult<CursorPagedResult<ParcelDto>>> SearchParcels(
        [FromQuery] ParcelSearchParams searchParams)
    {
        var result = await parcelService.SearchParcelsAsync(searchParams);
        return Ok(result);
    }

    [HttpPost("{id}/retry")]
    public async Task<ActionResult<ParcelResponse>> RetryDelivery(
        int id,
        RetryDeliveryRequest request)
    {
        var result = await parcelService.RetryDelivery(id, request.NewEstimatedDeliveryDate);
        return FromResult(result);
    }


    [HttpPost("api/parcels/{trackingNumber}/delivery-confirmation")]
    public async Task<ActionResult<DeliveryConfirmationDto>> CreateDeliveryConfirmation(
        string trackingNumber,
        [FromBody] CreateDeliveryConfirmationRequest request)
    {
        var result = await deliveryConfirmationService.CreateAsync(trackingNumber, request);
        return result.Match<ActionResult<DeliveryConfirmationDto>>(
                    onSuccess: response => CreatedAtAction(
                        nameof(GetDeliveryConfirmation),
                        new { trackingNumber },
                        response
                    ),
                    onFailure: error => ToProblemResult(error)
        );
    }

    [HttpGet("{trackingNumber}/delivery-confirmation")]
    public async Task<ActionResult<DeliveryConfirmationDetailDto>> GetDeliveryConfirmation(string trackingNumber)
    {
        var confirmation = await deliveryConfirmationService.GetDetailByParcelIdAsync(trackingNumber);
        return FromResult(confirmation);
    }

    static ParcelDetailResponse MapToDetailResponse(ParcelDto dto) => new()
    {
        Id = dto.Id,
        TrackingNumber = dto.TrackingNumber,
        Status = dto.Status,
        Weight = dto.Weight,
        WeightUnit = dto.WeightUnit,
        Description = dto.Description ?? string.Empty,
        ShipperAddress = dto.ShipperAddress,
        RecipientAddress = dto.RecipientAddress,
        ContentItems = dto.ContentItems,
        CreatedAt = dto.CreatedAt.DateTime,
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
