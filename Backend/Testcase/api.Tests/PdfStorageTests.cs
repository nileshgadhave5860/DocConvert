using Backend.api.Controllers;
using Backend.BAL.Contracts;
using Backend.BAL.Services;
using Backend.Tools.ImageToPdf.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace api.Tests;

public class PdfStorageTests
{
    [Fact]
    public void DownloadPdf_ReturnsStoredFileAndRejectsUnknownId()
    {
        using var storage = new ImageToPdfService(new ImageToPdfConvert());
        var controller = new ImageToPdfController(storage);
        var id = storage.StorePdf([1, 2, 3], "report.pdf");

        var file = Assert.IsType<FileContentResult>(controller.DownloadPdf(id));
        Assert.Equal(new byte[] { 1, 2, 3 }, file.FileContents);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("report.pdf", file.FileDownloadName);
        var notFound = Assert.IsType<ObjectResult>(controller.DownloadPdf(Guid.NewGuid()));
        Assert.Equal(StatusCodes.Status404NotFound, notFound.StatusCode);
    }

    [Fact]
    public void Store_EnforcesCapacityUntilSevenDayExpiry()
    {
        var clock = new TestClock();
        using var storage = new ImageToPdfService(new ImageToPdfConvert(), clock, capacityBytes: 3);
        var id = storage.StorePdf([1, 2, 3], "first.pdf");

        Assert.Throws<PdfStorageFullException>(() => storage.StorePdf([4], "second.pdf"));
        clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromTicks(1));
        Assert.NotNull(storage.FindPdf(id));
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Null(storage.FindPdf(id));
        var nextId = storage.StorePdf([4], "second.pdf");
        Assert.NotNull(storage.FindPdf(nextId));
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
