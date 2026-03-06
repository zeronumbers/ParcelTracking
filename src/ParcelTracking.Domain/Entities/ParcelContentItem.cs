using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Entities;

public class ParcelContentItem : AuditableEntity
{
    public int Id { get; set; } // was Guid
    public int ParcelId { get; set; } // was Guid
    public Parcel Parcel { get; set; } = null!;
    public required string HsCode { get; set; } = string.Empty; // Format: XXXX.XX
    public required string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitValue { get; set; }
    public string Currency { get; set; } = "USD"; // ISO 4217
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public required string CountryOfOrigin { get; set; } = string.Empty; // ISO 3166-1 alpha-2
}
