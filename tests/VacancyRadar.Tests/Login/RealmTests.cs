using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VacancyRadar.Tests.Login;

/// <summary>
/// The realm in keycloak/vacancyradar-realm.json, checked the way a browser uses it: the login page, the redirect with a code
/// and the exchange of the code for a token.
/// </summary>
public sealed partial class RealmTests(KeycloakFixture keycloak) : IClassFixture<KeycloakFixture>, IDisposable
{
    private const string ClientId = "vacancyradar-web";
    private const string SwaggerUi = "http://localhost:5256/swagger/oauth2-redirect.html";

    // PKCE: the login starts with the hash, and only the program that knows the original gets the token.
    private const string Verifier = "a-made-up-verifier-that-is-long-enough-for-pkce";
    private static readonly string Challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)));

    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _http.Dispose();

    [Theory]
    [InlineData("owner", KeycloakFixture.OwnerEmail)]
    [InlineData("tester", "tester@example.com")]
    public async Task User_gets_a_token_for_the_api_with_the_email(string user, string email)
    {
        var code = await LogInAsync(user);

        var token = ReadClaims(await ExchangeAsync(code, Verifier));

        Assert.Equal(keycloak.RealmUrl.AbsoluteUri, token.GetProperty("iss").GetString());
        Assert.Equal("vacancyradar-api", token.GetProperty("aud").GetString());
        Assert.Equal(email, token.GetProperty("email").GetString());
        Assert.True(token.GetProperty("email_verified").GetBoolean());
    }

    [Fact]
    public async Task Stolen_code_is_useless_without_the_verifier()
    {
        var code = await LogInAsync("owner");

        var answer = await ExchangeAsync(code, "another-verifier-that-is-also-long-enough-for-pkce");

        Assert.Equal("invalid_grant", answer.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Login_without_pkce_is_refused()
    {
        using var response = await OpenLoginPageAsync(SwaggerUi, withPkce: false);

        Assert.Contains("error=invalid_request", response.Headers.Location?.Query);
    }

    /// <summary>Otherwise a link to the real login page could send the code to a stranger.</summary>
    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("http://localhost:5256/swagger/other")]
    public async Task Code_goes_only_to_known_addresses(string address)
    {
        using var response = await OpenLoginPageAsync(address);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Only the login page may see a password.</summary>
    [Fact]
    public async Task Password_cannot_be_exchanged_for_a_token_directly()
    {
        var answer = await RequestTokenAsync(new()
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
        using var response = await OpenLoginPageAsync(SwaggerUi);

        Assert.DoesNotContain("registration", await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>Fills in the login page and returns the code from the redirect.</summary>
    private async Task<string> LogInAsync(string user)
    {
        using var page = await OpenLoginPageAsync(SwaggerUi);
        var form = FormAddress().Match(await page.Content.ReadAsStringAsync(Ct)).Groups["address"].Value;

        // The cookies are marked as Secure. A browser sends them to localhost anyway, the cookie container of .NET does not.
        var cookies = page.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]);
        using var request = new HttpRequestMessage(HttpMethod.Post, WebUtility.HtmlDecode(form));
        request.Headers.Add("Cookie", string.Join("; ", cookies));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["username"] = user,
            ["password"] = KeycloakFixture.UserPassword,
        });
        using var response = await _http.SendAsync(request, Ct);

        Assert.StartsWith(SwaggerUi, response.Headers.Location?.AbsoluteUri);
        return Code().Match(response.Headers.Location!.Query).Groups["code"].Value;
    }

    private Task<HttpResponseMessage> OpenLoginPageAsync(string redirectTo, bool withPkce = true)
    {
        var address = $"{keycloak.RealmUrl}/protocol/openid-connect/auth?response_type=code&scope=openid&client_id={ClientId}"
            + $"&redirect_uri={Uri.EscapeDataString(redirectTo)}"
            + (withPkce ? $"&code_challenge={Challenge}&code_challenge_method=S256" : "");
        return _http.GetAsync(address, Ct);
    }

    private Task<JsonElement> ExchangeAsync(string code, string verifier) => RequestTokenAsync(new()
    {
        ["grant_type"] = "authorization_code",
        ["code"] = code,
        ["redirect_uri"] = SwaggerUi,
        ["code_verifier"] = verifier,
    });

    private async Task<JsonElement> RequestTokenAsync(Dictionary<string, string> fields)
    {
        fields["client_id"] = ClientId;
        using var response = await _http.PostAsync(
            $"{keycloak.RealmUrl}/protocol/openid-connect/token", new FormUrlEncodedContent(fields), Ct);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
    }

    /// <summary>The middle part of a JWT is plain JSON; checking the signature is the task of the Api.</summary>
    private static JsonElement ReadClaims(JsonElement answer) =>
        JsonDocument.Parse(Base64Url.DecodeFromChars(answer.GetProperty("access_token").GetString()!.Split('.')[1])).RootElement;

    [GeneratedRegex("""action="(?<address>[^"]+)""")]
    private static partial Regex FormAddress();

    [GeneratedRegex("[?&]code=(?<code>[^&]+)")]
    private static partial Regex Code();
}
