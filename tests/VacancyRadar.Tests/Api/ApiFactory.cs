using System.Globalization;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// Runs the real Api in memory with its real Program.cs, pointed at the given database.
/// Production is the default environment, so tests see what is deployed (for example, no developer error page).
/// </summary>
internal sealed partial class ApiFactory(string connectionString, string environment = "Production") : WebApplicationFactory<Program>
{
    /// <summary>A port where nothing listens: the connection is refused at once.</summary>
    public const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=3";

    /// <summary>The user from the settings: without a login every request belongs to them.</summary>
    public string TenantEmail { get; init; } = "user@example.com";

    /// <summary>The address of a login server. With it the Api has several users and every request needs a token.</summary>
    public Uri? Login { get; init; }

    /// <summary>How many requests one user may send at once, then one per second; the real limits when not set.</summary>
    public int? Burst { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}", connectionString);
        builder.UseSetting("Tenant:Email", TenantEmail);
        if (Burst is not null)
        {
            builder.UseSetting("RateLimit:Burst", Burst.Value.ToString(CultureInfo.InvariantCulture));
            builder.UseSetting("RateLimit:PerSecond", "1");
        }

        if (Login is not null)
        {
            builder.UseSetting("Tenant:Mode", "Multi");
            builder.UseSetting("Login:Authority", Login.AbsoluteUri);
            builder.UseSetting("Login:RequireHttps", "false");
        }
    }

    public HttpClient CreateClient(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Every method and path of the running program, so tests find new endpoints by themselves.
    /// Parameters in a path are replaced with the given value.
    /// </summary>
    public (string Method, string Path)[] ListAddresses(string parameter) =>
        Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Distinct()
            .SelectMany(endpoint =>
                (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"]).Select(method =>
                    (method, "/" + RouteParameter().Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), parameter))))
            .ToArray();

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();

    /// <summary>Saves vacancies the way the collector does, through the Api's own repository registration.</summary>
    public async Task SeedAsync(params Vacancy[] vacancies)
    {
        await using var scope = Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IVacancyRepository>();
        await repository.AddNewAsync(vacancies, TestContext.Current.CancellationToken);
    }
}
