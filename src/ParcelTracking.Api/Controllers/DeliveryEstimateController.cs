using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/parcels/{id:int}/delivery-estimate")]
[Tags("DeliveryEstimate")]
[Authorize]
public class DeliveryEstimateController(IParcelService parcelService) : AppControllerBase
{

    [HttpGet]
    public async Task<ActionResult<EstimatedDeliveryDto>> GetEstimate(int id)
    {
        var result = await parcelService.CalculateEstimatedDeliveryAsync(id);
        return FromResult(result);
    }

    [HttpPut("recalculate")]
    public async Task<ActionResult<EstimatedDeliveryDto>> Recalculate(int id)
    {
        var result = await parcelService.RecalculateEstimatedDeliveryAsync(id);
        return FromResult(result);
    }
}
