using Microsoft.Extensions.Options;
using VacancyRadar.Matcher;

namespace VacancyRadar.Tests.Matcher;

internal sealed class FixedMatchingOptions(int maxAgeDays) : IOptionsSnapshot<MatchingOptions>
{
    public MatchingOptions Value { get; } = new() { MaxVacancyAgeDays = maxAgeDays };

    public MatchingOptions Get(string? name) => Value;
}
