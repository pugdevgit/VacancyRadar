using System.Net;
using System.Text.RegularExpressions;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Tests.Notifications;

public class VacancyTelegramTests
{
    private static readonly SuitableVacancy Full = new(
        1, "Fictional .NET Developer", "Example Company", "Lviv", "$1000-2000",
        new Uri("https://example.test/jobs/1/?a=1&b=2"), 7,
        [new ScoreReason(".NET", 10), new ScoreReason("PHP", -3)],
        [new RequirementCheck(Requirement.English, RequirementResult.AsksForMore, "C1")]);

    [Fact]
    public void Message_shows_everything_about_a_vacancy()
    {
        var message = Assert.Single(Create(Full));

        Assert.Equal([1], message.VacancyIds);
        Assert.Equal(
            """
            <b>1 new vacancy</b>

            <b><a href="https://example.test/jobs/1/?a=1&amp;b=2">Fictional .NET Developer</a></b>
            Example Company &#183; Lviv &#183; $1000-2000
            7 points: .NET +10, PHP -3
            <i>Note: asks for English C1</i>

            """.ReplaceLineEndings("\n"),
            message.Html);
    }

    [Fact]
    public void Missing_facts_and_notes_leave_no_empty_lines()
    {
        var message = Assert.Single(Create(Full with { Company = null, Location = " ", Salary = null, Requirements = [] }));

        Assert.EndsWith("</a></b>\n7 points: .NET +10, PHP -3\n", message.Html);
    }

    /// <summary>Titles come from other sites: markup in them would break the message or add a foreign link.</summary>
    [Fact]
    public void Markup_from_a_site_stays_text()
    {
        var message = Assert.Single(Create(Full with
        {
            Title = "<a href=\"https://evil.test\">C# & .NET</a>", Company = "<b>R&D</b>",
        }));

        Assert.Contains("&lt;a href=&quot;https://evil.test&quot;&gt;C# &amp; .NET&lt;/a&gt;", message.Html);
        Assert.Contains("&lt;b&gt;R&amp;D&lt;/b&gt;", message.Html);
    }

    [Fact]
    public void Long_list_is_split_between_vacancies()
    {
        var vacancies = Enumerable.Range(1, 15).Select(i => Full with { Id = i, Title = $"{i} {new string('x', 500)}" }).ToArray();

        var messages = Create(vacancies);

        Assert.Equal(3, messages.Count);
        Assert.StartsWith("<b>15 new vacancies, part 1 of 3</b>\n", messages[0].Html);
        Assert.StartsWith("<b>15 new vacancies, part 3 of 3</b>\n", messages[2].Html);
        AssertComplete(vacancies, messages);
    }

    [Fact]
    public void Message_has_at_most_20_vacancies()
    {
        var vacancies = Enumerable.Range(1, 41).Select(i => Full with { Id = i, Title = $"Job {i}", Company = null }).ToArray();

        var messages = Create(vacancies);

        Assert.Equal([20, 20, 1], messages.Select(m => m.VacancyIds.Count));
        AssertComplete(vacancies, messages);
    }

    /// <summary>Otherwise Telegram would reject it with every run, and all vacancies after it would never come.</summary>
    [Fact]
    public void Extremely_long_vacancy_is_shortened_to_fit()
    {
        // The emoji sits exactly on the cut: half of it would not be valid text.
        var huge = Full with
        {
            Title = new string('&', 898) + "😀" + new string('x', 5000),
            Company = new string('c', 9000),
            Reasons = Enumerable.Range(1, 2000).Select(i => new ScoreReason($"word{i}", i)).ToArray(),
        };

        var messages = Create(huge, Full with { Id = 2 });

        AssertComplete([huge, Full with { Id = 2 }], messages);
        Assert.Contains("&amp;…</a>", messages[0].Html);
    }

    private static IReadOnlyList<TelegramMessage> Create(params SuitableVacancy[] vacancies) =>
        VacancyTelegram.Create(new UnsentVacancies(1, "user@example.com", vacancies));

    /// <summary>Every vacancy is there once, in the same order, and no message is above the limit of Telegram.</summary>
    private static void AssertComplete(IReadOnlyList<SuitableVacancy> vacancies, IReadOnlyList<TelegramMessage> messages)
    {
        Assert.Equal(vacancies.Select(v => v.Id), messages.SelectMany(m => m.VacancyIds));
        Assert.All(messages, message =>
        {
            Assert.Equal(message.VacancyIds.Count, Regex.Count(message.Html, "<a href="));
            var visible = WebUtility.HtmlDecode(Regex.Replace(message.Html, "<[^>]+>", ""));
            Assert.InRange(visible.Length, 1, 4096);
        });
    }
}
