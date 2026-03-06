using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Services;

public class AddressService(
    IParcelTrackingDbContext db,
    ILogger<AddressService> logger) : IAddressService
{
    public async Task<PagedResult<AddressDto>> GetAllAsync(int page = 1, int pageSize = 50)
    {
        int totalCount = await db.Addresses.CountAsync();

        var addresses = await db.Addresses
            .OrderBy(a => a.City)
            .ThenBy(a => a.Street1)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<AddressDto>
        {
            Items = [.. addresses.Select(MapToDto)],
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<Result<AddressDto>> GetByIdAsync(int id)
    {
        var address = await db.Addresses
            .FirstOrDefaultAsync(a => a.Id == id);

        if (address == null)
            return new ServiceError(ErrorType.NotFound, "address_not_found", $"Address {id} was not found.");

        return MapToDto(address);
    }

    public async Task<Result<AddressDto>> CreateAsync(CreateAddressRequest request)
    {
        var address = new Address
        {
            Street1 = request.Street1,
            Street2 = request.Street2,
            City = request.City,
            State = request.State,
            PostalCode = request.PostalCode,
            CountryCode = request.CountryCode,
            IsResidential = request.IsResidential,
            ContactName = request.ContactName,
            CompanyName = request.CompanyName,
            Phone = request.Phone,
            Email = request.Email
        };

        try
        {
            _ = db.Addresses.Add(address);
            _ = await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while creating address for {ContactName}", request.ContactName);
            return new ServiceError(ErrorType.Infrastructure, "address_create_failed", "Failed to create address due to a database error.");
        }

        logger.LogInformation(
            "Created address {AddressId} for {ContactName} in {City}",
            address.Id, address.ContactName, address.City
        );

        return MapToDto(address);
    }

    public async Task<Result<AddressDto>> UpdateAsync(int id, UpdateAddressRequest request)
    {
        var address = await db.Addresses
            .FirstOrDefaultAsync(a => a.Id == id);

        if (address == null)
            return new ServiceError(ErrorType.NotFound, "address_not_found", $"Address {id} was not found.");

        address.Street1 = request.Street1;
        address.Street2 = request.Street2;
        address.City = request.City;
        address.State = request.State;
        address.PostalCode = request.PostalCode;
        address.CountryCode = request.CountryCode;
        address.IsResidential = request.IsResidential;
        address.ContactName = request.ContactName;
        address.CompanyName = request.CompanyName;
        address.Phone = request.Phone;
        address.Email = request.Email;

        try
        {
            _ = await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogError(ex, "Concurrency conflict while updating address {AddressId}", id);
            return new ServiceError(ErrorType.Conflict, "address_update_conflict", "Address was modified by another user. Please retry.");
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while updating address {AddressId}", id);
            return new ServiceError(ErrorType.Infrastructure, "address_update_failed", "Failed to update address due to a database error.");
        }

        logger.LogInformation("Updated address {AddressId}", address.Id);

        return MapToDto(address);
    }

    public async Task<Result<Deleted>> DeleteAsync(int id)
    {
        var address = await db.Addresses
            .FirstOrDefaultAsync(a => a.Id == id);

        if (address == null)
            return new ServiceError(ErrorType.NotFound, "address_not_found", $"Address {id} was not found.");

        int parcelCount = await db.Parcels
            .CountAsync(p => p.ShipperAddressId == id || p.RecipientAddressId == id);

        if (parcelCount > 0)
            return new ServiceError(ErrorType.Conflict, "address_in_use", $"Cannot delete address. It is referenced by {parcelCount} parcel(s).");

        try
        {
            address.MarkAsDeleted();
            _ = await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while deleting address {AddressId}", id);
            return new ServiceError(ErrorType.Infrastructure, "address_delete_failed", "Failed to delete address due to a database error.");
        }

        logger.LogInformation("Deleted address {AddressId}", id);

        return new Deleted();
    }

    static AddressDto MapToDto(Address address) => new()
    {
        Id = address.Id,
        Street1 = address.Street1,
        Street2 = address.Street2,
        City = address.City,
        State = address.State,
        PostalCode = address.PostalCode,
        CountryCode = address.CountryCode,
        IsResidential = address.IsResidential,
        ContactName = address.ContactName,
        CompanyName = address.CompanyName,
        Phone = address.Phone,
        Email = address.Email
    };
}
