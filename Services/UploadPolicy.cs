namespace ClassFlow;

/// <summary>
/// Which uploaded files are accepted and how they are served back from /uploads.
/// Shared by the upload controller, the static file headers and EntryModal.
/// </summary>
public static class UploadPolicy
{
    public const long MaxFileBytes = 25L * 1024 * 1024;

    // The editor sends every upload to the server base64-encoded (about 4/3 of the file size),
    // so a SignalR message must fit a MaxFileBytes file with room to spare
    public const long MaxSignalRMessageBytes = 40L * 1024 * 1024;

    // Shown inline as images in the notes
    public static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"
    };

    // Everything that may be uploaded: images plus files that become download links.
    // Never add types a browser can run scripts from, such as .html, .svg, .xml or .js
    public static readonly HashSet<string> AllowedExtensions = new(ImageExtensions, StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".txt", ".md", ".org", ".csv",
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp",
        ".zip", ".mp3", ".m4a", ".wav", ".mp4"
    };

    public static bool IsImage(string fileName) => ImageExtensions.Contains(Path.GetExtension(fileName));

    public static bool IsAllowed(string fileName) => AllowedExtensions.Contains(Path.GetExtension(fileName));
}
