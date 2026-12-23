using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VacancyRadar.Api.Features.Filters.GetFilter;
using VacancyRadar.Api.Login;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

/// <summary>The Api with a login: which tokens it accepts and whose data they open.</summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class LoginTests(PostgresFixture database) : IAsyncLifetime
{
    private FakeLoginServer _login = null!;
    private ApiFactory _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        _login = await FakeLoginServer.StartAsync();
        _api = new ApiFactory(database.ConnectionString) { Login = _login.Address };
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _login.DisposeAsync();
    }

    /// <summary>The list comes from the running program, so a new endpoint is checked without changing the test.</summary>
    [Fact]
    public async Task Only_the_health_check_works_without_a_token()
    {
        var client = _api.CreateClient();
        var open = new List<string>();
        var endpoints = _api.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Distinct().ToArray();
        foreach (var endpoint in endpoints)
        {
            var path = "/" + RouteParameter().Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), "1");
            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            {
                using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);
                if (response.StatusCode != HttpStatusCode.Unauthorized)
                {
                    open.Add($"{method} {path}");
                }
                else
                {
                    AssertProblem(response, HttpStatusCode.Unauthorized);
                    Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
                }
            }
        }

        Assert.Equal(["GET /health"], open);
        Assert.True(endpoints.Length >= 7);
    }

    [Fact]
    public async Task Token_of_the_login_server_is_accepted()
    {
        var response = await _api.CreateClient(_login.CreateToken()).GetAsync("/vacancies", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("signed with another key")]
    [InlineData("not signed")]
    [InlineData("changed after signing")]
    [InlineData("expired a minute ago")]
    [InlineData("not valid yet")]
    [InlineData("for another program")]
    [InlineData("from another issuer")]
    [InlineData("not a token")]
    public async Task Wrong_token_is_refused(string problem)
    {
        using var otherKey = RSA.Create(2048);
        var valid = _login.CreateToken();
        var token = problem switch
        {
            "signed with another key" => _login.CreateToken(key: new RsaSecurityKey(otherKey) { KeyId = "key" }),
            "not signed" => _login.CreateToken(signed: false),
            "changed after signing" => string.Join('.', valid.Split('.')[0],
                _login.CreateToken(email: "other@example.com").Split('.')[1], valid.Split('.')[2]),
            "expired a minute ago" => _login.CreateToken(expiresIn: TimeSpan.FromMinutes(-1)),
            "not valid yet" => _login.CreateToken(expiresIn: TimeSpan.FromMinutes(15)),
            "for another program" => _login.CreateToken(audience: "account"),
            "from another issuer" => _login.CreateToken(issuer: "https://example.com/realm"),
            _ => "abc",
        };

        var response = await _api.CreateClient(token).GetAsync("/filters", Ct);

        AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    /// <summary>The user is found by the email, so an unconfirmed one could open the data of somebody else.</summary>
    [Theory]
    [InlineData("user@example.com", false)]
    [InlineData("user@example.com", null)]
    [InlineData(null, true)]
    public async Task Token_without_a_confirmed_email_opens_nothing(string? email, bool? verified)
    {
        var response = await _api.CreateClient(_login.CreateToken(email, verified)).GetAsync("/filters", Ct);

        AssertProblem(response, HttpStatusCode.Forbidden);
    }

    /// <summary>For example Keycloak is still starting. The token may be right, so the log must name the real cause.</summary>
    [Fact]
    public async Task Log_says_when_the_keys_cannot_be_read()
    {
        var token = _login.CreateToken();
        var log = new RecordingLogger<LoginOptions>();
        await using var api = new ApiFactory(database.ConnectionString) { Login = new Uri("http://127.0.0.1:1/realm") }
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILogger<LoginOptions>>(log)));
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/filters", Ct);

        AssertProblem(response, HttpStatusCode.Unauthorized);
        var (level, text) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains("http://127.0.0.1:1/realm/.well-known/openid-configuration", text);
        Assert.DoesNotContain(token, text);
    }

    [Fact]
    public async Task Wrong_token_is_not_blamed_on_the_login_server()
    {
        var log = new RecordingLogger<LoginOptions>();
        await using var api = new ApiFactory(database.ConnectionString) { Login = _login.Address }
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILogger<LoginOptions>>(log)));
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _login.CreateToken(audience: "account"));

        using var response = await client.GetAsync("/filters", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public async Task Every_user_has_a_filter_of_their_own()
    {
        await SaveFilterAsync("first@example.com", threshold: 1);
        await SaveFilterAsync("second@example.com", threshold: 2);

        Assert.Equal(1, (await GetFilterAsync("first@example.com")).Threshold);
        Assert.Equal(2, (await GetFilterAsync("second@example.com")).Threshold);
    }

    /// <summary>So the filter and the scores are still there when the login is turned on.</summary>
    [Fact]
    public async Task Owner_finds_after_the_login_what_was_saved_without_it()
    {
        await using (var withoutLogin = new ApiFactory(database.ConnectionString) { TenantEmail = "owner@example.com" })
        {
            await SaveAsync(withoutLogin.CreateClient(), threshold: 7);
        }

        Assert.Equal(7, (await GetFilterAsync("Owner@Example.com")).Threshold);
    }

    [Theory]
    [InlineData("Login:Authority", "")]
    [InlineData("Login:Authority", "http://localhost/realm")]
    [InlineData("Login:MetadataAddress", "http://localhost/realm")]
    [InlineData("Login:Audience", "")]
    [InlineData("Tenant:Mode", "Several")]
    public async Task Unsafe_settings_stop_the_program_at_the_start(string name, string value)
    {
        await using var api = new ApiFactory(database.ConnectionString).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Tenant:Mode", "Multi");
            builder.UseSetting("Login:Authority", "https://example.com/realm");
            builder.UseSetting(name, value);
        });

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.True(error is OptionsValidationException or InvalidOperationException, error.GetType().Name);
        Assert.Contains(name, error.Message);
    }

    private Task SaveFilterAsync(string email, int threshold) => SaveAsync(_api.CreateClient(_login.CreateToken(email)), threshold);

    private static async Task SaveAsync(HttpClient client, int threshold)
    {
        var response = await client.PutAsJsonAsync(
            "/filters", new { threshold, keywords = new Dictionary<string, int> { [".NET"] = 10 } }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<FilterDetails> GetFilterAsync(string email) =>
        (await _api.CreateClient(_login.CreateToken(email)).GetFromJsonAsync<FilterDetails>("/filters", Ct))!;

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
