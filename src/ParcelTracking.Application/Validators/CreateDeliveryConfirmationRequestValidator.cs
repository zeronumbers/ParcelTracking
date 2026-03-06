using FluentValidation;
using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Validators;

public class CreateDeliveryConfirmationRequestValidator
    : AbstractValidator<CreateDeliveryConfirmationRequest>
{
    public CreateDeliveryConfirmationRequestValidator()
    {
        _ = RuleFor(static x => x.ReceivedBy)
            .NotEmpty().WithMessage("'ReceivedBy' is required.");

        _ = RuleFor(static x => x.DeliveryLocation)
            .NotEmpty().WithMessage("'DeliveryLocation' is required.");

        _ = RuleFor(static x => x.DeliveredAt)
            .LessThanOrEqualTo(static _ => DateTime.UtcNow)
            .WithMessage("'DeliveredAt' cannot be in the future.");

        _ = RuleFor(static x => x.SignatureImage)
            .Must(BeValidBase64)
            .When(static x => x.SignatureImage is not null)
            .WithMessage("'SignatureImage' is not valid base64.");
    }

    private static bool BeValidBase64(string? value)
    {
        try { Convert.FromBase64String(value!); return true; }
        catch (FormatException) { return false; }
    }
}


