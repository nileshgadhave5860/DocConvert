using System.IO.Compression;
using Backend.BAL.Contracts;
using Backend.BAL.Services;
using Backend.Tools.PdfToImage.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace PdfToImage.Tests;

public class PdfToImageServiceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "PdfToImage.Tests", Guid.NewGuid().ToString("N"));
    private readonly PdfToImageService service;

    public PdfToImageServiceTests()
    {
        service = new PdfToImageService(new RecordingConverter(), NullLogger<PdfToImageService>.Instance, root);
    }

    [Fact]
    public async Task UploadPdfAsync_CreatesArchiveWithOnePngPerPage()
    {
        using var source = new MemoryStream([1, 2, 3]);
        var pdf = new FormFile(source, 0, source.Length, "pdf", "document.pdf");

        Guid id = await service.UploadPdfAsync(pdf, CancellationToken.None);
        PdfToImageStatus status = await WaitForCompletionAsync(id);

        Assert.Equal(100, status.Percentage);
        Assert.Equal("completed", status.Status);

        PdfToImageArchive archive = Assert.IsType<PdfToImageArchive>(service.GetImagesArchive(id));
        using var zip = ZipFile.OpenRead(archive.Path);
        Assert.Equal(new[] { "page-0001.png", "page-0002.png" },
            zip.Entries.Select(entry => entry.FullName));
        using var firstPage = zip.Entries[0].Open();
        using var contents = new MemoryStream();
        firstPage.CopyTo(contents);
        Assert.Equal(new byte[] { 137, 80, 78, 71 }, contents.ToArray());
    }

    [Fact]
    public async Task UploadPdfAsync_RejectsEmptyAndNonPdfFiles()
    {
        using var emptySource = new MemoryStream();
        var emptyPdf = new FormFile(emptySource, 0, 0, "pdf", "empty.pdf");
        await Assert.ThrowsAsync<ArgumentException>(() => service.UploadPdfAsync(emptyPdf, CancellationToken.None));

        using var source = new MemoryStream([1]);
        var textFile = new FormFile(source, 0, source.Length, "pdf", "document.txt");
        await Assert.ThrowsAsync<ArgumentException>(() => service.UploadPdfAsync(textFile, CancellationToken.None));
    }

    [Fact]
    public void GetStatus_UnknownJobReturnsNull()
    {
        Assert.Null(service.GetStatus(Guid.NewGuid()));
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private async Task<PdfToImageStatus> WaitForCompletionAsync(Guid id)
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            PdfToImageStatus? status = service.GetStatus(id);
            if (status?.Status != "processing")
            {
                return Assert.IsType<PdfToImageStatus>(status);
            }

            await Task.Delay(10);
        }

        throw new TimeoutException("PDF conversion did not finish in time.");
    }

    private sealed class RecordingConverter : IPdfToImageConvert
    {
        public IReadOnlyList<byte[]> ConvertPdfToPngImages(byte[] pdfBytes, int dpi = 150)
        {
            Assert.Equal(new byte[] { 1, 2, 3 }, pdfBytes);
            return [[137, 80, 78, 71], [137, 80, 78, 71]];
        }
    }
}
