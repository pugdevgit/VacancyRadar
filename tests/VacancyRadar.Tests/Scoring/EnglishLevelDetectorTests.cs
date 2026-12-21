using VacancyRadar.Core.Scoring;
using static VacancyRadar.Core.Scoring.EnglishLevel;

namespace VacancyRadar.Tests.Scoring;

public sealed class EnglishLevelDetectorTests
{
    [Theory]
    [InlineData("English: B2 or higher", B2)]
    [InlineData("English: C1 Advanced", C1)]
    [InlineData("Good English communication skills (B2+)", B2)]
    [InlineData("English - A2", A2)]
    [InlineData("Pre-Intermediate English", A2)]
    [InlineData("Intermediate English", B1)]
    [InlineData("English level: Upper-Intermediate.", B2)]
    [InlineData("Upper intermediate level of English", B2)]
    [InlineData("Advanced English", C1)]
    [InlineData("English level: Advanced", C1)]
    [InlineData("Fluent in English", C1)]
    // "English" and "above the average" in Ukrainian and Russian.
    [InlineData("Англійська мова на рівні Intermediate", B1)]
    [InlineData("Рівень англійської вище середнього", B2)]
    [InlineData("Английский выше среднего", B2)]
    // The letter is Cyrillic here.
    [InlineData("Англійська: В2", B2)]
    public void Level_next_to_english_is_found(string text, EnglishLevel expected) =>
        Assert.Equal(expected, EnglishLevelDetector.Detect(text));

    [Theory]
    [InlineData("English: B1/B2")]
    [InlineData("English at B1+/B2 level")]
    [InlineData("English: from Intermediate to Upper-Intermediate")]
    public void Lowest_of_several_levels_is_taken(string text) =>
        Assert.Equal(B1, EnglishLevelDetector.Detect(text));

    [Theory]
    [InlineData("Strong written and spoken English")]
    [InlineData("SAP B1 and good English")]
    [InlineData("Experience with SAP B1.\nGood English")]
    [InlineData("Level C1 of the building. English is used daily")]
    [InlineData("Good English and advanced SQL")]
    [InlineData("English for B2B clients")]
    [InlineData("English lessons from the Intermediate level")]
    [InlineData("Курси англійської, Intermediate")]
    [InlineData("Intermediate knowledge of SQL")]
    [InlineData("")]
    public void Unclear_level_is_not_guessed(string text) => Assert.Null(EnglishLevelDetector.Detect(text));

    [Fact]
    public void Mention_without_a_level_does_not_hide_a_later_one() =>
        Assert.Equal(C1, EnglishLevelDetector.Detect("Strong written and spoken English.\nLanguages:\nEnglish: C1"));
}
