using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/parcels/{id:int}/events")]
[Tags("TrackingEvents")]
[Authorize]
public class TrackingEventsController(ITrackingEventService trackingEventService) : AppControllerBase
{
    [HttpPost]
    public async Task<ActionResult<TrackingEventDto>> Create(
        int id,
        CreateTrackingEventRequest request)
    {
        var result = await trackingEventService.CreateAsync(id, request);
        return result.Match<ActionResult<TrackingEventDto>>(
            onSuccess: response => CreatedAtAction(
                nameof(GetEventHistory),
                new { id },
                response),
            onFailure: error => ToProblemResult(error)
        );
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TrackingEventDto>>> GetEventHistory(
        int id,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to) =>
        FromResult(await trackingEventService.GetByParcelIdAsync(id, from, to));
}
