using Backend.api.Controllers;
using Backend.api.Models;
using Backend.BAL.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace api.Tests;

public class ImageToPdfControllerTests
{
    [Fact]
    public async Task ConvertImageToPdf_PassesUploadedFilesInOrder()
    {
        var service = new RecordingService();
        var controller = new ImageToPdfController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var images = new List<IFormFile> { CreateFile([1, 2]), CreateFile([3, 4]) };

        var result = await controller.ConvertImageToPdf(images);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var response = Assert.IsType<PdfCreatedResponse>(created.Value);
        Assert.Equal(nameof(ImageToPdfController.DownloadPdf), created.ActionName);
        Assert.Equal(response.Id, created.RouteValues!["id"]);
        Assert.Equal("images.pdf", service.FindPdf(response.Id)!.FileName);
        Assert.Same(images[0], service.Images![0]);
        Assert.Same(images[1], service.Images[1]);
    }

    [Fact]
    public async Task ConvertImageToPdf_ReturnsDownloadOnlyAfterConversionCompletes()
    {
        var conversion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new RecordingService(conversion: conversion.Task);
        var controller = new ImageToPdfController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var jobId = Guid.NewGuid();
        var request = controller.ConvertImageToPdf([CreateFile([1])], "report", jobId);
        Assert.False(request.IsCompleted);
        Assert.Equal(new PdfProgressResponse(0, "processing"),
            Assert.IsType<PdfProgressResponse>(Assert.IsType<OkObjectResult>(controller.GetProgress(jobId)).Value));
        service.ReportProgress(1, 2);
        Assert.Equal(new PdfProgressResponse(47, "processing"),
            Assert.IsType<PdfProgressResponse>(Assert.IsType<OkObjectResult>(controller.GetProgress(jobId)).Value));

        conversion.SetResult([37, 80, 68, 70]);
        var created = Assert.IsType<CreatedAtActionResult>(await request);
        Assert.Equal(new PdfProgressResponse(100, "completed"),
            Assert.IsType<PdfProgressResponse>(Assert.IsType<OkObjectResult>(controller.GetProgress(jobId)).Value));
        var id = Assert.IsType<PdfCreatedResponse>(created.Value).Id;
        var download = Assert.IsType<FileContentResult>(controller.DownloadPdf(id));
        Assert.Equal("report.pdf", download.FileDownloadName);
        Assert.Equal(new byte[] { 37, 80, 68, 70 }, download.FileContents);
    }

    [Fact]
    public async Task ConvertImageToPdf_ReportsFailureAndRejectsDuplicateJob()
    {
        var conversion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new RecordingService(conversion: conversion.Task);
        var controller = new ImageToPdfController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var jobId = Guid.NewGuid();
        var request = controller.ConvertImageToPdf([CreateFile([1])], jobId: jobId);
        var duplicate = Assert.IsType<ObjectResult>(await controller.ConvertImageToPdf([CreateFile([1])], jobId: jobId));
        Assert.Equal(StatusCodes.Status409Conflict, duplicate.StatusCode);

        conversion.SetException(new ArgumentException("Invalid image"));
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(await request).StatusCode);
        Assert.Equal(new PdfProgressResponse(0, "failed"),
            Assert.IsType<PdfProgressResponse>(Assert.IsType<OkObjectResult>(controller.GetProgress(jobId)).Value));
        Assert.Equal(StatusCodes.Status404NotFound,
            Assert.IsType<ObjectResult>(controller.GetProgress(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task ConvertImageToPdf_RejectsMissingOrEmptyFiles()
    {
        var service = new RecordingService();
        var controller = new ImageToPdfController(service);

        var missing = Assert.IsType<ObjectResult>(
            await controller.ConvertImageToPdf([]));
        var empty = Assert.IsType<ObjectResult>(
            await controller.ConvertImageToPdf([CreateFile([])]));

        Assert.Equal(StatusCodes.Status400BadRequest, missing.StatusCode);
        Assert.Equal(StatusCodes.Status400BadRequest, empty.StatusCode);
        Assert.Null(service.Images);
    }

    [Theory]
    [InlineData("report", "report.pdf")]
    [InlineData("report.PDF", "report.PDF")]
    [InlineData("  my report  ", "my report.pdf")]
    public async Task ConvertImageToPdf_UsesRequestedDownloadName(string requested, string expected)
    {
        var service = new RecordingService();
        var controller = new ImageToPdfController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.ConvertImageToPdf([CreateFile([1])], requested);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var id = Assert.IsType<PdfCreatedResponse>(created.Value).Id;
        Assert.Equal(expected, service.FindPdf(id)!.FileName);
    }

    [Theory]
    [InlineData("../report.pdf")]
    [InlineData("folder\\report.pdf")]
    [InlineData("report\r\n.pdf")]
    public async Task ConvertImageToPdf_RejectsUnsafeDownloadNames(string fileName)
    {
        var service = new RecordingService();
        var controller = new ImageToPdfController(service);

        var result = await controller.ConvertImageToPdf([CreateFile([1])], fileName);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Null(service.Images);
    }

    [Fact]
    public async Task ConvertImageToPdf_ReturnsUnavailableWhenStorageIsFull()
    {
        var controller = new ImageToPdfController(new RecordingService(capacityBytes: 1))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.ConvertImageToPdf([CreateFile([1])]);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    private static IFormFile CreateFile(byte[] bytes) =>
        new FormFile(new MemoryStream(bytes), 0, bytes.Length, "images", "image.png");

    private sealed class RecordingService(long capacityBytes = long.MaxValue, Task<byte[]>? conversion = null) : IImageToPdfService
    {
        public IReadOnlyList<IFormFile>? Images { get; private set; }
        private readonly Dictionary<Guid, PdfFile> _files = new();
        private readonly Dictionary<Guid, PdfProgress> _progress = new();
        private Action<int, int>? _reportProgress;

        public byte[] ConvertImageToPdf(byte[] imageBytes) => throw new NotSupportedException();

        public byte[] ConvertImageToPdf(IReadOnlyList<byte[]> images) => throw new NotSupportedException();

        public Task<byte[]> ConvertImageToPdfAsync(IReadOnlyList<IFormFile> images, CancellationToken cancellationToken,
            Action<int, int>? onImageConverted = null)
        {
            Images = images;
            _reportProgress = onImageConverted;
            return conversion ?? Task.FromResult<byte[]>([37, 80, 68, 70]);
        }

        public void ReportProgress(int converted, int total) => _reportProgress!(converted, total);
        public bool StartProgress(Guid id) => _progress.TryAdd(id, new PdfProgress(0, "processing"));
        public void UpdateProgress(Guid id, int percentage) => _progress[id] = new PdfProgress(percentage, "processing");
        public void FinishProgress(Guid id, bool succeeded) =>
            _progress[id] = new PdfProgress(succeeded ? 100 : _progress[id].Percentage, succeeded ? "completed" : "failed");
        public PdfProgress? FindProgress(Guid id) => _progress.GetValueOrDefault(id);

        public Guid StorePdf(byte[] content, string fileName)
        {
            if (content.LongLength > capacityBytes)
            {
                throw new PdfStorageFullException();
            }

            var id = Guid.NewGuid();
            _files.Add(id, new PdfFile(content, fileName));
            return id;
        }

        public PdfFile? FindPdf(Guid id) => _files.GetValueOrDefault(id);
    }
}
