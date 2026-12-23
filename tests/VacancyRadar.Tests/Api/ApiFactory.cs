using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// Runs the real Api in memory with its real Program.cs, pointed at the given database.
/// Production is the default environment, so tests see what is deployed (for example, no developer error page).
/// </summary>
internal sealed class ApiFactory(string connectionString, string environment = "Production") : WebApplicationFactory<Program>
{
    /// <summary>A port where nothing listens: the connection is refused at once.</summary>
    public const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=3";

    /// <summary>The user from the settings: without a login every request belongs to them.</summary>
    public string TenantEmail { get; init; } = "user@example.com";

    /// <summary>The address of a login server. With it the Api has several users and every request needs a token.</summary>
    public Uri? Login { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}", connectionString);
        builder.UseSetting("Tenant:Email", TenantEmail);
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

    /// <summary>Saves vacancies the way the collector does, through the Api's own repository registration.</summary>
    public async Task SeedAsync(params Vacancy[] vacancies)
    {
        await using var scope = Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IVacancyRepository>();
        await repository.AddNewAsync(vacancies, TestContext.Current.CancellationToken);
    }
}
