using System.Buffers.Text;
using System.Net;
using System.Text.Json;

namespace VacancyRadar.Tests.Login;

/// <summary>The realm in keycloak/vacancyradar-realm.json: who may log in, how, and what the token says.</summary>
[Collection(KeycloakCollection.Name)]
public sealed class RealmTests(KeycloakFixture keycloak) : IDisposable
{
    private readonly LoginPage _page = new(keycloak.RealmUrl);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _page.Dispose();

    [Theory]
    [InlineData("owner", KeycloakFixture.OwnerEmail)]
    [InlineData("tester", "tester@example.com")]
    public async Task User_gets_a_token_for_the_api_with_the_email(string user, string email)
    {
        var token = ReadClaims(await _page.ExchangeAsync(await _page.LogInAsync(user)));

        Assert.Equal(keycloak.RealmUrl.AbsoluteUri, token.GetProperty("iss").GetString());
        Assert.Equal("vacancyradar-api", token.GetProperty("aud").GetString());
        Assert.Equal(email, token.GetProperty("email").GetString());
        Assert.True(token.GetProperty("email_verified").GetBoolean());
    }

    [Fact]
    public async Task Stolen_code_is_useless_without_the_verifier()
    {
        var code = await _page.LogInAsync("owner");

        var answer = await _page.ExchangeAsync(code, "another-verifier-that-is-also-long-enough-for-pkce");

        Assert.Equal("invalid_grant", answer.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Login_without_pkce_is_refused()
    {
        using var response = await _page.OpenAsync(withPkce: false);

        Assert.Contains("error=invalid_request", response.Headers.Location?.Query);
    }

    /// <summary>Otherwise a link to the real login page could send the code to a stranger.</summary>
    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("http://localhost:5256/swagger/other")]
    public async Task Code_goes_only_to_known_addresses(string address)
    {
        using var response = await _page.OpenAsync(address);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Only the login page may see a password.</summary>
    [Fact]
    public async Task Password_cannot_be_exchanged_for_a_token_directly()
    {
        var answer = await _page.RequestTokenAsync(new()
        {
            ["grant_type"] = "password",
            ["username"] = "owner",
            ["password"] = KeycloakFixture.UserPassword,
        });

        Assert.Equal("unauthorized_client", answer.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Strangers_cannot_register()
    {
        using var response = await _page.OpenAsync();

        Assert.DoesNotContain("registration", await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>The middle part of a JWT is plain JSON; checking the signature is the task of the Api.</summary>
    private static JsonElement ReadClaims(JsonElement answer) =>
        JsonDocument.Parse(Base64Url.DecodeFromChars(answer.GetProperty("access_token").GetString()!.Split('.')[1])).RootElement;
}
