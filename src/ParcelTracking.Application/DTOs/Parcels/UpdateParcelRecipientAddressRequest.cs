namespace ParcelTracking.Application.DTOs.Parcels;

public record UpdateParcelRecipientAddressRequest
{
    public int Id { get; set; }
    public required string Street1 { get; set; } = string.Empty;
    public string? Street2 { get; set; }
    public required string City { get; set; } = string.Empty;
    public required string State { get; set; } = string.Empty;
    public required string PostalCode { get; set; } = string.Empty;
    public required string CountryCode { get; set; } = string.Empty;
    public bool IsResidential { get; set; }
    public string? ContactName { get; set; }
    public string? CompanyName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
}
