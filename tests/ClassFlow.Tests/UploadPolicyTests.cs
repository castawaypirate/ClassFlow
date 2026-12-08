namespace ClassFlow.Tests;

public class UploadPolicyTests
{
    [Theory]
    [InlineData("photo.png")]
    [InlineData("photo.JPG")]
    [InlineData("photo.jpeg")]
    [InlineData("anim.gif")]
    [InlineData("scan.webp")]
    public void Images_AreImagesAndAllowed(string fileName)
    {
        Assert.True(UploadPolicy.IsImage(fileName));
        Assert.True(UploadPolicy.IsAllowed(fileName));
    }

    [Theory]
    [InlineData("notes.pdf")]
    [InlineData("Notes.DOCX")]
    [InlineData("data.csv")]
    [InlineData("recording.mp3")]
    [InlineData("archive.zip")]
    public void Documents_AreAllowedButNotImages(string fileName)
    {
        Assert.False(UploadPolicy.IsImage(fileName));
        Assert.True(UploadPolicy.IsAllowed(fileName));
    }

    [Theory]
    [InlineData("page.html")]
    [InlineData("page.htm")]
    [InlineData("drawing.svg")]
    [InlineData("data.xml")]
    [InlineData("script.js")]
    [InlineData("program.exe")]
    [InlineData("noextension")]
    [InlineData("photo.png.html")]
    [InlineData("")]
    public void ScriptableAndUnknownTypes_AreRefused(string fileName)
    {
        Assert.False(UploadPolicy.IsAllowed(fileName));
        Assert.False(UploadPolicy.IsImage(fileName));
    }

    [Fact]
    public void ASignalRMessageFitsAMaxSizeFileBase64Encoded()
        => Assert.True(UploadPolicy.MaxSignalRMessageBytes > (UploadPolicy.MaxFileBytes + 2) / 3 * 4);
}
