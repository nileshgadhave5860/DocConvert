using Backend.Tools.PdfOptimize;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers;

/// <summary>Compresses or attempts to repair PDF files locally using qpdf.</summary>
[ApiController]
[Route("api/[controller]")]
public sealed class PdfOptimizeController(IPdfOptimize optimizer, ILogger<PdfOptimizeController> logger) : ControllerBase
{
    private const long MaxUploadBytes = 500L * 1024 * 1024;

    /// <summary>Losslessly compresses a PDF when a smaller result is possible.</summary>
    [HttpPost("compress")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Compress(IFormFile file, CancellationToken cancellationToken) =>
        Process(file, optimizer.CompressAsync, "compressed.pdf", cancellationToken);

    /// <summary>Attempts to recover a damaged PDF; some content may be lost.</summary>
    [HttpPost("repair")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Repair(IFormFile file, CancellationToken cancellationToken) =>
        Process(file, optimizer.RepairAsync, "repaired.pdf", cancellationToken);

    private async Task<IActionResult> Process(IFormFile file, Func<byte[], CancellationToken, Task<byte[]>> action,
        string filename, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            if (file is null || file.Length == 0 || !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a non-empty PDF file.");
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            return File(await action(buffer.ToArray(), cancellationToken), "application/pdf", filename);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "PDF processing failed", detail: exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "PDF processor is unavailable or returned invalid output");
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "PDF processor unavailable",
                detail: "The server could not run the PDF processor.");
        }
        catch (TimeoutException exception)
        {
            logger.LogWarning(exception, "PDF processing timed out");
            return Problem(statusCode: StatusCodes.Status504GatewayTimeout, title: "PDF processing timed out");
        }
    }
}
