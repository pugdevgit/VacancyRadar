using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Tests.Scoring;

public sealed class WordSearchTests
{
    [Theory]
    [InlineData("Java and Spring", "Java")]
    [InlineData("We need java.", "Java")]
    [InlineData("(Java)", "Java")]
    [InlineData("Senior C# Developer", "C#")]
    [InlineData("C#/.NET", "C#")]
    [InlineData("C#/.NET", ".NET")]
    [InlineData("ASP.NET Core", ".NET")]
    [InlineData("C and C++", "C")]
    [InlineData("C/C++", "C++")]
    [InlineData("SQL+NoSQL", "SQL")]
    [InlineData("Experience with ASP.NET Core is a plus", "asp.net core")]
    // Scoring words can be Ukrainian (TZ §5): "віддалено" means "remote".
    [InlineData("Віддалено або офіс", "віддалено")]
    // The first match is only a part of a word; the search must go on.
    [InlineData("JavaScript, Java", "Java")]
    public void Whole_word_is_found(string text, string word) => Assert.True(WordSearch.Contains(text, word));

    [Theory]
    [InlineData("JavaScript", "Java")]
    [InlineData("AngularJS", "Angular")]
    [InlineData("NoSQL", "SQL")]
    [InlineData("C# Developer", "C")]
    [InlineData("C++ Developer", "C")]
    [InlineData("English C1", "C")]
    [InlineData("internet", ".NET")]
    [InlineData("", "Java")]
    [InlineData("Any text", "")]
    [InlineData("Any text", " ")]
    public void Part_of_another_word_is_not_found(string text, string word) => Assert.False(WordSearch.Contains(text, word));
}
