using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services.Helpers;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public partial class ParcelService(
    IParcelTrackingDbContext db,
    IDeliveryEstimationService estimationService,
    ITimeZoneResolver timeZoneResolver,
    ILogger<ParcelService> logger
) : IParcelService
{
    static readonly Regex HsCodeRegex = new(@"^\d{4}\.\d{2}$");

    public async Task<Result<ParcelDto>> GetByIdAsync(int id)
    {
        var parcel = await db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{id}' was not found."
            );
        }
        return MapToParcelDto(parcel);
    }

    public async Task<Result<ParcelTrackingDto>> GetByTrackingNumberAsync(string trackingNumber)
    {
        var parcel = await db.Parcels
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .Include(p => p.TrackingEvents)
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with tracking number '{trackingNumber}' was not found.",
                new Dictionary<string, object?>
                {
                    ["trackingNumber"] = trackingNumber
                }
            );
        }

        return MapToTrackingDto(parcel);
    }

    public async Task<Result<ParcelDto>> RegisterAsync(RegisterParcelRequest request)
    {
        var shipperAddress = await db.Addresses
            .FirstOrDefaultAsync(a => a.Id == request.ShipperAddressId);
        if (shipperAddress is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "shipper_address_not_found",
                $"Shipper address {request.ShipperAddressId} was not found."
            );
        }

        var recipientAddress = await db.Addresses
            .FirstOrDefaultAsync(a => a.Id == request.RecipientAddressId);
        if (recipientAddress is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "recipient_address_not_found",
                $"Recipient address {request.RecipientAddressId} was not found."
            );
        }

        if (request.ContentItems is null || request.ContentItems.Count == 0)
        {
            return new ServiceError(
                ErrorType.Validation,
                "content_items_required",
                "At least one content item must be declared for customs compliance."
            );
        }

        foreach (var item in request.ContentItems)
        {
            if (!HsCodeRegex.IsMatch(item.HsCode))
            {
                return new ServiceError(
                    ErrorType.Validation,
                    "invalid_hs_code",
                    $"HS code '{item.HsCode}' does not match the required format XXXX.XX."
                );
            }

            if (item.Quantity <= 0)
            {
                return new ServiceError(
                    ErrorType.Validation,
                    "invalid_quantity",
                    $"Content item '{item.Description}' must have a quantity greater than zero."
                );
            }

            if (item.CountryOfOrigin.Length != 2)
            {
                return new ServiceError(
                    ErrorType.Validation,
                    "invalid_country_of_origin",
                    $"Country of origin '{item.CountryOfOrigin}' must be a 2-letter ISO 3166-1 alpha-2 code."
                );
            }
        }

        string trackingNumber = TrackingNumberGenerator.Generate();
        var now = DateTime.UtcNow;

        var parcel = new Parcel
        {
            TrackingNumber = trackingNumber,
            ShipperAddressId = request.ShipperAddressId,
            RecipientAddressId = request.RecipientAddressId,
            ServiceType = request.ServiceType,
            Status = ParcelStatus.LabelCreated,
            Description = request.Description,
            Weight = request.Weight.Value,
            WeightUnit = request.Weight.Unit,
            Length = request.Dimensions.Length,
            Width = request.Dimensions.Width,
            Height = request.Dimensions.Height,
            DimensionUnit = request.Dimensions.Unit,
            DeclaredValue = request.DeclaredValue.Amount,
            Currency = request.DeclaredValue.Currency,
            EstimatedDeliveryDate = estimationService.Calculate(
                new DeliveryEstimateInput()
                {
                    StartDate = DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date),
                    ServiceType = request.ServiceType,
                    ShipperCountryCode = shipperAddress.CountryCode,
                    RecipientAddress = recipientAddress,
                    IsTimeSensitive = request.IsTimeSensitive,
                }
            ).LatestDelivery,
            TimeZoneId = timeZoneResolver.GetIanaTimeZone(recipientAddress),
            IsTimeSensitive = request.IsTimeSensitive,
            ContentItems = [.. request.ContentItems.Select(ci => new ParcelContentItem
            {
                HsCode = ci.HsCode,
                Description = ci.Description,
                Quantity = ci.Quantity,
                UnitValue = ci.UnitValue,
                Currency = ci.Currency,
                Weight = ci.Weight,
                WeightUnit = ci.WeightUnit,
                CountryOfOrigin = ci.CountryOfOrigin
            })]
        };

        var trackingEvent = new TrackingEvent
        {
            EventType = EventType.LabelCreated,
            Description = "Label created, shipment information sent to carrier",
            Timestamp = now,
        };

        parcel.TrackingEvents = [trackingEvent];

        try
        {
            _ = db.Parcels.Add(parcel);
            _ = await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while registering parcel with tracking number {TrackingNumber}", trackingNumber);
            return new ServiceError(
                ErrorType.Infrastructure,
                "parcel_register_failed",
                "Failed to register parcel due to a database error."
            );
        }

        logger.LogInformation(
            "Registered parcel {TrackingNumber} with ID {ParcelId}",
            parcel.TrackingNumber, parcel.Id);

        var saved = await db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstAsync(p => p.Id == parcel.Id);
        return MapToParcelDto(saved);
    }


    public async Task<Result<ParcelDto>> UpdateAddressAsync(int id, UpdateParcelRecipientAddressRequest newAddress)
    {
        var parcel = await db.Parcels
             .Include(p => p.ShipperAddress)
             .Include(p => p.RecipientAddress)
             .Include(p => p.ContentItems)
             .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{id}' was not found."
            );
        }

        // Business rule: terminal states cannot be modified
        if (ParcelStatusRules.IsTerminal(parcel.Status))
        {
            return new ServiceError(
                ErrorType.UnprocessableEntity,
                "parcel_in_terminal_state",
                $"Parcel {id} is in terminal state '{parcel.Status}' and cannot be modified"
            );
        }

        parcel.RecipientAddress = new()
        {
            Id = newAddress.Id,
            Street1 = newAddress.Street1,
            Street2 = newAddress.Street2,
            City = newAddress.City,
            State = newAddress.State,
            PostalCode = newAddress.PostalCode,
            CountryCode = newAddress.CountryCode,
            IsResidential = newAddress.IsResidential,
            ContactName = newAddress.ContactName,
            CompanyName = newAddress.CompanyName,
            Phone = newAddress.Phone,
            Email = newAddress.Email,
        };

        _ = await db.SaveChangesAsync();

        return MapToParcelDto(parcel);
    }

    public async Task<Result<ParcelDto>> PatchParcelAsync(
        int id, JsonPatchDocument<Parcel> patchDoc)
    {
        var parcel = await db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{id}' was not found"
            );
        }

        if (ParcelStatusRules.IsTerminal(parcel.Status))
        {
            return new ServiceError(
                ErrorType.UnprocessableEntity,
                "parcel_in_terminal_state",
                $"Parcel {id} is in terminal state '{parcel.Status}' and cannot be modified"
            );
        }

        var snapshot = new { parcel.Id, parcel.TrackingNumber };
        var originalStatus = parcel.Status;
        patchDoc.ApplyTo(parcel);
        parcel.Id = snapshot.Id;
        parcel.TrackingNumber = snapshot.TrackingNumber;

        if (parcel.Status != originalStatus)
        {
            if (!ParcelStatusRules.CanTransition(originalStatus, parcel.Status))
            {
                return new ServiceError(
                    ErrorType.UnprocessableEntity,
                    "invalid_status_transition",
                    $"Cannot transition from '{originalStatus}' to '{parcel.Status}'"
                );
            }

            // Record the status change as a tracking event
            TrackingEvent trackingEvent = new()
            {
                ParcelId = parcel.Id,
                Timestamp = DateTimeOffset.UtcNow,
                EventType = parcel.Status switch
                {
                    ParcelStatus.LabelCreated => EventType.LabelCreated,
                    ParcelStatus.PickedUp => EventType.PickedUp,
                    ParcelStatus.InTransit => EventType.InTransit,
                    ParcelStatus.OutForDelivery => EventType.OutForDelivery,
                    ParcelStatus.Delivered => EventType.Delivered,
                    ParcelStatus.Exception => EventType.Exception,
                    ParcelStatus.Returned => EventType.Returned
                },
                Description = $"Status changed from {originalStatus} to {parcel.Status}",
                LocationCity = "",
                LocationState = "",
                LocationCountry = "",
                DelayReason = "",
            };
            _ = db.TrackingEvents.Add(trackingEvent);
        }

        _ = await db.SaveChangesAsync();

        return MapToParcelDto(parcel);
    }

    static readonly ParcelStatus[] ExceptionEligibleStatuses =
    [
        ParcelStatus.InTransit,
        ParcelStatus.OutForDelivery
    ];
    public async Task<Result<ParcelResponse>> ReportException(
        int id,
        ExceptionReason reason
    )
    {
        var parcel = await db.Parcels.FindAsync(id);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{id}' was not found"
            );
        }

        if (!ExceptionEligibleStatuses.Contains(parcel.Status))
        {
            return new ServiceError(
                ErrorType.Validation,
                "wrong_parcel_status",
                $"Cannot report exception for parcel in {parcel.Status} status"
            );
        }

        parcel.Status = ParcelStatus.Exception;
        parcel.DeliveryAttempts++;

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.DeliveryAttempted,
            Description = $"Delivery exception: {reason}",
            DelayReason = reason.ToString(),
            Timestamp = DateTime.UtcNow,
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode
        };

        _ = db.TrackingEvents.Add(trackingEvent);
        _ = await db.SaveChangesAsync();

        return MapToResponse(parcel);
    }

    const int MaxDeliveryAttempts = 3;
    public async Task<Result<ParcelResponse>> RetryDelivery(
        int id,
        DateTimeOffset newEstimatedDeliveryDate
    )
    {

        var parcel = await db.Parcels
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{id}' was not found"
            );
        }

        if (parcel.Status != ParcelStatus.Exception)
        {
            return new ServiceError(
                ErrorType.Validation,
                "wrong_parcel_status",
                $"Cannot retry delivery for parcel in {parcel.Status} status. " +
                "Only parcels in Exception status can be retried."
            );
        }

        if (parcel.DeliveryAttempts >= MaxDeliveryAttempts)
        {
            parcel.Status = ParcelStatus.Returned;

            var returnEvent = new TrackingEvent
            {
                ParcelId = parcel.Id,
                EventType = EventType.Returned,
                Description = $"Parcel returned to sender after {MaxDeliveryAttempts} " +
                              "failed delivery attempts",
                Timestamp = DateTime.UtcNow
            };

            _ = db.TrackingEvents.Add(returnEvent);
            _ = await db.SaveChangesAsync();

            return new ServiceError(
               ErrorType.Validation,
               "max_retry_attempts_reached",
               $"Maximum delivery attempts ({MaxDeliveryAttempts}) reached. " +
               "Parcel has been returned to sender."
           );
        }

        parcel.Status = ParcelStatus.InTransit;
        parcel.EstimatedDeliveryDate = newEstimatedDeliveryDate;

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.InTransit,
            Description = $"Redelivery scheduled. New estimated delivery: " +
                          $"{newEstimatedDeliveryDate:yyyy-MM-dd}",
            Timestamp = DateTime.UtcNow,
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode
        };

        _ = db.TrackingEvents.Add(trackingEvent);
        _ = await db.SaveChangesAsync();
        return MapToResponse(parcel);
    }

    public async Task<Result<EstimatedDeliveryDto>> CalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{parcelId}' was not found"
            );
        }

        var estimate = estimationService.Calculate(
            new DeliveryEstimateInput()
            {
                StartDate = DateOnly.FromDateTime(parcel.CreatedAt.Date),
                ServiceType = parcel.ServiceType,
                ShipperCountryCode = parcel.ShipperAddress.CountryCode,
                RecipientAddress = parcel.RecipientAddress,
                IsTimeSensitive = parcel.IsTimeSensitive,
            }
        );

        bool isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            TimeZoneId = estimate.TimeZoneId,
            Confidence = estimate.Confidence.ToString(),
            ServiceType = parcel.ServiceType.ToString(),
            IsInternational = isInternational,
            IsTimeSensitive = estimate.IsTimeSensitive
        };
    }

    public async Task<Result<EstimatedDeliveryDto>> RecalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.TrackingEvents.OrderByDescending(e => e.Timestamp))
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
        {
            return new ServiceError(
                ErrorType.NotFound,
                "parcel_not_found",
                $"Parcel with ID '{parcelId}' was not found"
            );
        }

        var latestEvent = parcel.TrackingEvents.FirstOrDefault();
        var fromDate = latestEvent is not null
            ? DateOnly.FromDateTime(latestEvent.Timestamp.Date)
            : DateOnly.FromDateTime(DateTime.UtcNow);

        var estimate = estimationService.Recalculate(
            new DeliveryEstimateInput()
            {
                StartDate = DateOnly.FromDateTime(parcel.CreatedAt.Date),
                ServiceType = parcel.ServiceType,
                ShipperCountryCode = parcel.ShipperAddress.CountryCode,
                RecipientAddress = parcel.RecipientAddress,
                IsTimeSensitive = parcel.IsTimeSensitive,
            }, fromDate);

        parcel.EstimatedDeliveryDate = estimate.LatestDelivery;

        _ = await db.SaveChangesAsync();

        bool isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            TimeZoneId = estimate.TimeZoneId,
            Confidence = estimate.Confidence.ToString(),
            ServiceType = parcel.ServiceType.ToString(),
            IsInternational = isInternational,
            IsTimeSensitive = estimate.IsTimeSensitive
        };
    }

    public async Task<CursorPagedResult<ParcelDto>> SearchParcelsAsync(
         ParcelSearchParams searchParams
    )
    {
        searchParams.PageSize = Math.Clamp(
            searchParams.PageSize,
            1,
            100
        );

        // Build base query
        IQueryable<Parcel> query = db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress);

        // Apply dynamic filters
        query = ApplyFilters(query, searchParams);

        // Get total count (before pagination)
        var totalCount = await query.CountAsync();

        // Apply sorting
        query = ApplySorting(query, searchParams);

        // Apply cursor
        query = ApplyCursor(query, searchParams);

        // Fetch one extra to detect next page
        var parcels = await query
            .Take(searchParams.PageSize + 1)
            .ToListAsync();

        // Build response
        var result = BuildPagedResult(
            parcels, searchParams, totalCount);

        return result;
    }

    static IQueryable<Parcel> ApplyFilters(
        IQueryable<Parcel> query,
        ParcelSearchParams searchParams)
    {
        if (searchParams.Status.HasValue)
        {
            query = query.Where(p => p.Status == searchParams.Status.Value);
        }

        if (searchParams.ServiceType.HasValue)
        {
            query = query.Where(p =>
                p.ServiceType == searchParams.ServiceType.Value);
        }

        if (searchParams.CreatedFrom.HasValue)
        {
            query = query.Where(p =>
                p.CreatedAt >= searchParams.CreatedFrom.Value);
        }

        if (searchParams.CreatedTo.HasValue)
        {
            query = query.Where(p =>
                p.CreatedAt <= searchParams.CreatedTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.City))
        {
            query = query.Where(p =>
                p.ShipperAddress.City == searchParams.City ||
                p.RecipientAddress.City == searchParams.City);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.Country))
        {
            query = query.Where(p =>
                p.ShipperAddress.CountryCode == searchParams.Country ||
                p.RecipientAddress.CountryCode == searchParams.Country);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.Keyword))
        {
            string keyword = searchParams.Keyword.ToLower();
            query = query.Where(p =>
                p.TrackingNumber.ToLower().Contains(keyword) ||
                p.Description.ToLower().Contains(keyword));
        }

        return query;
    }

    CursorPagedResult<ParcelDto> BuildPagedResult(
        List<Parcel> parcels,
        ParcelSearchParams searchParams,
        int totalCount)
    {
        // We fetched pageSize + 1 to detect if there's a next page
        bool hasNextPage = parcels.Count > searchParams.PageSize;

        // Take only the requested page size
        var items = parcels
            .Take(searchParams.PageSize)
            .Select(static p => MapToParcelDto(p))
            .ToList();

        string? nextCursor = null;
        if (hasNextPage && items.Count > 0)
        {
            var lastItem = parcels[searchParams.PageSize - 1];
            string sortField = searchParams.SortBy?.ToLower() ?? "createdat";
            string sortValue = sortField switch
            {
                "estimateddeliverydate" => lastItem.EstimatedDeliveryDate?.ToString("O")
                                           ?? lastItem.CreatedAt.ToString("O"),
                "status" => ((int)lastItem.Status).ToString(),
                _ => lastItem.CreatedAt.ToString("O")
            };
            nextCursor = CursorHelper.Encode(sortField, sortValue, lastItem.Id);
        }

        return new CursorPagedResult<ParcelDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageSize = searchParams.PageSize,
            Cursor = searchParams.Cursor,
            NextCursor = nextCursor,
            HasNextPage = hasNextPage
        };
    }

    public static class CursorHelper
    {
        public static string Encode(string sortField, string sortValue, int id)
        {
            string raw = $"{sortField}|{sortValue}|{id}";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        }

        public static (string SortField, string SortValue, int Id) Decode(string cursor)
        {
            string raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            string[] parts = raw.Split('|', 3);
            return (parts[0], parts[1], int.Parse(parts[2]));
        }
    }

    static IQueryable<Parcel> ApplyCursor(
     IQueryable<Parcel> query,
     ParcelSearchParams searchParams)
    {
        if (string.IsNullOrEmpty(searchParams.Cursor))
            return query;

        var (sortField, sortValue, lastId) = CursorHelper.Decode(searchParams.Cursor);

        var parsedDate = sortField is "createdat" or "estimateddeliverydate"
            ? DateTimeOffset.Parse(sortValue, null, System.Globalization.DateTimeStyles.RoundtripKind)
            : default;
        var parsedStatus = sortField is "status"
            ? (ParcelStatus)int.Parse(sortValue)
            : default;

        if (searchParams.SortDescending)
        {
            query = sortField switch
            {
                "estimateddeliverydate" => query.Where(p =>
                    p.EstimatedDeliveryDate < parsedDate ||
                    (p.EstimatedDeliveryDate == parsedDate && p.Id < lastId)),
                "status" => query.Where(p =>
                    p.Status < parsedStatus ||
                    (p.Status == parsedStatus && p.Id < lastId)),
                _ => query.Where(p =>
                    p.CreatedAt < parsedDate ||
                    (p.CreatedAt == parsedDate && p.Id < lastId))
            };
        }
        else
        {
            query = sortField switch
            {
                "estimateddeliverydate" => query.Where(p =>
                    p.EstimatedDeliveryDate > parsedDate ||
                    (p.EstimatedDeliveryDate == parsedDate && p.Id > lastId)),
                "status" => query.Where(p =>
                    p.Status > parsedStatus ||
                    (p.Status == parsedStatus && p.Id > lastId)),
                _ => query.Where(p =>
                    p.CreatedAt > parsedDate ||
                    (p.CreatedAt == parsedDate && p.Id > lastId))
            };
        }

        return query;
    }

    static IQueryable<Parcel> ApplySorting(
        IQueryable<Parcel> query,
        ParcelSearchParams searchParams)
    {
        string sortBy = searchParams.SortBy?.ToLower() ?? "createdat";

        query = (sortBy, searchParams.SortDescending) switch
        {
            ("createdat", true) => query
                .OrderByDescending(static p => p.CreatedAt)
                .ThenByDescending(static p => p.Id),
            ("createdat", false) => query
                .OrderBy(static p => p.CreatedAt)
                .ThenBy(static p => p.Id),
            ("estimateddeliverydate", true) => query
                .OrderByDescending(static p => p.EstimatedDeliveryDate)
                .ThenByDescending(static p => p.Id),
            ("estimateddeliverydate", false) => query
                .OrderBy(static p => p.EstimatedDeliveryDate)
                .ThenBy(static p => p.Id),
            ("status", true) => query
                .OrderByDescending(static p => p.Status)
                .ThenByDescending(static p => p.Id),
            ("status", false) => query
                .OrderBy(static p => p.Status)
                .ThenBy(static p => p.Id),
            _ => query
                .OrderByDescending(static p => p.CreatedAt)
                .ThenByDescending(static p => p.Id)
        };

        return query;
    }




    static ParcelResponse MapToResponse(Parcel parcel) => new()
    {
        Id = parcel.Id,
        TrackingNumber = parcel.TrackingNumber,
        ShipperAddressId = parcel.ShipperAddressId,
        RecipientAddressId = parcel.RecipientAddressId,
        ServiceType = parcel.ServiceType,
        Status = parcel.Status,
        Description = parcel.Description,
        Weight = new WeightDto
        {
            Value = parcel.Weight,
            Unit = parcel.WeightUnit
        },
        Dimensions = new DimensionsDto
        {
            Length = parcel.Length,
            Width = parcel.Width,
            Height = parcel.Height,
            Unit = parcel.DimensionUnit
        },
        DeclaredValue = new DeclaredValueDto
        {
            Amount = parcel.DeclaredValue,
            Currency = parcel.Currency
        },
        ContentItems = [.. parcel.ContentItems.Select(static ci => new ContentItemDto
            {
                HsCode = ci.HsCode,
                Description = ci.Description,
                Quantity = ci.Quantity,
                UnitValue = ci.UnitValue,
                Currency = ci.Currency,
                Weight = ci.Weight,
                WeightUnit = ci.WeightUnit,
                CountryOfOrigin = ci.CountryOfOrigin
            })],
        EstimatedDeliveryDate = parcel.EstimatedDeliveryDate,
        CreatedAt = parcel.CreatedAt
    };

    static ParcelDto MapToParcelDto(Parcel parcel) => new()
    {
        Id = parcel.Id,
        TrackingNumber = parcel.TrackingNumber,
        Status = parcel.Status,
        Weight = parcel.Weight,
        WeightUnit = parcel.WeightUnit,
        Description = parcel.Description,
        ShipperAddress = MapToAddressDto(parcel.ShipperAddress),
        RecipientAddress = MapToAddressDto(parcel.RecipientAddress),
        ContentItems = [.. parcel.ContentItems.Select(MapToContentItemDto)],
        CreatedAt = parcel.CreatedAt,
        DeliveredAt = parcel.ActualDeliveryDate
    };

    static ParcelTrackingDto MapToTrackingDto(Parcel parcel) => new()
    {
        TrackingNumber = parcel.TrackingNumber,
        Status = parcel.Status,
        RecipientCity = parcel.RecipientAddress.City,
        RecipientState = parcel.RecipientAddress.State,
        RecipientCountry = parcel.RecipientAddress.CountryCode,
        Weight = parcel.Weight,
        WeightUnit = parcel.WeightUnit,
        CreatedAt = parcel.CreatedAt,
        DeliveredAt = parcel.ActualDeliveryDate,
        TrackingEvents = [.. parcel.TrackingEvents
                .OrderBy(static e => e.Timestamp)
                .Select(MapToTrackingEventDto)]
    };

    static AddressDto MapToAddressDto(Address address) => new()
    {
        Id = address.Id,
        Street1 = address.Street1,
        Street2 = address.Street2,
        City = address.City,
        State = address.State,
        PostalCode = address.PostalCode,
        CountryCode = address.CountryCode,
        ContactName = address.ContactName,
        Phone = address.Phone
    };

    static ContentItemDto MapToContentItemDto(ParcelContentItem item) => new()
    {
        HsCode = item.HsCode,
        Description = item.Description,
        Quantity = item.Quantity,
        UnitValue = item.UnitValue,
        Currency = item.Currency,
        Weight = item.Weight,
        WeightUnit = item.WeightUnit,
        CountryOfOrigin = item.CountryOfOrigin
    };

    static TrackingEventDto MapToTrackingEventDto(TrackingEvent evt) => new()
    {
        Id = evt.Id,
        ParcelId = evt.ParcelId,
        Timestamp = evt.Timestamp,
        EventType = evt.EventType,
        Description = evt.Description,
        LocationCity = evt.LocationCity,
        LocationState = evt.LocationState,
        LocationCountry = evt.LocationCountry,
        DelayReason = evt.DelayReason
    };
}
