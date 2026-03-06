namespace ParcelTracking.Application.DTOs.Parcels;

public record DeclaredValueDto
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty; // "USD", "EUR"
}
