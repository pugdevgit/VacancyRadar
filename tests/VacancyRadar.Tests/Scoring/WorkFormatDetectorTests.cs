using VacancyRadar.Core.Scoring;
using static VacancyRadar.Core.Scoring.WorkFormat;

namespace VacancyRadar.Tests.Scoring;

public sealed class WorkFormatDetectorTests
{
    [Theory]
    [InlineData("Fully remote position", Remote)]
    [InlineData("You can work remotely", Remote)]
    [InlineData("Working from home", Remote)]
    // "Remote" in Ukrainian and Russian, with different endings.
    [InlineData("Працюємо віддалено", Remote)]
    [InlineData("Віддалений формат", Remote)]
    [InlineData("Дистанційна робота", Remote)]
    [InlineData("Удалённая работа", Remote)]
    [InlineData("Работаем удаленно", Remote)]
    [InlineData("Дистанционная работа", Remote)]
    [InlineData("Lviv | Hybrid", Hybrid)]
    // "Hybrid format" in Ukrainian and Russian.
    [InlineData("Гібридний формат", Hybrid)]
    [InlineData("Гибридный формат", Hybrid)]
    [InlineData("We work in an office format", Office)]
    [InlineData("Office-based role", Office)]
    [InlineData("On-site work", Office)]
    [InlineData("You will work in our new and quiet office", Office)]
    // "Office work" and "work in the office" in Ukrainian and Russian.
    [InlineData("Офісний формат", Office)]
    [InlineData("Робота в офісі", Office)]
    [InlineData("Работа в офисе", Office)]
    public void One_format_is_found(string text, WorkFormat expected) =>
        Assert.Equal([expected], WorkFormatDetector.Detect(text));

    [Theory]
    [InlineData("Free lunches at the office")]
    [InlineData("Home office budget")]
    [InlineData("Comfortable office near the metro")]
    [InlineData("Azure hybrid cloud")]
    [InlineData("Remote procedure calls and remote servers")]
    [InlineData("An on-site interview")]
    // "Remote server" and "hybrid infrastructure" in Ukrainian and Russian.
    [InlineData("Віддалений сервер")]
    [InlineData("Удалённый доступ")]
    [InlineData("Гібридна інфраструктура")]
    [InlineData("Гибридное облако")]
    [InlineData("")]
    public void Unclear_words_are_not_a_format(string text) => Assert.Empty(WorkFormatDetector.Detect(text));

    [Fact]
    public void All_named_formats_are_found() =>
        Assert.Equal([Remote, Hybrid], WorkFormatDetector.Detect("Hybrid or remote work"));

    [Fact]
    public void Office_with_work_at_home_is_also_hybrid() =>
        Assert.Equal([Remote, Hybrid, Office], WorkFormatDetector.Detect("We combine work in our office with work at home"));
}
