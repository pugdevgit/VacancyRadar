using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Tests.Notifications;

public class VacancyEmailTests
{
    private static readonly SuitableVacancy Full = new(
        1, "Fictional .NET Developer", "Example Company", "Lviv", "$1000-2000",
        new Uri("https://example.test/jobs/1/?a=1&b=2"), 7,
        [new ScoreReason(".NET", 10), new ScoreReason("PHP", -3)],
        [
            new RequirementCheck(Requirement.WorkFormat, RequirementResult.Met, "Remote"),
            new RequirementCheck(Requirement.English, RequirementResult.AsksForMore, "C1"),
            new RequirementCheck(Requirement.Experience, RequirementResult.AsksForMore, "5"),
        ]);

    [Fact]
    public void Text_shows_everything_about_a_vacancy()
    {
        var email = Create(Full);

        Assert.Equal("user@example.com", email.To);
        Assert.Equal("VacancyRadar: 1 new vacancy", email.Subject);
        Assert.Equal(
            """
            1 new vacancy

            Fictional .NET Developer
            Example Company · Lviv · $1000-2000
            7 points: .NET +10, PHP -3
            Note: asks for English C1; asks for 5+ years of experience
            https://example.test/jobs/1/?a=1&b=2

            """.ReplaceLineEndings("\n"),
            email.Text);
    }

    [Fact]
    public void Missing_facts_and_met_requirements_leave_no_empty_lines()
    {
        var email = Create(Full with
        {
            Company = null, Location = " ", Salary = null,
            Requirements = [new RequirementCheck(Requirement.WorkFormat, RequirementResult.Met, "Remote")],
        });

        Assert.Equal(
            """
            1 new vacancy

            Fictional .NET Developer
            7 points: .NET +10, PHP -3
            https://example.test/jobs/1/?a=1&b=2

            """.ReplaceLineEndings("\n"),
            email.Text);
        Assert.DoesNotContain("Note", email.Html);
    }

    [Theory]
    [InlineData(Requirement.WorkFormat, "work format is not stated")]
    [InlineData(Requirement.City, "city is not stated")]
    [InlineData(Requirement.English, "English level is not stated")]
    [InlineData(Requirement.Experience, "experience is not stated")]
    public void Unknown_requirement_is_flagged(Requirement requirement, string flag)
    {
        var email = Create(Full with
        {
            Requirements = [new RequirementCheck(requirement, RequirementResult.Unknown, null)],
        });

        Assert.Contains($"Note: {flag}\n", email.Text);
        Assert.Contains($"Note: {flag}<", email.Html);
    }

    [Fact]
    public void Several_vacancies_come_in_one_email_in_the_given_order()
    {
        var email = Create(Full with { Title = "First" }, Full with { Title = "Second" });

        Assert.Equal("VacancyRadar: 2 new vacancies", email.Subject);
        Assert.True(email.Text.IndexOf("First", StringComparison.Ordinal) < email.Text.IndexOf("Second", StringComparison.Ordinal));
        Assert.True(email.Html.IndexOf("First", StringComparison.Ordinal) < email.Html.IndexOf("Second", StringComparison.Ordinal));
    }

    /// <summary>The text of a vacancy comes from another site and must not become markup in the email.</summary>
    [Fact]
    public void Html_from_a_vacancy_is_shown_as_text()
    {
        var email = Create(Full with
        {
            Title = "<script>alert(1)</script>",
            Company = "A <b>& B",
            Reasons = [new ScoreReason("<i>", 1)],
            Requirements = [new RequirementCheck(Requirement.English, RequirementResult.AsksForMore, "<u>")],
        });

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", email.Html);
        Assert.Contains("A &lt;b&gt;&amp; B", email.Html);
        Assert.DoesNotContain("<script>", email.Html);
        Assert.DoesNotContain("<i> +1", email.Html);
        Assert.DoesNotContain("<u>", email.Html);
        Assert.Contains("href=\"https://example.test/jobs/1/?a=1&amp;b=2\"", email.Html);
    }

    private static EmailMessage Create(params SuitableVacancy[] vacancies) =>
        VacancyEmail.Create(new UnsentVacancies(1, "user@example.com", vacancies));
}
