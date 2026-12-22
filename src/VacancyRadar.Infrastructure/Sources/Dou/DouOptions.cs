namespace VacancyRadar.Infrastructure.Sources.Dou;

/// <summary>Configuration of the DOU source, section <c>Sources:Dou</c>.</summary>
public sealed class DouOptions
{
    public const string SectionName = "Sources:Dou";

    /// <summary>RSS feed URL, for example <c>https://jobs.dou.ua/vacancies/feeds/?category=.NET</c>.</summary>
    public Uri? FeedUrl { get; set; }
}
