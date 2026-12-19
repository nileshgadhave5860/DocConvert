using Backend.Tools.PdfSecurity;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers;

/// <summary>Protects PDFs and removes protection using the owner password.</summary>
[ApiController]
[Route("api/[controller]")]
public sealed class PdfSecurityController(IPdfSecurity security) : ControllerBase
{
    private const long MaxUploadBytes = 500L * 1024 * 1024;

    /// <summary>Protects a PDF with an AES-256 password.</summary>
    [HttpPost("protect")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Protect(IFormFile file, [FromForm] string password, CancellationToken cancellationToken) =>
        Process(file, password, security.Protect, "protected.pdf", cancellationToken);

    /// <summary>Removes PDF protection using the owner password.</summary>
    [HttpPost("unlock")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Unlock(IFormFile file, [FromForm] string password, CancellationToken cancellationToken) =>
        Process(file, password, security.Unlock, "unlocked.pdf", cancellationToken);

    private async Task<IActionResult> Process(IFormFile file, string password, Func<byte[], string, byte[]> process,
        string filename, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            if (file is null || file.Length == 0 || !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a non-empty PDF file.");
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            return File(process(buffer.ToArray(), password), "application/pdf", filename);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid PDF request", detail: exception.Message);
        }
    }
}
