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
                "VacancyRadar.Matcher",
                "VacancyRadar.Notifier",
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
                "VacancyRadar.Collector",
                "VacancyRadar.Matcher",
                "VacancyRadar.Notifier")
            .GetResult();

        AssertSuccessful(result);
    }

    /// <summary>Services talk only through messages and the database, so each can be built and started alone.</summary>
    [Theory]
    [InlineData("VacancyRadar.Api")]
    [InlineData("VacancyRadar.Collector")]
    [InlineData("VacancyRadar.Matcher")]
    [InlineData("VacancyRadar.Notifier")]
    public void Services_do_not_depend_on_each_other(string service)
    {
        string[] services = ["VacancyRadar.Api", "VacancyRadar.Collector", "VacancyRadar.Matcher", "VacancyRadar.Notifier"];

        var result = Types.InAssembly(Assembly.Load(service))
            .ShouldNot()
            .HaveDependencyOnAny(services.Where(other => other != service).ToArray())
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
