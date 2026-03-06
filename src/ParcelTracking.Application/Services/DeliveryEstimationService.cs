using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;
using TimeZoneConverter;

namespace ParcelTracking.Application.Services;

public record TransitTimeRange(int MinDays, int MaxDays);

public class DeliveryEstimationService(ITimeZoneResolver timeZoneResolver) : IDeliveryEstimationService
{
    static readonly Dictionary<ServiceType, TransitTimeRange> DomesticTransitTimes = new()
    {
        [ServiceType.Economy] = new TransitTimeRange(5, 7),
        [ServiceType.Standard] = new TransitTimeRange(3, 5),
        [ServiceType.Express] = new TransitTimeRange(1, 2),
        [ServiceType.Overnight] = new TransitTimeRange(1, 1)
    };

    const int InternationalMinAdditionalDays = 3;
    const int InternationalMaxAdditionalDays = 5;

    public DeliveryEstimateResult Calculate(DeliveryEstimateInput input)
    {
        bool isInternational = IsInternational(input);
        var transitRange = GetTransitTimeRange(input.ServiceType, isInternational);

        var earliest = AddBusinessDays(input.StartDate, transitRange.MinDays);
        var latest = AddBusinessDays(input.StartDate, transitRange.MaxDays);

        return BuildResult(input, earliest, latest);
    }

    public DeliveryEstimateResult Recalculate(DeliveryEstimateInput input, DateOnly fromDate)
    {
        bool isInternational = IsInternational(input);
        var transitRange = GetTransitTimeRange(input.ServiceType, isInternational);

        int elapsed = CountBusinessDays(input.StartDate, fromDate);
        int remainingMin = Math.Max(1, transitRange.MinDays - elapsed);
        int remainingMax = Math.Max(1, transitRange.MaxDays - elapsed);

        var earliest = AddBusinessDays(fromDate, remainingMin);
        var latest = AddBusinessDays(fromDate, remainingMax);

        return BuildResult(input, earliest, latest);
    }

    DeliveryEstimateResult BuildResult(
    DeliveryEstimateInput input, DateOnly earliest, DateOnly latest)
    {
        string tzId = timeZoneResolver.GetIanaTimeZone(input.RecipientAddress);
        var tz = TZConvert.GetTimeZoneInfo(tzId);

        var timePromise = new TimeOnly(23, 59, 59);

        return new DeliveryEstimateResult
        {
            EarliestDelivery = ToDateTimeOffset(earliest, timePromise, tz),
            LatestDelivery = ToDateTimeOffset(latest, timePromise, tz),
            TimeZoneId = tzId,
            Confidence = DetermineConfidence(input.Status),
            IsTimeSensitive = input.IsTimeSensitive
        };
    }

    static DateTimeOffset ToDateTimeOffset(DateOnly date, TimeOnly time, TimeZoneInfo tz)
    {
        var local = date.ToDateTime(time);
        var offset = tz.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    static bool IsInternational(DeliveryEstimateInput input) =>
        !string.Equals(
            input.ShipperCountryCode,
            input.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

    static TransitTimeRange GetTransitTimeRange(
        ServiceType serviceType, bool isInternational)
    {
        var baseRange = DomesticTransitTimes[serviceType];
        return isInternational
            ? new TransitTimeRange(
                baseRange.MinDays + InternationalMinAdditionalDays,
                baseRange.MaxDays + InternationalMaxAdditionalDays)
            : baseRange;
    }

    static DeliveryConfidenceLevel DetermineConfidence(ParcelStatus status) =>
        status switch
        {
            ParcelStatus.OutForDelivery => DeliveryConfidenceLevel.High,
            ParcelStatus.Delivered => DeliveryConfidenceLevel.High,
            ParcelStatus.InTransit => DeliveryConfidenceLevel.Medium,
            _ => DeliveryConfidenceLevel.Low
        };

    static DateOnly AddBusinessDays(DateOnly startDate, int businessDays)
    {
        var current = startDate;
        int added = 0;
        while (added < businessDays)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
            {
                added++;
            }
        }
        return current;
    }

    static int CountBusinessDays(DateOnly from, DateOnly to)
    {
        int count = 0;
        var current = from;
        while (current < to)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
            {
                count++;
            }
        }
        return count;
    }
}
