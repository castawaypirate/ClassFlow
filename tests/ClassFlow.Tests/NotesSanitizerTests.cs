using ClassFlow.Utilities;

namespace ClassFlow.Tests;

public class NotesSanitizerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Sanitize_ReturnsEmptyForNoNotes(string? html)
        => Assert.Equal("", NotesSanitizer.Sanitize(html));

    [Fact]
    public void Sanitize_StripsScriptTags()
    {
        var result = NotesSanitizer.Sanitize("<p>Hello</p><script>alert('x')</script>");

        Assert.Equal("<p>Hello</p>", result);
    }

    [Theory]
    [InlineData("<img src=\"/uploads/a.png\" onerror=\"alert(1)\">", "onerror")]
    [InlineData("<p onclick=\"alert(1)\">Hi</p>", "onclick")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>", "javascript:")]
    [InlineData("<iframe src=\"https://example.com\"></iframe>", "iframe")]
    [InlineData("<p style=\"position: fixed; top: 0\">x</p>", "position")]
    public void Sanitize_StripsWhatCouldRunScriptsOrCoverTheApp(string html, string forbidden)
        => Assert.DoesNotContain(forbidden, NotesSanitizer.Sanitize(html), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Sanitize_KeepsTheEventHandlersElementWithoutTheHandler()
        => Assert.Equal("<img src=\"/uploads/a.png\">", NotesSanitizer.Sanitize("<img src=\"/uploads/a.png\" onerror=\"alert(1)\">"));

    [Fact]
    public void Sanitize_KeepsTheDownloadAttributeOfAttachmentLinks()
        => Assert.Equal("<a href=\"/uploads/a.pdf\" download=\"\">a.pdf</a>",
            NotesSanitizer.Sanitize("<a href=\"/uploads/a.pdf\" download>a.pdf</a>"));

    [Theory]
    [InlineData("<h1>Title</h1>")]
    [InlineData("<p><strong>bold</strong> and <em>italic</em></p>")]
    [InlineData("<ul><li>one</li><li>two</li></ul>")]
    [InlineData("<blockquote><p>quote</p></blockquote>")]
    [InlineData("<pre><code class=\"language-csharp\">var x = 1;</code></pre>")]
    [InlineData("<p><img src=\"/uploads/0f8fad5b-d9cb-469f-a165-70867728950e.png\" alt=\"diagram\"></p>")]
    [InlineData("<p><a href=\"/uploads/0f8fad5b-d9cb-469f-a165-70867728950e.pdf\" download=\"\">notes.pdf</a></p>")]
    [InlineData("<table><thead><tr><th>a</th></tr></thead><tbody><tr><td>1</td></tr></tbody></table>")]
    public void Sanitize_KeepsRenderedMarkdownUnchanged(string html)
        => Assert.Equal(html, NotesSanitizer.Sanitize(html));
}
