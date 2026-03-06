using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validators;

public class ValidCountryCodeAttribute : ValidationAttribute
{
    static readonly HashSet<string> ValidCodes = new(StringComparer.Ordinal)
    {
        "US", "CA", "MX", "GB", "DE", "FR", "ES", "IT", "NL", "BE",
        "AU", "NZ", "JP", "KR", "CN", "IN", "BR", "AR", "CL", "CO",
        "SE", "NO", "DK", "FI", "PL", "CZ", "AT", "CH", "IE", "PT"
        // Add more as needed or load from a configuration source
    };

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        value is string code && ValidCodes.Contains(code)
            ? ValidationResult.Success
            : new ValidationResult($"'{value}' is not a supported country code.");
}
