using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validators;

public class ValidPostalCodeAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        object instance = validationContext.ObjectInstance;
        var countryCodeProp = instance.GetType().GetProperty("CountryCode");
        string? countryCode = countryCodeProp?.GetValue(instance) as string;

        if (value is not string postalCode || string.IsNullOrWhiteSpace(postalCode))
            return new ValidationResult("Postal code is required.");

        string pattern = countryCode switch
        {
            "US" => @"^\d{5}(-\d{4})?$",
            "CA" => @"^[A-Z]\d[A-Z]\s?\d[A-Z]\d$",
            "GB" => @"^[A-Z]{1,2}\d[A-Z\d]?\s?\d[A-Z]{2}$",
            "DE" => @"^\d{5}$",
            "FR" => @"^\d{5}$",
            "AU" => @"^\d{4}$",
            "JP" => @"^\d{3}-?\d{4}$",
            "BR" => @"^\d{5}-?\d{3}$",
            _ => @"^.{2,20}$"
        };

        return !System.Text.RegularExpressions.Regex.IsMatch(postalCode, pattern)
            ? new ValidationResult(
                $"Postal code '{postalCode}' is not valid for country '{countryCode}'.")
            : ValidationResult.Success;
    }
}
