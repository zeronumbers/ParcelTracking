namespace ParcelTracking.Domain.Common;

// Marker type used as Result<Deleted> to signal a successful deletion
// when there is no meaningful data to return
public record Deleted;
