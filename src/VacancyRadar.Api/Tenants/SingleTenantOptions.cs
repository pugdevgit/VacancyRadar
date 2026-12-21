namespace VacancyRadar.Api.Tenants;

/// <summary>Settings of the only user, section <c>Tenant</c>.</summary>
public sealed class SingleTenantOptions
{
    public const string SectionName = "Tenant";

    /// <summary>Personal data: kept in user secrets or an environment variable, never in the repository.</summary>
    public string Email { get; init; } = "";
}
