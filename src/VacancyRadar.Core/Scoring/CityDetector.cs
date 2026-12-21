using System.Text.RegularExpressions;

namespace VacancyRadar.Core.Scoring;

/// <summary>
/// Finds large Ukrainian cities in a text, in English, Ukrainian and Russian, with their case endings.
/// Endings are listed, so adjectives do not count: a street or a square named after a city is not that city.
/// </summary>
public static class CityDetector
{
    private static readonly (string Name, Regex Pattern)[] Cities =
    [
        // "16:00 Kyiv time" and "за Києвом" are about the time zone.
        City("Kyiv", @"(Kyiv|Kiev)(?!\W{0,2}time)|(?<!\b(за|по)\s)(Київ|Києв(а|і|у|ом)|Киев(а|е|у|ом)?)"),
        City("Lviv", "Lviv|Львів|Львов(а|і|е|у|ом)?"),
        City("Kharkiv", "Khark[io]v|Харків|Харков(а|і|е|у|ом)?"),
        City("Odesa", "Odess?a|Одесс?(а|и|і|ы|е|у|ою|ой)"),
        City("Dnipro", "Dnipro|Дніпр(о|а|і|у|ом)|Днепр(а|е|у|ом)?"),
        City("Vinnytsia", "Vinnyts[iy]a|Вінниц(я|і|ю|ею)|Винниц(а|ы|е|у|ей)"),
        City("Zaporizhzhia", "Zaporizh(zh)?[iy]a|Запоріжж(я|і|ю|ям)|Запорожь(е|я|ю|ем)"),
        City("Ivano-Frankivsk", "Ivano-Frankivsk|Івано-Франківськ(а|у|ом)?|Ивано-Франковск(а|е|у|ом)?"),
        City("Ternopil", "Ternopil|Терноп(іль|оля|олі|олю|олем)|Тернопол(ь|е)"),
        City("Chernivtsi", "Chernivtsi|Чернівц(і|ів|ях|ями)|Черновц(ы|ов|ах|ами)"),
        City("Uzhhorod", "Uzhh?orod|Ужгород(а|і|е|у|ом)?"),
        City("Lutsk", "Lutsk|Луцьк(а|у|ом)?|Луцк(а|е|у|ом)?"),
        City("Zhytomyr", "Zhytomyr|Житомир(а|і|е|у|ом)?"),
        City("Poltava", "Poltava|Полтав(а|и|і|ы|е|у|ою|ой)"),
        City("Cherkasy", "Cherkasy|Черкасс?(и|ы|ах|ами)?"),
        City("Chernihiv", "Chernihiv|Чернігів|Чернігов(а|і|у|ом)|Чернигов(а|е|у|ом)?"),
    ];

    /// <summary>English names of the cities named in the text; empty if none is named.</summary>
    public static IReadOnlyList<string> Detect(string text) =>
        Cities.Where(city => city.Pattern.IsMatch(text)).Select(city => city.Name).ToArray();

    private static (string Name, Regex Pattern) City(string name, string spellings) =>
        (name, new Regex($@"\b({spellings})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
}
