using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace ClassFlow.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImageUploadController : ControllerBase
{
    private readonly UploadStorage _storage;

    public ImageUploadController(UploadStorage storage)
    {
        _storage = storage;
    }

    /// <summary>
    /// HTTP entry point to UploadStorage: accepts a file and returns its URL.
    /// The notes editor does not use it; EntryModal calls UploadStorage directly.
    /// </summary>
    [HttpPost("upload")]
    [RequestSizeLimit(UploadPolicy.MaxFileBytes + 1024 * 1024)] // room for the multipart overhead
    public async Task<IActionResult> Upload()
    {
        Log.Information("Image upload attempt received");
        IFormFile? file;
        try
        {
            file = (await Request.ReadFormAsync()).Files.FirstOrDefault();
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            // Request over the RequestSizeLimit above: Kestrel stops reading before the form is parsed
            Log.Warning("Rejected upload request over the size limit");
            return StatusCode(StatusCodes.Status413PayloadTooLarge, "File too large");
        }

        if (file == null)
        {
            Log.Warning("No file uploaded in the request");
            return BadRequest("No file uploaded");
        }

        try
        {
            await using var content = file.OpenReadStream();
            var url = await _storage.SaveAsync(content, file.FileName);
            return Ok(new { url });
        }
        catch (UploadRejectedException ex) when (ex.Reason == UploadRejection.TooLarge)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, ex.Message);
        }
        catch (UploadRejectedException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception)
        {
            // UploadStorage has logged it
            return StatusCode(500, "Internal server error");
        }
    }
}
