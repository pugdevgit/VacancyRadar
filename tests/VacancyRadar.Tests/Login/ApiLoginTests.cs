using System.Net;
using VacancyRadar.Tests.Api;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Login;

/// <summary>The real Api with the real Keycloak: the two agree about the issuer, the audience, the keys and the email.</summary>
[Collection(KeycloakCollection.Name)]
public sealed class ApiLoginTests(KeycloakFixture keycloak, PostgresFixture database) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Token_from_the_login_page_opens_the_api()
    {
        using var page = new LoginPage(keycloak.RealmUrl);
        var answer = await page.ExchangeAsync(await page.LogInAsync("owner"));
        await using var api = new ApiFactory(database.ConnectionString) { Login = keycloak.RealmUrl };

        var withToken = await api.CreateClient(answer.GetProperty("access_token").GetString()!).GetAsync("/applications", Ct);
        var withoutToken = await api.CreateClient().GetAsync("/applications", Ct);

        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
    }
}
