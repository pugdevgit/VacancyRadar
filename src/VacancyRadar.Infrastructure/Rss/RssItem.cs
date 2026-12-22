namespace VacancyRadar.Infrastructure.Rss;

/// <summary>A feed item about one vacancy, with the fields that every source has already checked.</summary>
/// <param name="VacancyNumber">The number from the link: the duplicate key within the source.</param>
/// <param name="Description">HTML as it is in the feed.</param>
public sealed record RssItem(
    string VacancyNumber, Uri Link, string Title, string? Description, DateTimeOffset PublishedAt);
