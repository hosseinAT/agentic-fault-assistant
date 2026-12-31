using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AgenticFaultAssistant.Api.Infrastructure;

public sealed class DatabaseHealthCheck(IncidentDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
}
