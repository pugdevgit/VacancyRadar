using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Health;

/// <summary>
/// The built-in ASP.NET Core health checks (TZ §8). <c>GET /health</c>: 200 "Healthy" when PostgreSQL is reachable,
/// 503 "Unhealthy" when it is not; Kubernetes sends no requests then. <c>GET /health/live</c> does not ask the database:
/// Kubernetes restarts the container when it fails, and a restart would not repair PostgreSQL.
/// </summary>
public static class HealthChecks
{
    public const string Path = "/health";
    public const string LivePath = "/health/live";

    public static IServiceCollection AddVacancyRadarHealthChecks(this IServiceCollection services)
    {
        // Opens a connection to the database through the same DbContext the endpoints use.
        services.AddHealthChecks().AddDbContextCheck<VacancyRadarDbContext>("database");
        return services;
    }

    public static IEndpointRouteBuilder MapVacancyRadarHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        // A probe must not fail because there are many requests.
        endpoints.MapHealthChecks(Path).DisableRateLimiting();
        endpoints.MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
        return endpoints;
    }
}
