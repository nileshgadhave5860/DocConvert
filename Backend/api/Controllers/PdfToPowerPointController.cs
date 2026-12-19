using Backend.BAL.Contracts;
using Backend.api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PdfToPowerPointController(IDocumentConversionService service)
    : DocumentConversionControllerBase(service, DocumentConversionType.PdfToPowerPoint)
{
    /// <summary>Uploads a PDF and starts conversion to a PPTX with a non-editable image on each slide.</summary>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [ProducesResponseType(typeof(DocumentConversionCreatedResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Upload(IFormFile file, CancellationToken cancellationToken) => UploadCore(file, cancellationToken);

    /// <summary>Gets the PDF-to-PowerPoint conversion status.</summary>
    [HttpGet("status/{id:guid}")]
    [ProducesResponseType(typeof(DocumentConversionStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult GetStatus(Guid id) => StatusCore(id);

    /// <summary>Downloads the completed presentation.</summary>
    [HttpGet("download/{id:guid}")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/vnd.openxmlformats-officedocument.presentationml.presentation")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Download(Guid id) => DownloadCore(id);
}
