using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VacancyRadar.Tests.Login;

/// <summary>
/// Logs in the way Swagger UI does in a browser: the login page, the redirect with a code and the exchange of the code
/// for a token.
/// </summary>
internal sealed partial class LoginPage(Uri realm) : IDisposable
{
    public const string SwaggerUi = "http://localhost:5256/swagger/oauth2-redirect.html";

    // PKCE: the login starts with the hash, and only the program that knows the original gets the token.
    public const string Verifier = "a-made-up-verifier-that-is-long-enough-for-pkce";

    private const string ClientId = "vacancyradar-web";
    private static readonly string Challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)));

    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _http.Dispose();

    public Task<HttpResponseMessage> OpenAsync(string redirectTo = SwaggerUi, bool withPkce = true)
    {
        var address = $"{realm}/protocol/openid-connect/auth?response_type=code&client_id={ClientId}"
            + $"&redirect_uri={Uri.EscapeDataString(redirectTo)}"
            + (withPkce ? $"&code_challenge={Challenge}&code_challenge_method=S256" : "");
        return _http.GetAsync(address, Ct);
    }

    /// <summary>Fills in the login page and returns the code from the redirect.</summary>
    public async Task<string> LogInAsync(string user)
    {
        using var page = await OpenAsync();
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

    public Task<JsonElement> ExchangeAsync(string code, string verifier = Verifier) => RequestTokenAsync(new()
    {
        ["grant_type"] = "authorization_code",
        ["code"] = code,
        ["redirect_uri"] = SwaggerUi,
        ["code_verifier"] = verifier,
    });

    public async Task<JsonElement> RequestTokenAsync(Dictionary<string, string> fields)
    {
        fields["client_id"] = ClientId;
        using var response = await _http.PostAsync(
            $"{realm}/protocol/openid-connect/token", new FormUrlEncodedContent(fields), Ct);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
    }

    [GeneratedRegex("""action="(?<address>[^"]+)""")]
    private static partial Regex FormAddress();

    [GeneratedRegex("[?&]code=(?<code>[^&]+)")]
    private static partial Regex Code();
}
