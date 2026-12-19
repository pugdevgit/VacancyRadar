using System.Net;
using static VacancyRadar.Tests.Api.ApiResponses;

namespace VacancyRadar.Tests.Api;

/// <summary>Errors are Problem Details (TZ §8). These tests need no database.</summary>
public sealed class ErrorHandlingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unhandled_error_returns_500_problem_details_without_internals()
    {
        await using var api = new ApiFactory(ApiFactory.UnreachableDatabase);

        var response = await api.CreateClient().GetAsync("/vacancies", Ct);

        AssertProblem(response, HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("Npgsql", body);
        Assert.DoesNotContain("127.0.0.1", body);
        Assert.DoesNotContain(" at ", body);
    }

    [Fact]
    public async Task Unknown_route_returns_404_problem_details()
    {
        await using var api = new ApiFactory(ApiFactory.UnreachableDatabase);

        var response = await api.CreateClient().GetAsync("/no-such-route", Ct);

        AssertProblem(response, HttpStatusCode.NotFound);
    }
}
