using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Analytics")]
[Authorize]
public class AnalyticsController(IAnalyticsService analytics) : ControllerBase
{
    [HttpGet("parcel-count-by-status")]
    [ResponseCache(Duration = 60)]
    public async Task<ActionResult<List<ParcelCountByStatusDto>>> GetParcelCountByStatus()
    {
        var result = await analytics.GetParcelCountByStatusAsync();
        return Ok(result);
    }

    [HttpGet("delivery-performance")]
    [ResponseCache(Duration = 300, VaryByQueryKeys = new[] { "from", "to" })]
    public async Task<ActionResult<DeliveryPerformanceDto>> GetDeliveryPerformance(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to)
    {
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

        var result = await analytics.GetDeliveryPerformanceAsync(fromDate, toDate);
        return Ok(result);
    }

    [HttpGet("service-breakdown")]
    [ResponseCache(Duration = 600)]
    public async Task<ActionResult<List<ServiceBreakdownDto>>> GetServiceBreakdown()
    {
        var result = await analytics.GetServiceBreakdownAsync();
        return Ok(result);
    }

    [HttpGet("exception-reasons")]
    [ResponseCache(Duration = 600)]
    public async Task<ActionResult<List<ExceptionReasonDto>>> GetExceptionReasons()
    {
        var result = await analytics.GetExceptionReasonsAsync();
        return Ok(result);
    }
}
