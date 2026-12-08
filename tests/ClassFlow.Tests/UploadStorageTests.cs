namespace ClassFlow.Tests;

public class UploadStorageTests
{
    private const string Png = "0f8fad5b-d9cb-469f-a165-70867728950e.png";
    private const string Pdf = "7c9e6679-7425-40de-944b-e07fc1f90ae7.pdf";

    // ── FindLinkedFileNames ──

    [Theory]
    [InlineData($"![diagram](/uploads/{Png})", Png)]
    [InlineData($"<a href=\"/uploads/{Pdf}\" download>notes.pdf</a>", Pdf)]
    [InlineData($"<a href='/uploads/{Pdf}' download>notes.pdf</a>", Pdf)]
    [InlineData($"![x](https://classflow.example.com/uploads/{Png})", Png)]
    [InlineData($"![x](http://localhost:5000/uploads/{Png})", Png)]
    [InlineData($"![x](//classflow.example.com/uploads/{Png})", Png)]
    [InlineData($"![x](/uploads/{Png}?v=2)", Png)]
    [InlineData($"![x](/uploads/{Png}#top)", Png)]
    [InlineData($"See /uploads/{Png} for the diagram", Png)]
    [InlineData("![x](/uploads/my%20file.png)", "my file.png")]
    public void FindLinkedFileNames_FindsEachLinkFormat(string text, string expected)
        => Assert.Equal(new[] { expected }, FindSorted(text));

    [Fact]
    public void FindLinkedFileNames_FindsEveryLinkOnce()
    {
        var text = $"""
            ![a](/uploads/{Png})
            <a href="/uploads/{Pdf}" download>notes.pdf</a>
            ![again](/uploads/{Png})
            """;

        Assert.Equal(new[] { Png, Pdf }.Order(StringComparer.Ordinal), FindSorted(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No attachments here")]
    [InlineData("![x](/images/a.png)")]
    [InlineData("![x](/myuploads/a.png)")]       // only the uploads folder itself
    [InlineData("![x](/files/uploads/a.png)")]   // not a nested uploads folder
    [InlineData("![x](/uploads/)")]
    public void FindLinkedFileNames_IgnoresTextWithoutUploadLinks(string? text)
        => Assert.Empty(UploadStorage.FindLinkedFileNames(text));

    [Theory]
    [InlineData("![x](/uploads/../appsettings.json)")]
    [InlineData("![x](/uploads/..%2Fappsettings.json)")]
    [InlineData("![x](/uploads/%2E%2E%2Fappsettings.json)")]
    [InlineData("![x](/uploads/..%5Cappsettings.json)")]
    [InlineData("![x](/uploads/sub/a.png)")]
    [InlineData("![x](/uploads/..)")]
    [InlineData("![x](/uploads/%2E%2E)")]
    [InlineData("![x](/uploads/.)")]
    public void FindLinkedFileNames_LeavesOutNamesThatAreNotPlainFileNames(string text)
    {
        var names = UploadStorage.FindLinkedFileNames(text);

        Assert.DoesNotContain(names, n => n.Contains("..") || n.Contains('/') || n.Contains('\\') || n == ".");
        Assert.DoesNotContain("appsettings.json", names);
    }

    // ── FindUnsharedFileNames ──

    [Fact]
    public void FindUnsharedFileNames_ReturnsFilesNoOtherLessonLinks()
    {
        var deleted = $"![a](/uploads/{Png}) <a href=\"/uploads/{Pdf}\" download>notes.pdf</a>";

        var unshared = UploadStorage.FindUnsharedFileNames(deleted, ["Other lesson", null, "", $"![b](/uploads/{Png})"]);

        Assert.Equal(new[] { Pdf }, unshared);
    }

    [Fact]
    public void FindUnsharedFileNames_KeepsAFileMerelyMentionedElsewhereIgnoringCase()
    {
        var deleted = $"![a](/uploads/{Png})";

        var unshared = UploadStorage.FindUnsharedFileNames(deleted, [$"Title mentioning {Png.ToUpperInvariant()}"]);

        Assert.Empty(unshared);
    }

    [Fact]
    public void FindUnsharedFileNames_KeepsAFileLinkedElsewhereWithADifferentHostOrQuery()
    {
        var deleted = $"![a](/uploads/{Png})";

        var unshared = UploadStorage.FindUnsharedFileNames(deleted, [$"![b](https://example.com/uploads/{Png}?v=1)"]);

        Assert.Empty(unshared);
    }

    [Fact]
    public void FindUnsharedFileNames_KeepsAnEncodedLinkToTheSameFile()
    {
        var deleted = "![a](/uploads/my%20file.png)";

        var unshared = UploadStorage.FindUnsharedFileNames(deleted, ["![b](/uploads/my%20file.png)"]);

        Assert.Empty(unshared);
    }

    [Fact]
    public void FindUnsharedFileNames_ReturnsEverythingWhenNoLessonsRemain()
    {
        var deleted = $"![a](/uploads/{Png})";

        Assert.Equal(new[] { Png }, UploadStorage.FindUnsharedFileNames(deleted, []));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No attachments")]
    public void FindUnsharedFileNames_IsEmptyForNotesWithoutLinks(string? deleted)
        => Assert.Empty(UploadStorage.FindUnsharedFileNames(deleted, ["anything"]));

    // ── IsPlainFileName ──

    [Theory]
    [InlineData(Png)]
    [InlineData("notes.pdf")]
    [InlineData("my file.png")]
    [InlineData("..hidden")]
    public void IsPlainFileName_AcceptsBareNames(string name)
        => Assert.True(UploadStorage.IsPlainFileName(name));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../a.png")]
    [InlineData("..\\a.png")]
    [InlineData("sub/a.png")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\a.png")]
    [InlineData("a\0.png")]
    public void IsPlainFileName_RejectsPathsAndDotNames(string name)
        => Assert.False(UploadStorage.IsPlainFileName(name));

    private static IEnumerable<string> FindSorted(string text)
        => UploadStorage.FindLinkedFileNames(text).Order(StringComparer.Ordinal);
}
