using VacancyRadar.Infrastructure.Html;

namespace VacancyRadar.Tests.Html;

public class HtmlToTextTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("plain text", "plain text")]
    [InlineData("<p>First</p><p>Second</p>", "First\nSecond")]
    [InlineData("Line 1<br>Line 2<br/>Line 3", "Line 1\nLine 2\nLine 3")]
    [InlineData("<ul><li>One</li><li>Two</li></ul>", "- One\n- Two")]
    [InlineData("<h2>Requirements</h2><ul><li>C#</li></ul>", "Requirements\n- C#")]
    [InlineData("<div><p>Nested</p></div>", "Nested")]
    [InlineData("<b>Bold</b> and <i>italic</i>", "Bold and italic")]
    [InlineData("<p>Unclosed <b>tag", "Unclosed tag")]
    [InlineData("  many   spaces \t here  ", "many spaces here")]
    public void Html_becomes_readable_plain_text(string? html, string expected)
    {
        Assert.Equal(expected, HtmlToText.Convert(html));
    }

    [Theory]
    [InlineData("Tom &amp; Jerry&nbsp;Inc", "Tom & Jerry Inc")]
    [InlineData("5 &lt; 7 &gt; 3", "5 < 7 > 3")]
    [InlineData("&quot;quoted&quot; &#8212; dash", "\"quoted\" \u2014 dash")]
    public void Entities_are_decoded(string html, string expected)
    {
        Assert.Equal(expected, HtmlToText.Convert(html));
    }

    [Theory]
    [InlineData("<p>Hello<script>alert(1)</script></p>", "Hello")]
    [InlineData("<style>p { color: red }</style><p>Hello</p>", "Hello")]
    [InlineData("<img src=x onerror=alert(1)>Hello", "Hello")]
    [InlineData("<a href=\"javascript:alert(1)\">Hello</a>", "Hello")]
    [InlineData("<iframe src=\"https://example.test\"></iframe>Hello", "Hello")]
    public void Executable_content_is_dropped(string html, string expected)
    {
        Assert.Equal(expected, HtmlToText.Convert(html));
    }
}
