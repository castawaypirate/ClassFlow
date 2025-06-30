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
    [DisableRequestSizeLimit]
    public async Task<IActionResult> Upload()
    {
        Log.Information("Image upload attempt received");
        var file = Request.Form.Files.FirstOrDefault();
        if (file == null)
        {
            Log.Warning("No file uploaded in the request");
            return BadRequest("No file uploaded");
        }

        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
        if (!Directory.Exists(uploadsFolder))
        {
            Directory.CreateDirectory(uploadsFolder);
            Log.Information("Uploads folder created at {UploadsFolder}", uploadsFolder);
        }

        var uniqueFileName = Guid.NewGuid() + Path.GetExtension(file.FileName);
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