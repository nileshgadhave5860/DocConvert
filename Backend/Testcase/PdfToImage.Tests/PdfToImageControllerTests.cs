using Backend.BAL.Contracts;
using Backend.api.Controllers;
using Backend.api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace PdfToImage.Tests;

public class PdfToImageControllerTests
{
    [Fact]
    public async Task Upload_ReturnsCreatedJobLocation()
    {
        Guid expectedId = Guid.NewGuid();
        var controller = CreateController(new RecordingService(id: expectedId));
        using var source = new MemoryStream([1]);
        var pdf = new FormFile(source, 0, source.Length, "pdf", "document.pdf");

        var result = Assert.IsType<CreatedAtActionResult>(
            await controller.Upload(pdf, CancellationToken.None));

        Assert.Equal(nameof(PdfToImageController.GetStatus), result.ActionName);
        Assert.Equal(expectedId, Assert.IsType<PdfToImageCreatedResponse>(result.Value).Id);
    }

    [Fact]
    public void Download_ReturnsConflictWhileConversionIsRunning()
    {
        var controller = CreateController(new RecordingService(
            status: new PdfToImageStatus(0, "processing", null)));

        var result = Assert.IsType<ObjectResult>(controller.Download(Guid.NewGuid()));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
    }

    [Fact]
    public void GetStatus_ReturnsNotFoundForUnknownJob()
    {
        var controller = CreateController(new RecordingService());

        var result = Assert.IsType<ObjectResult>(controller.GetStatus(Guid.NewGuid()));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    private static PdfToImageController CreateController(IPdfToImageService service) =>
        new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private sealed class RecordingService(Guid? id = null, PdfToImageStatus? status = null) : IPdfToImageService
    {
        public Task<Guid> UploadPdfAsync(IFormFile pdf, CancellationToken cancellationToken) =>
            Task.FromResult(id ?? Guid.NewGuid());

        public PdfToImageStatus? GetStatus(Guid requestedId) => status;

        public PdfToImageArchive? GetImagesArchive(Guid requestedId) => null;

        public void DeleteJob(Guid requestedId) { }
    }
}
