using Ganss.Xss;

namespace ClassFlow.Utilities;

/// <summary>
/// Cleans the notes HTML the markdown editor renders in the browser before ClassFlow displays it,
/// so a note can never run scripts (script tags, on* handlers, javascript: links).
/// </summary>
public static class NotesSanitizer
{
    // Thread safe once configured
    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedAttributes.Add("download"); // file attachments are <a href download> links
        sanitizer.AllowedAttributes.Add("class");    // code block language classes
        sanitizer.AllowedCssProperties.Remove("position"); // no overlays on top of the app
        return sanitizer;
    }

    public static string Sanitize(string? html) => string.IsNullOrEmpty(html) ? "" : Sanitizer.Sanitize(html);
}
