namespace ParcelTracking.Domain.Common;

public enum ErrorType
{
    NotFound,
    Validation,
    Conflict,
    Unauthorized,
    Infrastructure,
    UnprocessableEntity
}
