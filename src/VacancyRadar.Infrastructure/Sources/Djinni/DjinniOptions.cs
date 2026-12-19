namespace VacancyRadar.Infrastructure.Sources.Djinni;

/// <summary>Configuration of the Djinni source, section <c>Sources:Djinni</c>.</summary>
public sealed class DjinniOptions
{
    public const string SectionName = "Sources:Djinni";

    /// <summary>RSS feed URL, for example <c>https://djinni.co/jobs/rss/?primary_keyword=.NET</c>.</summary>
    public Uri? FeedUrl { get; set; }
}
