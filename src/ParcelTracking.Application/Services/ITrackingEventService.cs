using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Domain.Common;

namespace ParcelTracking.Application.Services;

public interface ITrackingEventService
{
    Task<Result<TrackingEventDto>> CreateAsync(int parcelId, CreateTrackingEventRequest request);
    Task<Result<IEnumerable<TrackingEventDto>>> GetByParcelIdAsync(
        int parcelId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null
    );
}
