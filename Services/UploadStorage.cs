using System.Text.RegularExpressions;
using Serilog;

namespace ClassFlow;

public enum UploadRejection
{
    NotAllowed,
    TooLarge
}

/// <summary>
/// Thrown when an upload breaks <see cref="UploadPolicy"/>. The message is safe to show to the user.
/// </summary>
public class UploadRejectedException(UploadRejection reason, string message) : Exception(message)
{
    public UploadRejection Reason { get; } = reason;
}

/// <summary>
/// Saves uploaded files to wwwroot/uploads and deletes them again. Used directly by EntryModal.
/// </summary>
public class UploadStorage
{
    private readonly string _uploadsFolder;

    public UploadStorage(IWebHostEnvironment env)
    {
        // WebRootPath is null when the content root has no wwwroot folder
        _uploadsFolder = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");
    }

    /// <summary>
    /// Throws <see cref="UploadRejectedException"/> if a file of this name and size may not be uploaded.
    /// Lets callers reject a file before reading it.
    /// </summary>
    public void Validate(string fileName, long length)
    {
        if (!UploadPolicy.IsAllowed(fileName))
        {
            Log.Warning("Rejected upload with disallowed extension {Extension}", Path.GetExtension(fileName).ToLowerInvariant());
            throw new UploadRejectedException(UploadRejection.NotAllowed, "File type not allowed");
        }

        if (length > UploadPolicy.MaxFileBytes)
        {
            Log.Warning("Rejected upload of {Size} bytes, over the {MaxSize} byte limit", length, UploadPolicy.MaxFileBytes);
            throw new UploadRejectedException(UploadRejection.TooLarge, "File too large");
        }
    }

    /// <summary>
    /// Saves the file under a new unique name and returns its URL (/uploads/...).
    /// Throws <see cref="UploadRejectedException"/> if the policy refuses it; other exceptions mean saving failed.
    /// </summary>
    public async Task<string> SaveAsync(Stream content, string fileName)
    {
        Validate(fileName, content.CanSeek ? content.Length : 0);

        if (!Directory.Exists(_uploadsFolder))
        {
            Directory.CreateDirectory(_uploadsFolder);
            Log.Information("Uploads folder created at {UploadsFolder}", _uploadsFolder);
        }

        var uniqueFileName = Guid.NewGuid() + Path.GetExtension(fileName).ToLowerInvariant();
        var filePath = Path.Combine(_uploadsFolder, uniqueFileName);

        try
        {
            await using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await CopyWithLimitAsync(content, fileStream);
            }
        }
        catch (Exception ex)
        {
            TryDelete(filePath);
            if (ex is not UploadRejectedException)
            {
                Log.Error(ex, "Error occurred while saving uploaded file");
            }
            throw;
        }

        Log.Information("File uploaded successfully: {FileName}", uniqueFileName);
        return $"/uploads/{uniqueFileName}";
    }

    // A link to an upload as the notes editor writes it: /uploads/<name> in a markdown image
    // ![..](/uploads/<name>) or an <a href="/uploads/<name>" download> link, optionally behind a
    // scheme and host. The name runs up to the query, fragment, a quote, bracket or whitespace
    private static readonly Regex UploadLinkPattern = new(
        @"(?<![\w.~/-])(?:[a-zA-Z][a-zA-Z0-9+.-]*:)?(?://[^/\s""'<>()\[\]]*)?/uploads/(?<name>[^\s""'<>()\[\]?#]+)",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// The upload file names linked from notes markdown/HTML, URL-decoded.
    /// Names that are not a plain file name (such as ../x or a/b) are left out.
    /// </summary>
    public static HashSet<string> FindLinkedFileNames(string? text)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(text)) return names;

        foreach (Match match in UploadLinkPattern.Matches(text))
        {
            var name = Uri.UnescapeDataString(match.Groups["name"].Value);
            if (IsPlainFileName(name))
            {
                names.Add(name);
            }
        }
        return names;
    }

    /// <summary>
    /// The upload file names a deleted lesson's notes link that none of the remaining lessons' texts
    /// (their notes and titles) mention. Errs towards keeping a file: a name counts as still linked
    /// if any remaining text links it or merely contains it, ignoring case.
    /// </summary>
    public static HashSet<string> FindUnsharedFileNames(string? deletedNotes, IEnumerable<string?> remainingTexts)
    {
        var unshared = FindLinkedFileNames(deletedNotes);
        foreach (var text in remainingTexts)
        {
            if (unshared.Count == 0) break;
            if (string.IsNullOrEmpty(text)) continue;

            var linked = new HashSet<string>(FindLinkedFileNames(text), StringComparer.OrdinalIgnoreCase);
            unshared.RemoveWhere(name => linked.Contains(name) || text.Contains(name, StringComparison.OrdinalIgnoreCase));
        }
        return unshared;
    }

    /// <summary>
    /// True for a bare file name: no directory part, no separators, not . or ..
    /// </summary>
    public static bool IsPlainFileName(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && name != "." && name != ".."
        && name.IndexOfAny(['/', '\\']) < 0
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && !Path.IsPathRooted(name)
        && Path.GetFileName(name) == name;

    /// <summary>
    /// Deletes these files from the uploads folder. Skips names that are not a plain file name inside it
    /// and files that are already gone. Never throws: a file that cannot be deleted is logged and left.
    /// </summary>
    public void DeleteFiles(IEnumerable<string> fileNames)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_uploadsFolder));
        foreach (var name in fileNames)
        {
            try
            {
                var filePath = Path.GetFullPath(Path.Combine(folder, name));
                if (!IsPlainFileName(name) || !string.Equals(Path.GetDirectoryName(filePath), folder, StringComparison.Ordinal))
                {
                    Log.Warning("Refused to delete upload with unsafe name {FileName}", name);
                    continue;
                }

                if (!File.Exists(filePath)) continue;

                File.Delete(filePath);
                Log.Information("Upload deleted: {FileName}", name);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Could not delete upload {FileName}", name);
            }
        }
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not remove partial upload {FilePath}", filePath);
        }
    }

    // The size check in Validate needs a seekable stream; this also enforces the limit on ones that are not
    private static async Task CopyWithLimitAsync(Stream source, Stream destination)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            total += read;
            if (total > UploadPolicy.MaxFileBytes)
            {
                Log.Warning("Rejected upload over the {MaxSize} byte limit", UploadPolicy.MaxFileBytes);
                throw new UploadRejectedException(UploadRejection.TooLarge, "File too large");
            }
            await destination.WriteAsync(buffer.AsMemory(0, read));
        }
    }
}
