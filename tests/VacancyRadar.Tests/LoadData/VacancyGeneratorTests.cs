using VacancyRadar.Core.Vacancies;
using VacancyRadar.LoadData;

namespace VacancyRadar.Tests.LoadData;

/// <summary>Measurements are only as honest as the data, so the shape of the fictional vacancies is checked too.</summary>
public class VacancyGeneratorTests
{
    private static readonly Vacancy[] Many = VacancyGenerator.Create(3000).ToArray();

    [Fact]
    public void Same_count_gives_the_same_vacancies() =>
        Assert.Equal(Many, VacancyGenerator.Create(3000));

    [Fact]
    public void Vacancies_are_unique_and_go_from_old_to_new_for_two_years()
    {
        Assert.Equal(Many.Length, Many.DistinctBy(v => (v.Source, v.ExternalId)).Count());
        Assert.Equal(Many.Order(Comparer<Vacancy>.Create((a, b) => a.PublishedAt.CompareTo(b.PublishedAt))), Many);
        Assert.InRange((Many[^1].PublishedAt - Many[0].PublishedAt).TotalDays, 700, 760);
    }

    [Fact]
    public void Texts_have_the_languages_and_lengths_of_real_ones()
    {
        var ukrainian = Many.Count(v => v.Description.Contains('і'));
        var english = Many.Count(v => !v.Description.Any(c => c is >= 'а' and <= 'я'));
        var lengths = Many.Select(v => v.Description.Length).Order().ToArray();

        Assert.InRange(ukrainian, 1500, 1740);
        Assert.InRange(english, 1170, 1410);
        Assert.InRange(lengths[lengths.Length / 2], 2500, 3100);
        Assert.InRange(lengths[0], 600, 1000);
        Assert.All(Many, v => Assert.DoesNotContain('{', v.Description));
    }

    /// <summary>Search is measured with both: a common word gives thousands of rows to sort, a rare one a few.</summary>
    [Theory]
    [InlineData(".NET", 2000, 3000)]
    [InlineData("Prolog", 1, 200)]
    public void Words_are_common_and_rare(string word, int min, int max) =>
        Assert.InRange(Many.Count(v => v.Description.Contains(word)), min, max);

    [Fact]
    public void Djinni_leaves_out_the_fields_that_its_feed_does_not_have()
    {
        var bySource = Many.ToLookup(v => v.Source);

        Assert.All(bySource[VacancySources.Djinni], v => Assert.Equal((null, null, null), (v.Company, v.Location, v.Salary)));
        Assert.All(bySource[VacancySources.Dou], v => Assert.NotNull(v.Company));
        Assert.Contains(bySource[VacancySources.Dou], v => v.Salary is not null);
        Assert.Contains(bySource[VacancySources.Dou], v => v.Salary is null);
    }
}
