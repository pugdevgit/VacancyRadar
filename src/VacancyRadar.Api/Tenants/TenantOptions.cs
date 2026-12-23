namespace VacancyRadar.Api.Tenants;

/// <summary>Whose data the Api shows, section <c>Tenant</c>.</summary>
public sealed class TenantOptions
{
    public const string SectionName = "Tenant";

    public TenantMode Mode { get; init; } = TenantMode.Single;

    /// <summary>
    /// The only user in the mode <see cref="TenantMode.Single"/>. Personal data: kept in user secrets
    /// or an environment variable, never in the repository.
    /// </summary>
    public string Email { get; init; } = "";
}

public enum TenantMode
{
    /// <summary>No login: every request belongs to the user from the settings. Only for a computer nobody else can reach.</summary>
    Single,

    /// <summary>Every request needs a token, which says who the user is.</summary>
    Multi,
}
