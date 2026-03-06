using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public record ReportExceptionRequest
{
    public ExceptionReason Reason { get; init; }
}
