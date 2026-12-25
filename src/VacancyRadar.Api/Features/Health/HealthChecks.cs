using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Health;

/// <summary>
/// <c>GET /health</c> uses the built-in ASP.NET Core health checks (TZ §8): 200 "Healthy" when PostgreSQL
/// is reachable, 503 "Unhealthy" when it is not. Separate liveness and readiness probes come with Kubernetes.
/// </summary>
public static class HealthChecks
{
    public const string Path = "/health";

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
        return endpoints;
    }
}
