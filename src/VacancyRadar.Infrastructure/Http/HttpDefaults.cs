namespace VacancyRadar.Infrastructure.Http;

/// <summary>Settings shared by all HTTP clients that read external sites.</summary>
public static class HttpDefaults
{
    /// <summary>
    /// A clear User-Agent, as the access rules in TZ §5 require: a site can see who reads it and where to find us.
    /// </summary>
    public const string UserAgent = "VacancyRadar/0.1 (+https://github.com/pugdevgit/VacancyRadar)";

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
}
