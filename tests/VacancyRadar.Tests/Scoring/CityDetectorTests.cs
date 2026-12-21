using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Tests.Scoring;

public sealed class CityDetectorTests
{
    [Theory]
    [InlineData("Office in Kyiv", "Kyiv")]
    [InlineData("KIEV", "Kyiv")]
    [InlineData("м. Київ", "Kyiv")]
    [InlineData("офіс у центрі Києва", "Kyiv")]
    [InlineData("в Киеве", "Kyiv")]
    [InlineData("у Львові", "Lviv")]
    [InlineData("во Львове", "Lviv")]
    [InlineData("Харків", "Kharkiv")]
    [InlineData("в Одесі", "Odesa")]
    [InlineData("в Одессе", "Odesa")]
    [InlineData("у Дніпрі", "Dnipro")]
    [InlineData("Днепр", "Dnipro")]
    [InlineData("Vinnytsia", "Vinnytsia")]
    [InlineData("у Вінниці", "Vinnytsia")]
    [InlineData("Запоріжжя", "Zaporizhzhia")]
    [InlineData("в Івано-Франківську", "Ivano-Frankivsk")]
    [InlineData("у Тернополі", "Ternopil")]
    [InlineData("у Чернівцях", "Chernivtsi")]
    [InlineData("в Ужгороді", "Uzhhorod")]
    [InlineData("Луцьк", "Lutsk")]
    [InlineData("Житомир", "Zhytomyr")]
    [InlineData("у Полтаві", "Poltava")]
    [InlineData("Черкаси", "Cherkasy")]
    [InlineData("у Чернігові", "Chernihiv")]
    public void City_is_found_in_three_languages(string text, string expected) =>
        Assert.Equal([expected], CityDetector.Detect(text));

    [Theory]
    // Time zone, not a place.
    [InlineData("From 16:00 to 00:00 Kyiv time")]
    [InlineData("Дзвінки о 10:00 за Києвом")]
    [InlineData("Созвон в 10:00 по Киеву")]
    // Adjectives: a square and a metro station named after other cities.
    [InlineData("Одеська площа")]
    [InlineData("метро Чернігівська")]
    [InlineData("Any text")]
    public void Other_meanings_are_not_a_city(string text) => Assert.Empty(CityDetector.Detect(text));

    [Fact]
    public void All_named_cities_are_found() =>
        Assert.Equal(["Kyiv", "Lviv"], CityDetector.Detect("Offices in Lviv and Kyiv"));
}
