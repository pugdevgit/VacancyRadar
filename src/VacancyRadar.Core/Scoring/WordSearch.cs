namespace VacancyRadar.Core.Scoring;

/// <summary>
/// Whole-word search that understands names such as <c>C#</c>, <c>C++</c> and <c>.NET</c>.
/// The regex boundary <c>\b</c> does not: it sees no boundary between "#" and a space.
/// </summary>
public static class WordSearch
{
    /// <summary>Whether the text contains the word (or phrase) on its own, not as a part of another word.</summary>
    public static bool Contains(string text, string word)
    {
        if (string.IsNullOrWhiteSpace(word))
        {
            return false;
        }

        var start = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
        while (start >= 0)
        {
            if (StartsOnBoundary(text, start) && EndsOnBoundary(text, start + word.Length))
            {
                return true;
            }

            start = text.IndexOf(word, start + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    // A word that starts with a symbol needs no boundary: ".NET" is also meant in "ASP.NET".
    private static bool StartsOnBoundary(string text, int start) =>
        start == 0 || !char.IsLetterOrDigit(text[start]) || !char.IsLetterOrDigit(text[start - 1]);

    private static bool EndsOnBoundary(string text, int end)
    {
        // The same for a word that ends with a symbol: nothing can continue "C#".
        if (end == text.Length || !char.IsLetterOrDigit(text[end - 1]))
        {
            return true;
        }

        // "C" is not "C#" or "C++", but a single plus only joins words: "SQL+NoSQL".
        return !char.IsLetterOrDigit(text[end])
            && text[end] != '#'
            && !text.AsSpan(end).StartsWith("++");
    }
}
