using Microsoft.Extensions.Diagnostics.HealthChecks;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Infrastructure.Health;

public class DatabaseHealthCheck(ParcelTrackingDbContext dbContext) : IHealthCheck
{

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _ = await dbContext.Database.CanConnectAsync(cancellationToken);
            return HealthCheckResult.Healthy("Database connection is active.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                "Database connection failed.",
                exception: ex);
        }
    }
}
