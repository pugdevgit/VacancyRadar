using System.Net;
using Microsoft.Extensions.Options;
using VacancyRadar.Tests.Support.Database;
using static VacancyRadar.Tests.Api.ApiResponses;
using static VacancyRadar.Tests.Support.Eventually;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// The limit comes back while a test runs, one request per second. So the tests send until a refusal comes
/// instead of counting exactly: this does not depend on the speed of the computer.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class RateLimitTests(PostgresFixture database) : IAsyncLifetime
{
    private const int Burst = 10;

    private FakeLoginServer _login = null!;
    private ApiFactory _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        _login = await FakeLoginServer.StartAsync();
        _api = new ApiFactory(database.ConnectionString) { Login = _login.Address, Burst = Burst };
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _login.DisposeAsync();
    }

    [Fact]
    public async Task Too_many_requests_are_refused_until_some_time_passes()
    {
        await using var api = new ApiFactory(database.ConnectionString) { Burst = Burst };
        var client = api.CreateClient();

        var (accepted, refusal) = await UseUpAsync(client);

        Assert.True(accepted >= Burst, $"Only {accepted} requests were accepted.");
        AssertProblem(refusal, HttpStatusCode.TooManyRequests);
        Assert.Equal(TimeSpan.FromSeconds(1), refusal.Headers.RetryAfter?.Delta);
        await UntilAsync(async () => await GetStatusAsync(client) == HttpStatusCode.OK);
    }

    [Fact]
    public async Task One_user_does_not_use_up_the_limit_of_another()
    {
        await UseUpAsync(CreateClient("first@example.com"));

        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(CreateClient("second@example.com")));
    }

    /// <summary>The Api also takes both spellings for one user.</summary>
    [Fact]
    public async Task Other_spelling_of_the_email_gives_no_second_limit()
    {
        HttpClient[] clients = [CreateClient("user@example.com"), CreateClient("USER@example.com")];
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 2 * Burst; i++)
        {
            answers.Add(await GetStatusAsync(clients[i % 2]));
        }

        Assert.Contains(HttpStatusCode.TooManyRequests, answers);
    }

    /// <summary>All of them come from the same address, and somebody may know the email of the user.</summary>
    [Theory]
    [InlineData("no token")]
    [InlineData("wrong token")]
    [InlineData("email not confirmed")]
    public async Task Strangers_are_limited_but_do_not_disturb_a_user(string who)
    {
        var stranger = who switch
        {
            "no token" => _api.CreateClient(),
            "wrong token" => _api.CreateClient(_login.CreateToken(audience: "account")),
            _ => _api.CreateClient(_login.CreateToken(verified: false)),
        };

        var (accepted, _) = await UseUpAsync(stranger);

        Assert.True(accepted >= Burst, $"Only {accepted} requests were accepted.");
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(CreateClient("user@example.com")));
    }

    /// <summary>Otherwise Docker or Kubernetes would restart a healthy Api because it is busy.</summary>
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task Health_check_has_no_limit(string path)
    {
        var client = _api.CreateClient();
        await UseUpAsync(client);

        for (var i = 0; i < 2 * Burst; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, path));
        }
    }

    [Theory]
    [InlineData("RateLimit:Burst")]
    [InlineData("RateLimit:PerSecond")]
    public async Task Limit_of_zero_stops_the_program_at_the_start(string name)
    {
        await using var api = new ApiFactory(database.ConnectionString)
            .WithWebHostBuilder(builder => builder.UseSetting(name, "0"));

        Assert.Contains(name, Assert.Throws<OptionsValidationException>(() => api.CreateClient()).Message);
    }

    private HttpClient CreateClient(string email) => _api.CreateClient(_login.CreateToken(email));

    private static async Task<HttpStatusCode> GetStatusAsync(HttpClient client, string path = "/vacancies")
    {
        using var response = await client.GetAsync(path, Ct);
        return response.StatusCode;
    }

    /// <summary>Sends requests until one is refused because there were too many.</summary>
    private static async Task<(int Accepted, HttpResponseMessage Refusal)> UseUpAsync(HttpClient client)
    {
        for (var accepted = 0; accepted < 20 * Burst; accepted++)
        {
            var response = await client.GetAsync("/vacancies", Ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return (accepted, response);
            }

            response.Dispose();
        }

        throw new InvalidOperationException("No request was refused.");
    }
}
