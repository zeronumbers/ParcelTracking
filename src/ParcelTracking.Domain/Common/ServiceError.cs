namespace ParcelTracking.Domain.Common;

public record ServiceError(
    ErrorType Type,
    string Code,
    string Message,
    Dictionary<string, object?>? Extensions = null
);
