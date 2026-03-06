using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Addresses")]
[Authorize]
public class AddressesController(IAddressService addressService) : AppControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AddressDto>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var result = await addressService.GetAllAsync(page, pageSize);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AddressDto>> GetById(int id) =>
        FromResult(await addressService.GetByIdAsync(id));

    [HttpPost]
    [ProducesResponseType(typeof(AddressDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AddressDto>> Create(CreateAddressRequest request)
    {
        var result = await addressService.CreateAsync(request);
        return result.Match<ActionResult<AddressDto>>(
            onSuccess: address => CreatedAtAction(nameof(GetById), new { id = address.Id }, address),
            onFailure: error => ToProblemResult(error)
        );
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<AddressDto>> Update(int id, UpdateAddressRequest request) =>
        FromResult(await addressService.UpdateAsync(id, request));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await addressService.DeleteAsync(id);
        return result.Match(
            onSuccess: _ => (IActionResult)NoContent(),
            onFailure: ToProblemResult
        );
    }
}
