using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// The OpenAPI description (TZ §8). Only facts that clients rely on are checked, not the whole document:
/// a full snapshot would break on every formatting change of the generator. These tests need no database.
/// </summary>
public sealed class OpenApiTests : IAsyncLifetime
{
    private const string DocumentPath = "/openapi/v1.json";

    private readonly ApiFactory _development = new(ApiFactory.UnreachableDatabase, "Development");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _development.DisposeAsync();

    [Fact]
    public async Task Only_client_endpoints_are_described()
    {
        var paths = (await GetDocumentAsync()).GetProperty("paths");

        Assert.Equal(["/applications", "/applications/{vacancyId}", "/filters", "/vacancies", "/vacancies/{id}"], paths.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task Limit_is_optional_with_its_range_and_default()
    {
        var limit = GetOperation(await GetDocumentAsync(), "/vacancies")
            .GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "limit");

        Assert.False(limit.TryGetProperty("required", out var required) && required.GetBoolean());
        var schema = limit.GetProperty("schema");
        Assert.Equal(1, schema.GetProperty("minimum").GetInt32());
        Assert.Equal(100, schema.GetProperty("maximum").GetInt32());
        Assert.Equal(20, schema.GetProperty("default").GetInt32());
    }

    [Theory]
    [InlineData("get", "/vacancies", "400")]
    [InlineData("get", "/vacancies/{id}", "400")]
    [InlineData("get", "/vacancies/{id}", "404")]
    [InlineData("get", "/filters", "404")]
    [InlineData("put", "/filters", "400")]
    [InlineData("get", "/applications", "400")]
    [InlineData("put", "/applications/{vacancyId}", "400")]
    [InlineData("put", "/applications/{vacancyId}", "404")]
    public async Task Errors_are_described_as_problem_details(string method, string path, string status)
    {
        var content = GetOperation(await GetDocumentAsync(), path, method)
            .GetProperty("responses").GetProperty(status).GetProperty("content");

        Assert.Equal([ApiResponses.ProblemJson], content.EnumerateObject().Select(c => c.Name));
    }

    [Fact]
    public async Task Saving_a_filter_answers_only_204_and_requires_the_threshold()
    {
        var document = await GetDocumentAsync();

        var responses = GetOperation(document, "/filters", "put").GetProperty("responses");
        // 401 is described also without a login, although it cannot happen then.
        Assert.Equal(["204", "400", "401"], responses.EnumerateObject().Select(r => r.Name).Order());
        var required = document.GetProperty("components").GetProperty("schemas")
            .GetProperty("PutFilterRequest").GetProperty("required");
        Assert.Equal(["threshold"], required.EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Vacancy_id_of_an_application_is_described_only_in_the_address()
    {
        var document = await GetDocumentAsync();

        var parameter = Assert.Single(GetOperation(document, "/applications/{vacancyId}", "put")
            .GetProperty("parameters").EnumerateArray());
        Assert.Equal("path", parameter.GetProperty("in").GetString());
        var body = document.GetProperty("components").GetProperty("schemas").GetProperty("PutApplicationRequest");
        Assert.Equal(["note", "status"], body.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(["status"], body.GetProperty("required").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Login_is_offered_only_when_the_api_asks_for_it()
    {
        var realm = new Uri("http://localhost:1/realms/test");
        await using var withLogin = new ApiFactory(ApiFactory.UnreachableDatabase, "Development") { Login = realm };

        var document = await withLogin.CreateClient().GetFromJsonAsync<JsonElement>(DocumentPath, Ct);
        var flow = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Keycloak")
            .GetProperty("flows").GetProperty("authorizationCode");
        Assert.Equal($"{realm}/protocol/openid-connect/auth", flow.GetProperty("authorizationUrl").GetString());
        Assert.Equal($"{realm}/protocol/openid-connect/token", flow.GetProperty("tokenUrl").GetString());
        Assert.True(GetOperation(document, "/filters").TryGetProperty("security", out _));
        var settings = await withLogin.CreateClient().GetStringAsync("/swagger/index.js", Ct);
        Assert.Contains("vacancyradar-web", settings);

        var withoutLogin = await GetDocumentAsync();
        Assert.False(withoutLogin.GetProperty("components").TryGetProperty("securitySchemes", out _));
        Assert.False(GetOperation(withoutLogin, "/filters").TryGetProperty("security", out _));
    }

    /// <summary>XML comments become public text, so notes for developers must stay in ordinary comments.</summary>
    [Fact]
    public async Task Description_has_no_internal_notes()
    {
        var document = await _development.CreateClient().GetStringAsync(DocumentPath, Ct);

        Assert.DoesNotContain("TZ", document);
        Assert.DoesNotContain("stage", document, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("slice", document, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Swagger_ui_shows_the_description_in_development()
    {
        var client = _development.CreateClient();

        var page = await client.GetAsync("/swagger/index.html", Ct);
        var settings = await client.GetStringAsync("/swagger/index.js", Ct);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains(DocumentPath, settings);
    }

    [Theory]
    [InlineData(DocumentPath)]
    [InlineData("/swagger")]
    [InlineData("/swagger/index.html")]
    public async Task Nothing_is_published_in_production(string path)
    {
        await using var production = new ApiFactory(ApiFactory.UnreachableDatabase);

        var response = await production.CreateClient().GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Production", "true", HttpStatusCode.OK)]
    [InlineData("Development", "false", HttpStatusCode.NotFound)]
    public async Task Setting_decides_whether_the_description_is_published(string environment, string enabled, HttpStatusCode expected)
    {
        await using var api = new ApiFactory(ApiFactory.UnreachableDatabase, environment);
        var client = api.WithWebHostBuilder(builder => builder.UseSetting("Swagger:Enabled", enabled)).CreateClient();

        Assert.Equal(expected, (await client.GetAsync(DocumentPath, Ct)).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/swagger/index.html", Ct)).StatusCode);
    }

    private Task<JsonElement> GetDocumentAsync() =>
        _development.CreateClient().GetFromJsonAsync<JsonElement>(DocumentPath, Ct);

    private static JsonElement GetOperation(JsonElement document, string path, string method = "get") =>
        document.GetProperty("paths").GetProperty(path).GetProperty(method);
}
