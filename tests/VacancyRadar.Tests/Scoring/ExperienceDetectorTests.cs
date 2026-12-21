using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Tests.Scoring;

public sealed class ExperienceDetectorTests
{
    [Theory]
    [InlineData("5+ years of commercial experience", 5)]
    [InlineData("At least 2 years of .NET", 2)]
    [InlineData("4 years as a web developer", 4)]
    [InlineData("3 years commercial experience", 3)]
    [InlineData("3+ years' experience", 3)]
    [InlineData("Experience with .NET: 3+ years", 3)]
    // "Years of experience" and "years of development" in Ukrainian and Russian.
    [InlineData("від 3 років комерційного досвіду", 3)]
    [InlineData("2+ роки практичної розробки", 2)]
    [InlineData("Досвід роботи з .NET від 1 року", 1)]
    [InlineData("3-х років досвіду", 3)]
    [InlineData("от 4 лет опыта", 4)]
    [InlineData("Опыт работы от 2 лет", 2)]
    public void Required_years_are_found(string text, int expected) =>
        Assert.Equal(expected, ExperienceDetector.Detect(text));

    [Theory]
    [InlineData("7 to 10 years of professional experience", 7)]
    [InlineData("5 - 8+ years of backend development", 5)]
    [InlineData("3–5 років досвіду", 3)]
    [InlineData("Experience: 2-4 years", 2)]
    public void Lower_number_of_a_range_is_taken(string text, int expected) =>
        Assert.Equal(expected, ExperienceDetector.Detect(text));

    [Fact]
    public void Largest_of_several_requirements_is_taken() =>
        Assert.Equal(5, ExperienceDetector.Detect("2+ years of Azure.\n5+ years of experience, including 3 years as a lead"));

    [Theory]
    [InlineData("We have been on the market for over 20 years. We are engineers")]
    [InlineData("An average employee tenure of 5+ years.")]
    [InlineData("A company with 20 years of experience")]
    [InlineData("10 years of history")]
    [InlineData("Gain experience with us. For 10 years we have been growing")]
    // "The company has worked with data for over 50 years", "from 18 years of age".
    [InlineData("Компанія понад 50 років працює з даними")]
    [InlineData("Вік від 18 років")]
    [InlineData("6+ months of experience")]
    [InlineData("")]
    public void Other_years_are_not_a_requirement(string text) => Assert.Null(ExperienceDetector.Detect(text));
}
