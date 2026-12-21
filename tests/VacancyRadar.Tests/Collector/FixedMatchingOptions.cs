using Microsoft.Extensions.Options;
using VacancyRadar.Collector;

namespace VacancyRadar.Tests.Collector;

internal sealed class FixedMatchingOptions(int maxAgeDays) : IOptionsSnapshot<MatchingOptions>
{
    public MatchingOptions Value { get; } = new() { MaxVacancyAgeDays = maxAgeDays };

    public MatchingOptions Get(string? name) => Value;
}
