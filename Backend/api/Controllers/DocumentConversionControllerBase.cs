using Backend.BAL.Contracts;
using Backend.api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Backend.api.Controllers;

public abstract class DocumentConversionControllerBase(IDocumentConversionService service, DocumentConversionType type) : ControllerBase
{
    protected const long MaxUploadBytes = 500L * 1024 * 1024;

    protected async Task<IActionResult> UploadCore(IFormFile file, CancellationToken cancellationToken)
    {
        try
        {
            Guid id = await service.UploadAsync(type, file, cancellationToken);
            return CreatedAtAction("GetStatus", new { id }, new DocumentConversionCreatedResponse(id));
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid upload", detail: exception.Message);
        }
    }

    protected IActionResult StatusCore(Guid id)
    {
        var status = service.GetStatus(type, id);
        return status is null ? Missing() : Ok(new DocumentConversionStatusResponse(status.Percentage, status.Status, status.Error));
    }

    protected IActionResult DownloadCore(Guid id)
    {
        var status = service.GetStatus(type, id);
        if (status is null) return Missing();
        var file = service.GetFile(type, id);
        if (file is null)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Document not ready",
                detail: status.Error ?? $"Conversion is {status.Status}.");
        Response.OnCompleted(() =>
        {
            if (!HttpContext.RequestAborted.IsCancellationRequested) service.DeleteJob(type, id);
            return Task.CompletedTask;
        });
        return PhysicalFile(file.Path, file.ContentType, file.FileName);
    }

    private ObjectResult Missing() => Problem(statusCode: StatusCodes.Status404NotFound,
        title: "ID not found", detail: "No document upload exists for this ID.");
}
