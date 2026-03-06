using System.ComponentModel.DataAnnotations;
using ParcelTracking.Application.Validators;

namespace ParcelTracking.Application.DTOs.Addresses;

public record CreateAddressRequest
{
    [Required]
    [StringLength(200)]
    public string Street1 { get; init; } = string.Empty;

    [StringLength(200)]
    public string? Street2 { get; init; }

    [Required]
    [StringLength(100)]
    public string City { get; init; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string State { get; init; } = string.Empty;

    [Required]
    [StringLength(20)]
    [ValidPostalCode]
    public string PostalCode { get; init; } = string.Empty;

    [Required]
    [StringLength(2, MinimumLength = 2)]
    [RegularExpression(@"^[A-Z]{2}$", ErrorMessage = "CountryCode must be a 2-letter uppercase ISO code.")]
    [ValidCountryCode]
    public string CountryCode { get; init; } = string.Empty;

    public bool IsResidential { get; init; }

    [Required]
    [StringLength(150)]
    public string ContactName { get; init; } = string.Empty;

    [StringLength(150)]
    public string? CompanyName { get; init; }

    [Required]
    [Phone]
    public string Phone { get; init; } = string.Empty;

    [EmailAddress]
    public string? Email { get; init; }
}
