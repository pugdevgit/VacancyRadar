using System.Net;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class HealthTests(PostgresFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Healthy_when_the_database_is_reachable()
    {
        await using var api = new ApiFactory(database.ConnectionString);

        var response = await api.CreateClient().GetAsync("/health", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Unhealthy_when_the_database_is_unreachable()
    {
        await using var api = new ApiFactory(ApiFactory.UnreachableDatabase);

        var response = await api.CreateClient().GetAsync("/health", Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>Otherwise Kubernetes would restart the Api again and again while the database is off.</summary>
    [Fact]
    public async Task Alive_also_when_the_database_is_unreachable()
    {
        await using var api = new ApiFactory(ApiFactory.UnreachableDatabase);

        var response = await api.CreateClient().GetAsync("/health/live", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
