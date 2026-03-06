using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Domain.Common;

namespace ParcelTracking.Application.Services;

public interface IAddressService
{
    Task<PagedResult<AddressDto>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<Result<AddressDto>> GetByIdAsync(int id);
    Task<Result<AddressDto>> CreateAsync(CreateAddressRequest request);
    Task<Result<AddressDto>> UpdateAsync(int id, UpdateAddressRequest request);
    Task<Result<Deleted>> DeleteAsync(int id);
}
