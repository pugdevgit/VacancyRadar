using System.Net.Mail;

namespace VacancyRadar.Api.Tenants;

public static class TenantServiceCollectionExtensions
{
    public static IServiceCollection AddCurrentTenant(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SingleTenantOptions>()
            .Bind(configuration.GetSection(SingleTenantOptions.SectionName))
            .Validate(
                // The second check rejects a display name: "User <user@example.com>".
                o => MailAddress.TryCreate(o.Email, out var address) && address.Address == o.Email,
                $"{SingleTenantOptions.SectionName}:{nameof(SingleTenantOptions.Email)} must be an email address. " +
                "In development set it with 'dotnet user-secrets'.")
            .ValidateOnStart();

        services.AddScoped<ICurrentTenant, SingleTenant>();
        return services;
    }
}
