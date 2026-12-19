using System.Globalization;
using VacancyRadar.Infrastructure.Rss;

namespace VacancyRadar.Tests.Rss;

public class Rfc822DateTests
{
    [Theory]
    [InlineData("Fri, 18 Dec 2026 16:10:26 +0200", "2026-12-18T16:10:26+02:00")]
    [InlineData("Fri, 18 Dec 2026 16:10:26 -0500", "2026-12-18T16:10:26-05:00")]
    [InlineData("Fri, 18 Dec 2026 14:10:26 GMT", "2026-12-18T14:10:26+00:00")]
    [InlineData("Fri, 18 Dec 2026 14:10:26 UTC", "2026-12-18T14:10:26+00:00")]
    [InlineData("Fri, 18 Dec 2026 14:10:26 UT", "2026-12-18T14:10:26+00:00")]
    [InlineData("18 Dec 2026 16:10:26 +0200", "2026-12-18T16:10:26+02:00")]
    [InlineData("Tue, 1 Dec 2026 09:05:00 +0200", "2026-12-01T09:05:00+02:00")]
    [InlineData("Fri, 18 Dec 2026 16:10 +0200", "2026-12-18T16:10:00+02:00")]
    [InlineData("  Fri, 18 Dec 2026 16:10:26 +0200  ", "2026-12-18T16:10:26+02:00")]
    public void Valid_dates_are_parsed_with_their_offset(string value, string expectedIso)
    {
        var expected = DateTimeOffset.Parse(expectedIso, CultureInfo.InvariantCulture);

        Assert.True(Rfc822Date.TryParse(value, out var actual));

        // DateTimeOffset equality compares only the instant, so the offset is checked separately.
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Offset, actual.Offset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("yesterday")]
    [InlineData("2026-12-18T16:10:26Z")] // ISO 8601 is not RFC 822; we do not guess.
    [InlineData("Fri, 32 Dec 2026 16:10:26 +0200")]
    [InlineData("Mon, 18 Dec 2026 16:10:26 +0200")] // 18 Dec 2026 is a Friday.
    public void Invalid_dates_are_rejected(string? value)
    {
        Assert.False(Rfc822Date.TryParse(value, out _));
    }
}
