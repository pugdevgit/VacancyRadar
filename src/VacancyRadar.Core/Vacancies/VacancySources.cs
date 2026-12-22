namespace VacancyRadar.Core.Vacancies;

/// <summary>
/// Source names stored in <c>vacancies.source</c>. They must match the CHECK constraint in the migrations.
/// </summary>
public static class VacancySources
{
    public const string Djinni = "djinni";
    public const string Dou = "dou";

    /// <summary>Every known source, for example to validate a filter value in the Api.</summary>
    public static IReadOnlyList<string> All { get; } = [Djinni, Dou];
}
