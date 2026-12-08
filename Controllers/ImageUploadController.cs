using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace ClassFlow.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImageUploadController : ControllerBase
{
    private readonly IWebHostEnvironment _env;

    public ImageUploadController(IWebHostEnvironment env)
    {
        _env = env;
    }
    
    /// <summary>
    /// Handles image uploads for the MarkdownEditor. Accepts a file and returns its URL.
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

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!UploadPolicy.IsAllowed(file.FileName))
        {
            Log.Warning("Rejected upload with disallowed extension {Extension}", extension);
            return BadRequest("File type not allowed");
        }

        if (file.Length > UploadPolicy.MaxFileBytes)
        {
            Log.Warning("Rejected upload of {Size} bytes, over the {MaxSize} byte limit", file.Length, UploadPolicy.MaxFileBytes);
            return StatusCode(StatusCodes.Status413PayloadTooLarge, "File too large");
        }

        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
        if (!Directory.Exists(uploadsFolder))
        {
            Directory.CreateDirectory(uploadsFolder);
            Log.Information("Uploads folder created at {UploadsFolder}", uploadsFolder);
        }

        var uniqueFileName = Guid.NewGuid() + extension;
        var filePath = Path.Combine(uploadsFolder, uniqueFileName);

        try
        {
            await using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }
            Log.Information("File uploaded successfully: {FileName}", uniqueFileName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error occurred while saving uploaded file");
            return StatusCode(500, "Internal server error");
        }

        var url = $"/uploads/{uniqueFileName}";
        return Ok(new { url });
    }

}