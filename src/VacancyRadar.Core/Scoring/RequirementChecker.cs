using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Core.Scoring;

/// <summary>Checks the work format and the city of a vacancy against a filter (TZ §7).</summary>
internal static class RequirementChecker
{
    public static IReadOnlyList<RequirementCheck> Check(Vacancy vacancy, VacancyFilter filter)
    {
        var text = $"{vacancy.Title}\n{vacancy.Location}\n{vacancy.Description}";
        var formats = WorkFormatDetector.Detect(text);

        var checks = new List<RequirementCheck>();
        if (filter.WorkFormat is { } format)
        {
            checks.Add(Compare(Requirement.WorkFormat, formats.Select(f => f.ToString()), format.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(filter.City) && CityMatters(filter.WorkFormat, formats))
        {
            checks.Add(CheckCity(text, filter.City.Trim()));
        }

        return checks;
    }

    // Remote work can be done from any city, if remote work suits the user.
    private static bool CityMatters(WorkFormat? wanted, IReadOnlyList<WorkFormat> offered) => wanted switch
    {
        WorkFormat.Remote => false,
        null => !offered.Contains(WorkFormat.Remote),
        _ => true,
    };

    private static RequirementCheck CheckCity(string text, string city)
    {
        var found = CityDetector.Detect(text);

        // The user may write the city in any language. A city that is not in the list is searched for as it is.
        var wanted = CityDetector.Detect(city).FirstOrDefault();
        if (wanted is null)
        {
            wanted = city;
            found = WordSearch.Contains(text, city) ? [city, .. found] : found;
        }

        return Compare(Requirement.City, found, wanted);
    }

    private static RequirementCheck Compare(Requirement requirement, IEnumerable<string> found, string wanted)
    {
        var values = found.ToArray();
        if (values.Length == 0)
        {
            return new RequirementCheck(requirement, RequirementResult.Unknown, Found: null);
        }

        var result = values.Contains(wanted) ? RequirementResult.Met : RequirementResult.Violated;
        return new RequirementCheck(requirement, result, string.Join(", ", values));
    }
}
