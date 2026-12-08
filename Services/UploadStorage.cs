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
/// Saves uploaded files to wwwroot/uploads. Used directly by EntryModal and by ImageUploadController.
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
