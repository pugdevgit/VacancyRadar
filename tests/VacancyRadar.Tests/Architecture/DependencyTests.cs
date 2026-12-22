using System.Reflection;
using NetArchTest.Rules;
using ArchTestResult = NetArchTest.Rules.TestResult;

namespace VacancyRadar.Tests.Architecture;

/// <summary>
/// Dependencies point inward (TZ §4): Core knows nothing about other projects or infrastructure libraries,
/// and Infrastructure knows nothing about the services that use it.
/// </summary>
public class DependencyTests
{
    private const string CoreAssembly = "VacancyRadar.Core";
    private const string InfrastructureAssembly = "VacancyRadar.Infrastructure";

    [Fact]
    public void Core_does_not_depend_on_other_projects_or_infrastructure_libraries()
    {
        var result = Types.InAssembly(Assembly.Load(CoreAssembly))
            .ShouldNot()
            .HaveDependencyOnAny(
                "VacancyRadar.Infrastructure",
                "VacancyRadar.Api",
                "VacancyRadar.Collector",
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Dapper",
                "Microsoft.AspNetCore",
                "System.Net.Http",
                "AngleSharp",
                "MailKit",
                "MimeKit",
                "RabbitMQ.Client")
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_services()
    {
        var result = Types.InAssembly(Assembly.Load(InfrastructureAssembly))
            .ShouldNot()
            .HaveDependencyOnAny(
                "VacancyRadar.Api",
                "VacancyRadar.Collector")
            .GetResult();

        AssertSuccessful(result);
    }

    /// <summary>
    /// Fails with the names of the offending types, not just "expected true".
    /// </summary>
    private static void AssertSuccessful(ArchTestResult result)
    {
        var failingTypes = result.FailingTypeNames ?? [];

        Assert.True(result.IsSuccessful, $"Forbidden dependencies in: {string.Join(", ", failingTypes)}");
    }
}
