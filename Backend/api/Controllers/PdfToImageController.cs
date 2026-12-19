using Backend.BAL.Contracts;
using Backend.api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public sealed class PdfToImageController(IPdfToImageService service) : ControllerBase
    {
        private const long MaxUploadBytes = 500L * 1024 * 1024;

        /// <summary>Uploads a PDF and starts rendering its pages as PNG images.</summary>
        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        [ProducesResponseType(typeof(PdfToImageCreatedResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Upload(IFormFile pdf, CancellationToken cancellationToken)
        {
            try
            {
                Guid id = await service.UploadPdfAsync(pdf, cancellationToken);
                return CreatedAtAction(nameof(GetStatus), new { id }, new PdfToImageCreatedResponse(id));
            }
            catch (ArgumentException exception)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid PDF upload",
                    detail: exception.Message);
            }
        }

        /// <summary>Gets the conversion status for an uploaded PDF.</summary>
        [HttpGet("status/{id:guid}")]
        [ProducesResponseType(typeof(PdfToImageStatusResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public IActionResult GetStatus(Guid id)
        {
            var status = service.GetStatus(id);
            if (status is null)
            {
                return NotFoundProblem();
            }

            return Ok(new PdfToImageStatusResponse(status.Percentage, status.Status, status.Error));
        }

        /// <summary>Downloads the rendered pages as a ZIP once conversion is complete.</summary>
        [HttpGet("download/{id:guid}")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/zip")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public IActionResult Download(Guid id)
        {
            var status = service.GetStatus(id);
            if (status is null)
            {
                return NotFoundProblem();
            }

            var archive = service.GetImagesArchive(id);
            if (archive is null)
            {
                string detail = status.Error ??
                    $"Conversion is at {status.Percentage}% ({status.Status}).";
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Images not ready", detail: detail);
            }

            Response.OnCompleted(() =>
            {
                if (!HttpContext.RequestAborted.IsCancellationRequested)
                {
                    service.DeleteJob(id);
                }
                return Task.CompletedTask;
            });
            return PhysicalFile(archive.Path, "application/zip", archive.FileName);
        }

        private ObjectResult NotFoundProblem() => Problem(statusCode: StatusCodes.Status404NotFound,
            title: "ID not found", detail: "No PDF upload exists for this ID.");
    }
}