using System.Text.Json;
using Backend.Tools.PdfOperations;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers;

/// <summary>Combines, splits, rotates, and reorganizes PDF pages.</summary>
[ApiController]
[Route("api/[controller]")]
public sealed class PdfOperationsController(IPdfOperations operations) : ControllerBase
{
    private const long MaxUploadBytes = 500L * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Returns the page count of each PDF in upload order.</summary>
    [HttpPost("inspect")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(PdfPageCountsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Inspect(List<IFormFile> files, CancellationToken cancellationToken) =>
        Execute(async () => Ok(new PdfPageCountsResponse(operations.GetPageCounts(await ReadFilesAsync(files, cancellationToken)))));

    /// <summary>Merges at least two PDFs in upload order.</summary>
    [HttpPost("merge")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Merge(List<IFormFile> files, CancellationToken cancellationToken) =>
        Execute(async () => File(operations.Merge(await ReadFilesAsync(files, cancellationToken)), "application/pdf", "merged.pdf"));

    /// <summary>Extracts a comma-separated selection such as 1-3, 5 into a PDF.</summary>
    [HttpPost("extract")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Extract(IFormFile file, [FromForm] string ranges, CancellationToken cancellationToken) =>
        Execute(async () => File(operations.Extract((await ReadFilesAsync([file], cancellationToken))[0], ranges), "application/pdf", "extracted.pdf"));

    /// <summary>Splits a PDF into one PDF per page inside a ZIP archive.</summary>
    [HttpPost("split")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/zip")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Split(IFormFile file, CancellationToken cancellationToken) =>
        Execute(async () => File(operations.Split((await ReadFilesAsync([file], cancellationToken))[0]), "application/zip", "pages.zip"));

    /// <summary>Rotates every page clockwise by 90, 180, or 270 degrees.</summary>
    [HttpPost("rotate")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Rotate(IFormFile file, [FromForm] int degrees, CancellationToken cancellationToken) =>
        Execute(async () => File(operations.Rotate((await ReadFilesAsync([file], cancellationToken))[0], degrees), "application/pdf", "rotated.pdf"));

    /// <summary>Produces a PDF from ordered page selections across uploaded files.</summary>
    /// <remarks>Pages is a JSON array with zero-based fileIndex and one-based pageNumber.</remarks>
    [HttpPost("organize")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Organize(List<IFormFile> files, [FromForm] string pages, CancellationToken cancellationToken) =>
        Execute(async () =>
        {
            PageSelection[] selection;
            try
            {
                selection = JsonSerializer.Deserialize<PageSelection[]>(pages, JsonOptions) ??
                    throw new ArgumentException("Page selections are required.");
            }
            catch (JsonException exception)
            {
                throw new ArgumentException("Page selections must be a valid JSON array.", exception);
            }
            return File(operations.Organize(await ReadFilesAsync(files, cancellationToken), selection),
                "application/pdf", "organized.pdf");
        });

    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid PDF request", detail: exception.Message);
        }
    }

    private static async Task<IReadOnlyList<byte[]>> ReadFilesAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken)
    {
        if (files.Count == 0) throw new ArgumentException("Select at least one PDF file.");
        var result = new List<byte[]>(files.Count);
        foreach (var file in files)
        {
            if (file is null || file.Length == 0 || !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select non-empty PDF files only.");
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            result.Add(buffer.ToArray());
        }
        return result;
    }
}

/// <summary>Page counts in the same order as the uploaded PDFs.</summary>
public sealed record PdfPageCountsResponse(IReadOnlyList<int> PageCounts);
