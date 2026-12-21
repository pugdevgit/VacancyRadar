using System.Linq.Expressions;
using FastEndpoints;
using FluentValidation;

namespace VacancyRadar.Api.Features.Filters.PutFilter;

/// <summary>Invalid filters are answered with 400 Problem Details before the database is reached.</summary>
public sealed class PutFilterValidator : Validator<PutFilterRequest>
{
    private const int MaxWords = 100;
    private const int MaxPoints = 1000;
    private const int MaxTextLength = 100;
    private const int MaxExperienceYears = 60;

    public PutFilterValidator()
    {
        RuleFor(r => r.Threshold).NotNull();
        RuleForWords(r => r.Keywords);
        RuleForWords(r => r.StopWords);

        // Such a filter would never let a vacancy through, and the user would only notice that no emails come.
        RuleFor(r => r.Threshold)
            .Must((request, threshold) => threshold <= MaxScore(request))
            .When(r => r.Threshold is not null && HasValidPoints(r.Keywords))
            .WithMessage(r => $"Threshold is {r.Threshold}, but all keywords together give only {MaxScore(r)} points.");

        // Names are compared, not parsed: Enum.TryParse would also accept "0".
        RuleFor(r => r.WorkFormat)
            .Must(format => PutFilterRequest.WorkFormats.Contains(format))
            .When(r => r.WorkFormat is not null)
            .WithMessage($"Work format must be one of: {string.Join(", ", PutFilterRequest.WorkFormats)}.");
        RuleFor(r => r.EnglishLevel)
            .Must(level => PutFilterRequest.EnglishLevels.Contains(level))
            .When(r => r.EnglishLevel is not null)
            .WithMessage($"English level must be one of: {string.Join(", ", PutFilterRequest.EnglishLevels)}.");

        RuleFor(r => r.City)
            .Must(city => IsText(city!))
            .When(r => r.City is not null)
            .WithMessage($"City must have 1 to {MaxTextLength} characters.");
        RuleFor(r => r.ExperienceYears).InclusiveBetween(0, MaxExperienceYears);
    }

    private void RuleForWords(Expression<Func<PutFilterRequest, IReadOnlyDictionary<string, int>?>> words) =>
        RuleFor(words)
            .Must(w => w is null || w.Count <= MaxWords)
            .WithMessage($"{{PropertyName}} can have at most {MaxWords} words.")
            .Must(w => w is null || w.Keys.All(IsText))
            .WithMessage($"Every word in {{PropertyName}} must have 1 to {MaxTextLength} characters.")
            .Must(HasValidPoints)
            .WithMessage($"Points in {{PropertyName}} must be from 1 to {MaxPoints}.")
            // The search ignores case, so "C#" and "c#" would count the same word twice.
            .Must(w => w is null || w.Keys.Select(k => k.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == w.Count)
            .WithMessage("{PropertyName} contains the same word twice; case does not matter.");

    private static bool HasValidPoints(IReadOnlyDictionary<string, int>? words) =>
        words is null || words.Values.All(points => points is > 0 and <= MaxPoints);

    // A long, because the number of words may still be above the limit here.
    private static long MaxScore(PutFilterRequest request) => request.Keywords?.Values.Sum(points => (long)points) ?? 0;

    // Control characters are never a part of a word, and PostgreSQL cannot store the zero character.
    private static bool IsText(string text) =>
        text.Trim().Length is > 0 and <= MaxTextLength && !text.Any(char.IsControl);
}
