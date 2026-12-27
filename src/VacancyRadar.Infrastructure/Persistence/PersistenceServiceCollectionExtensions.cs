using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Applications;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Tenants;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "VacancyRadar";

    /// <summary>
    /// Registers the database context and repositories. The connection string comes from
    /// <c>ConnectionStrings:VacancyRadar</c>: user secrets in development, an environment variable in Docker.
    /// </summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is not configured. " +
                "In development set it with 'dotnet user-secrets'.");
        }

        services.AddDbContext<VacancyRadarDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IVacancyRepository, VacancyRepository>();
        services.AddScoped<IVacancyCleaner, VacancyCleaner>();
        services.AddScoped<ICollectionLimiter, CollectionLimiter>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IFilterRepository, FilterRepository>();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        return services;
    }
}
