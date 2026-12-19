using Backend.Tools.PdfOcr;
using Microsoft.AspNetCore.Mvc;
using PDFtoImage.Exceptions;
using Tesseract;

namespace Backend.api.Controllers;

/// <summary>Creates searchable PDFs using local English OCR.</summary>
[ApiController]
[Route("api/[controller]")]
public sealed class PdfOcrController(IPdfOcr ocr, ILogger<PdfOcrController> logger) : ControllerBase
{
    private const long MaxUploadBytes = 500L * 1024 * 1024;

    /// <summary>Flattens PDF pages to images and adds an English OCR text layer.</summary>
    [HttpPost("convert")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Convert(IFormFile file, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            if (file is null || file.Length == 0 || !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a non-empty PDF file.");
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            return File(await ocr.ConvertAsync(buffer.ToArray(), cancellationToken), "application/pdf", "searchable.pdf");
        }
        catch (Exception exception) when (exception is ArgumentException or PdfException)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid PDF",
                detail: "The PDF is invalid, unsupported, or password-protected.");
        }
        catch (Exception exception) when (exception is InvalidOperationException or TesseractException or DllNotFoundException or TypeInitializationException)
        {
            logger.LogError(exception, "OCR engine is unavailable or failed");
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "OCR unavailable",
                detail: "The OCR engine or English language data is unavailable, or OCR failed.");
        }
    }
}
