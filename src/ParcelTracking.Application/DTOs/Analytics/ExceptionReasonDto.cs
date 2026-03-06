namespace ParcelTracking.Application.DTOs.Analytics;

// unused, not clear how to group by reason, there isn't exact match, and what matches is a string type.
public record ExceptionReasonDto
{
    public string Reason { get; set; }
    public int Count { get; set; }
    public double Percentage { get; set; }
}
