using VacancyRadar.Core.Scoring;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Scoring;

public sealed class RequirementTests
{
    private static readonly VacancyFilter AnyVacancy = new(
        Keywords: new Dictionary<string, int> { ["C#"] = 10 },
        StopWords: new Dictionary<string, int>(),
        Threshold: 0);

    [Theory]
    [InlineData("Fully remote", RequirementResult.Met, "Remote", true)]
    [InlineData("Hybrid or remote work", RequirementResult.Met, "Remote, Hybrid", true)]
    [InlineData("Hybrid format", RequirementResult.Violated, "Hybrid", false)]
    [InlineData("No format here", RequirementResult.Unknown, null, true)]
    public void Work_format_rejects_only_a_clear_mismatch(
        string description, RequirementResult result, string? found, bool passed)
    {
        var score = Score(description, AnyVacancy with { WorkFormat = WorkFormat.Remote });

        Assert.Equal([new RequirementCheck(Requirement.WorkFormat, result, found)], score.Requirements);
        Assert.Equal(passed, score.Passed);
    }

    [Theory]
    [InlineData("Office in Kyiv", RequirementResult.Met, "Kyiv", true)]
    [InlineData("Offices in Lviv and Kyiv", RequirementResult.Met, "Kyiv, Lviv", true)]
    [InlineData("Office in Lviv", RequirementResult.Violated, "Lviv", false)]
    [InlineData("No city here", RequirementResult.Unknown, null, true)]
    public void City_rejects_only_a_clear_mismatch(
        string description, RequirementResult result, string? found, bool passed)
    {
        // "Київ" is Kyiv: the filter and the vacancy may use different languages.
        var score = Score(description, AnyVacancy with { City = " Київ " });

        Assert.Equal([new RequirementCheck(Requirement.City, result, found)], score.Requirements);
        Assert.Equal(passed, score.Passed);
    }

    [Theory]
    [InlineData("Office in Bila Tserkva", RequirementResult.Met)]
    [InlineData("Office in Lviv", RequirementResult.Violated)]
    [InlineData("No city here", RequirementResult.Unknown)]
    public void City_outside_the_list_is_searched_for_as_written(string description, RequirementResult result)
    {
        var score = Score(description, AnyVacancy with { City = "Bila Tserkva" });

        Assert.Equal(result, Assert.Single(score.Requirements).Result);
    }

    [Theory]
    [InlineData(WorkFormat.Remote, "Remote, the company is in Lviv", true)]
    [InlineData(WorkFormat.Remote, "The company is in Lviv", true)]
    [InlineData(null, "Remote, the company is in Lviv", true)]
    [InlineData(null, "The company is in Lviv", false)]
    [InlineData(WorkFormat.Office, "Remote or office-based, Lviv", false)]
    [InlineData(WorkFormat.Hybrid, "Hybrid, Lviv", false)]
    public void City_does_not_matter_when_remote_work_suits_the_user(
        WorkFormat? wanted, string description, bool passed)
    {
        var score = Score(description, AnyVacancy with { WorkFormat = wanted, City = "Kyiv" });

        Assert.Equal(passed, score.Passed);
    }

    [Theory]
    [InlineData("English: B1", RequirementResult.Met, "B1")]
    [InlineData("English: B2", RequirementResult.Met, "B2")]
    [InlineData("English: C1", RequirementResult.AsksForMore, "C1")]
    [InlineData("Good English", RequirementResult.Unknown, null)]
    public void English_is_flagged_but_never_rejects(string description, RequirementResult result, string? found)
    {
        var score = Score(description, AnyVacancy with { EnglishLevel = EnglishLevel.B2 });

        Assert.Equal([new RequirementCheck(Requirement.English, result, found)], score.Requirements);
        Assert.True(score.Passed);
    }

    [Theory]
    [InlineData("2 years of experience", RequirementResult.Met, "2")]
    [InlineData("3 years of experience", RequirementResult.Met, "3")]
    [InlineData("5 years of experience", RequirementResult.AsksForMore, "5")]
    [InlineData("No years here", RequirementResult.Unknown, null)]
    public void Experience_is_flagged_but_never_rejects(string description, RequirementResult result, string? found)
    {
        var score = Score(description, AnyVacancy with { ExperienceYears = 3 });

        Assert.Equal([new RequirementCheck(Requirement.Experience, result, found)], score.Requirements);
        Assert.True(score.Passed);
    }

    [Fact]
    public void Requirements_do_not_change_the_points()
    {
        var score = Score("C#, office-based", AnyVacancy with { WorkFormat = WorkFormat.Remote });

        Assert.Equal(10, score.Points);
        Assert.False(score.Passed);
    }

    [Fact]
    public void Met_requirements_do_not_replace_the_threshold()
    {
        var score = Score("Fully remote", AnyVacancy with { WorkFormat = WorkFormat.Remote, Threshold = 10 });

        Assert.False(score.Passed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Requirements_that_are_not_set_are_not_checked(string? city)
    {
        Assert.Empty(Score("Hybrid, Lviv", AnyVacancy with { City = city }).Requirements);
    }

    [Fact]
    public void Title_and_location_are_searched_too()
    {
        var vacancy = TestVacancies.Create("1") with { Title = "Developer, Lviv", Location = "Hybrid", Description = "" };

        var score = VacancyScorer.Score(vacancy, AnyVacancy with { WorkFormat = WorkFormat.Hybrid, City = "Lviv" });

        Assert.All(score.Requirements, check => Assert.Equal(RequirementResult.Met, check.Result));
        Assert.Equal(2, score.Requirements.Count);
    }

    private static VacancyScore Score(string description, VacancyFilter filter) =>
        VacancyScorer.Score(
            TestVacancies.Create("1") with { Title = "Developer", Location = null, Description = description },
            filter);
}
