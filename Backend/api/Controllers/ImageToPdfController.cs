using Backend.BAL.Contracts;
using Backend.api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ImageToPdfController(IImageToPdfService service) : ControllerBase
    {
        private const long MaxUploadBytes = 500L * 1024 * 1024;

        /// <summary>1) Uploads one or more images (kept in the given order) and returns the ID used by all other calls.</summary>
        /// <remarks>Upload progress is reported by the client (e.g. XHR/axios upload progress events).</remarks>
        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        [ProducesResponseType(typeof(PdfCreatedResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Upload(List<IFormFile> images)
        {
            try
            {
                Guid id = await service.UploadImagesAsync(images, HttpContext.RequestAborted);
                return CreatedAtAction(nameof(GetStatus), new { id }, new PdfCreatedResponse(id));
            }
            catch (ArgumentException exception)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid image data",
                    detail: exception.Message);
            }
        }

        /// <summary>Adds more images to an existing upload ID, after the images already stored.</summary>
        [HttpPost("upload/{id:guid}")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        [ProducesResponseType(typeof(ImageCountResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AddImages(Guid id, List<IFormFile> images)
        {
            try
            {
                int? total = await service.AddImagesAsync(id, images, HttpContext.RequestAborted);
                return total is null ? NotFoundProblem() : Ok(new ImageCountResponse(id, total.Value));
            }
            catch (ArgumentException exception)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid image data",
                    detail: exception.Message);
            }
            catch (InvalidOperationException exception)
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Upload closed",
                    detail: exception.Message);
            }
        }

        /// <summary>Lists the images stored for the ID, in conversion order.</summary>
        [HttpGet("images/{id:guid}")]
        [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public IActionResult GetImages(Guid id)
        {
            var images = service.GetImages(id);
            return images is null ? NotFoundProblem() : Ok(images);
        }

        /// <summary>2) Starts the conversion in the background for the uploaded ID.</summary>
        [HttpPost("convert/{id:guid}")]
        [ProducesResponseType(typeof(PdfProgressResponse), StatusCodes.Status202Accepted)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public IActionResult Convert(Guid id)
        {
            if (!service.StartConversion(id)) return NotFoundProblem();
            var status = service.GetStatus(id)!;
            return Accepted(new PdfProgressResponse(status.Percentage, status.Status));
        }

        /// <summary>3) Returns the conversion percentage and status for the ID.</summary>
        [HttpGet("status/{id:guid}")]
        [ProducesResponseType(typeof(PdfProgressResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public IActionResult GetStatus(Guid id)
        {
            var status = service.GetStatus(id);
            if (status is null) return NotFoundProblem();
            return Ok(new PdfProgressResponse(status.Percentage, status.Status));
        }

        /// <summary>4) Downloads the PDF once the status is 100%, under the given file name, then deletes it from the server.</summary>
        [HttpGet("download/{id:guid}")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/pdf")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public IActionResult Download(Guid id, [FromQuery] string? fileName = null)
        {
            var status = service.GetStatus(id);
            if (status is null) return NotFoundProblem();

            var pdf = status.Percentage == 100 ? service.GetPdf(id, fileName) : null;
            if (pdf is null)
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "PDF not ready",
                    detail: $"Conversion is at {status.Percentage}% ({status.Status}).");
            }

            // Keep the files if the client disconnected, so the download can be retried.
            Response.OnCompleted(() =>
            {
                if (!HttpContext.RequestAborted.IsCancellationRequested) service.DeleteJob(id);
                return Task.CompletedTask;
            });
            return PhysicalFile(pdf.Path, "application/pdf", pdf.FileName);
        }

        private ObjectResult NotFoundProblem() => Problem(statusCode: StatusCodes.Status404NotFound,
            title: "ID not found", detail: "No upload exists for this ID.");
    }
}
