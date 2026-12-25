using System.Net;
using System.Net.Http.Json;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// Two users of the Api with a login: whatever one of them saves, every address gives the other the same answer as before.
/// The addresses come from the running program, so a new endpoint that forgets whose data it shows fails here.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class SeparateDataTests(PostgresFixture database) : IAsyncLifetime
{
    private const string VacancyId = "1";

    private FakeLoginServer _login = null!;
    private ApiFactory _api = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        _login = await FakeLoginServer.StartAsync();
        _api = new ApiFactory(database.ConnectionString) { Login = _login.Address };
        await _api.SeedAsync(TestVacancies.Many(2));
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _login.DisposeAsync();
    }

    [Fact]
    public async Task What_one_user_saves_changes_nothing_for_another()
    {
        var (first, second) = (CreateClient("first@example.com"), CreateClient("second@example.com"));
        await SaveEverythingAsync(second, "second");
        var before = await ReadEverythingAsync(second);

        await SaveEverythingAsync(first, "first");

        Assert.Equal(before, await ReadEverythingAsync(second));
        // The comparison means something only if these answers do show what was saved.
        var own = await ReadEverythingAsync(first);
        Assert.Equal(["/applications", "/filters"], own.Where(answer => answer.Value.Contains("note of first")
            || answer.Value.Contains("city of first")).Select(answer => answer.Key));
    }

    [Fact]
    public async Task New_user_sees_nothing_of_the_others()
    {
        await SaveEverythingAsync(CreateClient("first@example.com"), "first");
        var newcomer = CreateClient("new@example.com");

        Assert.Equal(HttpStatusCode.NotFound, (await newcomer.GetAsync("/filters", Ct)).StatusCode);
        Assert.Equal("""{"items":[]}""", await newcomer.GetStringAsync("/applications", Ct));
        Assert.Equal("""{"items":[]}""", await newcomer.GetStringAsync("/applications?status=applied", Ct));
    }

    private HttpClient CreateClient(string email) => _api.CreateClient(_login.CreateToken(email));

    /// <summary>Uses every address that writes, with values that name the user.</summary>
    private async Task SaveEverythingAsync(HttpClient client, string user)
    {
        // A new address that writes must be added here: a test cannot guess what to send to it.
        Assert.Equal(
            [("PUT", $"/applications/{VacancyId}"), ("PUT", "/filters")],
            _api.ListAddresses(VacancyId).Where(address => address.Method != "GET").Order());

        (await client.PutAsJsonAsync(
            $"/applications/{VacancyId}", new { status = "applied", note = $"note of {user}" }, Ct)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(
            "/filters", new { threshold = 1, city = $"city of {user}", keywords = new Dictionary<string, int> { [user] = 10 } },
            Ct)).EnsureSuccessStatusCode();
    }

    private async Task<SortedDictionary<string, string>> ReadEverythingAsync(HttpClient client)
    {
        var answers = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (_, path) in _api.ListAddresses(VacancyId).Where(address => address.Method == "GET"))
        {
            // An error page would be the same for everybody and hide what the address shows.
            using var response = await client.GetAsync(path, Ct);
            Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode}");
            answers.Add(path, await response.Content.ReadAsStringAsync(Ct));
        }

        return answers;
    }
}
