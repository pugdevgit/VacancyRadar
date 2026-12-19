using System.Net;

namespace VacancyRadar.Tests.Api;

internal static class ApiResponses
{
    public const string ProblemJson = "application/problem+json";

    public static void AssertProblem(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
    }
}
