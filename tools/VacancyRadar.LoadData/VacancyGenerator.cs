using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.LoadData;

/// <summary>
/// Makes fictional vacancies for load tests. The same count always gives the same vacancies: otherwise a measurement
/// before a change could not be compared with the one after it. The shape follows the real ones: languages, lengths,
/// empty fields, and words of very different frequency, because a search for a rare word costs less than for a common one.
/// </summary>
public static partial class VacancyGenerator
{
    private static readonly DateTimeOffset FirstDay = new(2024, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly string[] Technologies = ReadLines("technologies");
    private static readonly string[] Levels = ["Junior", "Middle", "Senior", "Lead"];
    private static readonly string[] Roles = ["Developer", "Engineer", "Architect", "Team Lead", "Consultant"];
    private static readonly string[] EnglishLevels = ["A2", "B1", "B2", "C1"];
    private static readonly string[] Syllables = ["ar", "bel", "cor", "dex", "fin", "gal", "in", "kos", "lum", "mer", "nov", "ost", "pri", "ros", "sol", "tek", "vin", "zen"];

    private static readonly string[] UkrainianCities = ["Київ", "Львів", "Харків", "Одеса", "Дніпро", "Вінниця", "Івано-Франківськ", "Чернівці"];

    private static readonly Language[] Languages =
    [
        new(Share: 54, ReadLines("uk"), UkrainianCities, Remote: "віддалено"),
        new(Share: 43, ReadLines("en"), ["Kyiv", "Lviv", "Kharkiv", "Odesa", "Dnipro", "Vinnytsia", "Warsaw", "Krakow"], Remote: "remote"),
        new(Share: 3, ReadLines("ru"), ["Киев", "Львов", "Харьков", "Одесса", "Днепр"], Remote: "удалённо"),
    ];

    /// <summary>Vacancies in the order of their publication, like Collector would have saved them for two years.</summary>
    public static IEnumerable<Vacancy> Create(int count)
    {
        // Not a secret and not for security: a fixed seed repeats the same sequence.
        var random = new Random(20261225);
        // The whole count always covers two years, so a small test has old vacancies too.
        var pause = TimeSpan.FromDays(730) / Math.Max(count, 1);
        var publishedAt = FirstDay;
        for (var number = 1; number <= count; number++)
        {
            publishedAt += pause * random.NextDouble() * 2;
            yield return Create(random, number, publishedAt);
        }
    }

    private static Vacancy Create(Random random, int number, DateTimeOffset publishedAt)
    {
        var language = PickLanguage(random);
        var id = number.ToString(CultureInfo.InvariantCulture);
        var company = CompanyName(random);
        var title = $"{Pick(random, Levels)} {Technology(random)} {Pick(random, Roles)}";
        var description = Description(random, language, company);

        // Djinni gives only the title and the text; DOU also the company, mostly the city and seldom the salary.
        return random.Next(100) < 58
            ? new Vacancy(
                VacancySources.Djinni, id, new Uri($"https://djinni.example/jobs/{id}/"), title,
                Company: null, Location: null, Salary: null, description, Microseconds(publishedAt))
            : new Vacancy(
                VacancySources.Dou, id, new Uri($"https://dou.example/vacancies/{id}/"), title, company,
                Location(random, language), Salary(random), description, Microseconds(publishedAt));
    }

    private static string Description(Random random, Language language, string company)
    {
        // Half of the texts are shorter than 2800 characters, a few are twice as long.
        var length = 700 + (int)(5800 * Math.Pow(random.NextDouble(), 1.5));
        var text = new StringBuilder(length + 200);
        while (text.Length < length)
        {
            var sentence = Placeholder().Replace(Pick(random, language.Sentences), match => match.Value switch
            {
                "{tech}" => Technology(random),
                "{company}" => company,
                "{city}" => Pick(random, language.Cities),
                "{level}" => Pick(random, Levels),
                "{english}" => Pick(random, EnglishLevels),
                "{number}" => random.Next(2, 30).ToString(CultureInfo.InvariantCulture),
                _ => throw new InvalidOperationException($"Unknown placeholder {match.Value}."),
            });
            text.Append(sentence).Append('\n');
        }

        return text.ToString(0, text.Length - 1);
    }

    /// <summary>The first lines of the list come often, the last ones seldom.</summary>
    private static string Technology(Random random) =>
        Technologies[(int)(Technologies.Length * Math.Pow(random.NextDouble(), 3))];

    /// <summary>About six thousand names, so a name is a rare word.</summary>
    private static string CompanyName(Random random)
    {
        var name = Pick(random, Syllables) + Pick(random, Syllables) + Pick(random, Syllables);
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    private static string? Location(Random random, Language language) => random.Next(100) switch
    {
        < 3 => null,
        < 50 => language.Remote,
        < 80 => Pick(random, language.Cities),
        _ => $"{Pick(random, language.Cities)}, {language.Remote}",
    };

    private static string? Salary(Random random)
    {
        var from = random.Next(5, 60) * 100;
        return random.Next(100) < 16 ? $"${from}–{from + 1000}" : null;
    }

    private static Language PickLanguage(Random random)
    {
        var point = random.Next(100);
        return Languages.First(language => (point -= language.Share) < 0);
    }

    private static string Pick(Random random, string[] values) => values[random.Next(values.Length)];

    /// <summary>PostgreSQL keeps microseconds, .NET ten times more.</summary>
    private static DateTimeOffset Microseconds(DateTimeOffset time) => time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMicrosecond));

    private static string[] ReadLines(string name)
    {
        var assembly = typeof(VacancyGenerator).Assembly;
        using var reader = new StreamReader(assembly.GetManifestResourceStream($"{assembly.GetName().Name}.Texts.{name}.txt")!);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    [GeneratedRegex(@"\{[a-z]+\}")]
    private static partial Regex Placeholder();

    /// <param name="Share">How many of a hundred vacancies are in this language.</param>
    private sealed record Language(int Share, string[] Sentences, string[] Cities, string Remote);
}
