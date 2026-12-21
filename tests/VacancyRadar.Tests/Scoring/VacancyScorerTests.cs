using VacancyRadar.Core.Scoring;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Scoring;

public sealed class VacancyScorerTests
{
    private static readonly VacancyFilter Filter = new(
        Keywords: new Dictionary<string, int> { ["PostgreSQL"] = 5, ["C#"] = 10, ["Docker"] = 5 },
        StopWords: new Dictionary<string, int> { ["PHP"] = 20 },
        Threshold: 10);

    [Fact]
    public void Keywords_add_and_stop_words_subtract_points()
    {
        var score = VacancyScorer.Score(CreateVacancy("C# Developer", "PostgreSQL and some PHP."), Filter);

        Assert.Equal(-5, score.Points);
        Assert.False(score.Passed);
    }

    [Fact]
    public void Reasons_list_only_found_words_highest_points_first()
    {
        var score = VacancyScorer.Score(CreateVacancy("Developer", "PHP, PostgreSQL, Docker, C#"), Filter);

        Assert.Equal(
            [new ScoreReason("C#", 10), new("Docker", 5), new("PostgreSQL", 5), new("PHP", -20)],
            score.Reasons);
    }

    [Fact]
    public void Repeated_word_counts_once()
    {
        var score = VacancyScorer.Score(CreateVacancy("C# Developer", "C#, C# and c# again."), Filter);

        Assert.Equal(10, score.Points);
        Assert.Single(score.Reasons);
    }

    [Theory]
    [InlineData("C# Developer", "No other words.")]
    [InlineData("Developer", "We write C#.")]
    public void Title_and_description_count_the_same(string title, string description)
    {
        Assert.Equal(10, VacancyScorer.Score(CreateVacancy(title, description), Filter).Points);
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void Vacancy_passes_when_the_score_reaches_the_threshold(int threshold, bool passed)
    {
        var score = VacancyScorer.Score(CreateVacancy("C# Developer", ""), Filter with { Threshold = threshold });

        Assert.Equal(passed, score.Passed);
    }

    [Fact]
    public void Vacancy_without_any_word_gets_zero_and_no_reasons()
    {
        var score = VacancyScorer.Score(CreateVacancy("Accountant", "Reports."), Filter);

        Assert.Equal(0, score.Points);
        Assert.Empty(score.Reasons);
    }

    private static Vacancy CreateVacancy(string title, string description) =>
        TestVacancies.Create("1") with { Title = title, Description = description };
}
