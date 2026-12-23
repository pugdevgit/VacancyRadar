using System.Net.Mail;

namespace VacancyRadar.Api.Tenants;

public static class TenantServiceCollectionExtensions
{
    public static IServiceCollection AddCurrentTenant(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TenantOptions>()
            .Bind(configuration.GetSection(TenantOptions.SectionName))
            .Validate(
                // The second check rejects a display name: "User <user@example.com>".
                o => o.Mode != TenantMode.Single || (MailAddress.TryCreate(o.Email, out var address) && address.Address == o.Email),
                $"{TenantOptions.SectionName}:{nameof(TenantOptions.Email)} must be an email address. " +
                "In development set it with 'dotnet user-secrets'.")
            .ValidateOnStart();

        if (configuration.GetTenantMode() == TenantMode.Multi)
        {
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentTenant, LoggedInTenant>();
        }
        else
        {
            services.AddScoped<ICurrentTenant, SingleTenant>();
        }

        return services;
    }

    /// <summary>Read before the program starts, because the mode decides which services it gets.</summary>
    public static TenantMode GetTenantMode(this IConfiguration configuration) =>
        configuration.GetSection(TenantOptions.SectionName).GetValue<TenantMode>(nameof(TenantOptions.Mode));
}
