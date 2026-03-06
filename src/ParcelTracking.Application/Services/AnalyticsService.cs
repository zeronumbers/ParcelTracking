using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services.Helpers;
using ParcelTracking.Domain.Common;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class AnalyticsService(
    IParcelTrackingDbContext db
) : IAnalyticsService
{
    public async Task<List<ParcelCountByStatusDto>> GetParcelCountByStatusAsync()
    {
        var counts = await db.Parcels
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var allStatuses = Enum.GetValues<ParcelStatus>();

        return [.. allStatuses.Select(status => new ParcelCountByStatusDto
        {
            Status = status,
            Count = counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0
        })];
    }

    public async Task<DeliveryPerformanceDto> GetDeliveryPerformanceAsync(
        DateTimeOffset from, DateTimeOffset to)
    {
        var query = db.Parcels
            .Where(p => p.CreatedAt >= from && p.CreatedAt <= to);

        int totalParcels = await query.CountAsync();

        var statusCounts = await query
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        int delivered = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Delivered)?.Count ?? 0;

        int inTransit = statusCounts
            .Where(s => s.Status is ParcelStatus.InTransit
                     or ParcelStatus.OutForDelivery
                     or ParcelStatus.PickedUp)
            .Sum(s => s.Count);

        int exceptions = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Exception)?.Count ?? 0;

        double averageDeliveryTimeHours = 0;

        var deliveredParcels = query
            .Where(p => p.Status == ParcelStatus.Delivered
                     && p.ActualDeliveryDate != null);

        if (await deliveredParcels.AnyAsync())
        {
            averageDeliveryTimeHours = await deliveredParcels
                .AverageAsync(p =>
                    (p.ActualDeliveryDate!.Value - p.CreatedAt).TotalHours);
        }

        double onTimePercentage = 0;

        if (delivered > 0)
        {
            int onTimeCount = await query
                .CountAsync(p => p.Status == ParcelStatus.Delivered
                              && p.ActualDeliveryDate != null
                              && p.EstimatedDeliveryDate != null
                              && p.ActualDeliveryDate <= p.EstimatedDeliveryDate);

            onTimePercentage = Math.Round((double)onTimeCount / delivered * 100, 1);
        }

        return new DeliveryPerformanceDto
        {
            From = from,
            To = to,
            TotalParcels = totalParcels,
            Delivered = delivered,
            InTransit = inTransit,
            Exceptions = exceptions,
            AverageDeliveryTimeHours = Math.Round(averageDeliveryTimeHours, 1),
            OnTimePercentage = onTimePercentage
        };
    }

    public async Task<List<ServiceBreakdownDto>> GetServiceBreakdownAsync()
    {
        var query = db.Parcels
            .Where(p => p.Status == ParcelStatus.Delivered
                     && p.ActualDeliveryDate != null);

        var breakdown = await query
            .GroupBy(p => p.ServiceType)
            .Select(g => new ServiceBreakdownDto
            {
                ServiceType = g.Key,
                Count = g.Count(),
                AverageDeliveryTimeHours = g.Average(p =>
                    (p.ActualDeliveryDate!.Value - p.CreatedAt).TotalHours
                )
            })
            .ToListAsync();

        foreach (var item in breakdown)
        {
            item.AverageDeliveryTimeHours = Math.Round(item.AverageDeliveryTimeHours, 1);
        }

        return breakdown;
    }

    public async Task<List<ExceptionReasonDto>> GetExceptionReasonsAsync()
    {
        var exceptionEvents = await db.TrackingEvents
            .Where(e => e.EventType == EventType.DeliveryAttempted
                     && e.DelayReason != null)
            .GroupBy(e => e.DelayReason!)
            .Select(g => new
            {
                Reason = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        int total = exceptionEvents.Sum(e => e.Count);

        return [.. exceptionEvents.Select(e => new ExceptionReasonDto
    {
        Reason = e.Reason,
        Count = e.Count,
        Percentage = total > 0
            ? Math.Round((double)e.Count / total * 100, 1)
            : 0
    })];
    }
}
