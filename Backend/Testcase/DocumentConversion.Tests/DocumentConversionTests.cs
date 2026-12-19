using Backend.BAL.Contracts;
using Backend.BAL.Services;
using Backend.Tools.ExcelToPdf;
using Backend.Tools.PdfToExcel;
using Backend.Tools.PdfToImage.Services;
using Backend.Tools.PdfToMarkdown;
using Backend.Tools.PdfToPowerPoint;
using Backend.Tools.PdfToWord.Contracts;
using Backend.Tools.PdfToWord.Services;
using Backend.Tools.PowerPointToPdf;
using Backend.Tools.WordToPdf.Contracts;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PdfSharp.Pdf;

namespace DocumentConversion.Tests;

public class DocumentConversionTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "DocumentConversion.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void PdfToWord_CreatesValidDocxWithOnePageImagePerPdfPage()
    {
        using var pdf = new PdfDocument();
        pdf.AddPage();
        pdf.AddPage();
        using var input = new MemoryStream();
        pdf.Save(input, false);

        var converter = new PdfToWordConvert(new PdfToImageConvert());
        byte[] result = converter.Convert(input.ToArray());

        using var document = WordprocessingDocument.Open(new MemoryStream(result), false);
        Assert.Equal(2, document.MainDocumentPart!.ImageParts.Count());
        Assert.Equal(2, document.MainDocumentPart.Document.Descendants<Drawing>().Count());
        Assert.Empty(new OpenXmlValidator().Validate(document));
    }

    [Theory]
    [InlineData(DocumentConversionType.WordToPdf, "sample.doc")]
    [InlineData(DocumentConversionType.WordToPdf, "sample.docx")]
    [InlineData(DocumentConversionType.PdfToWord, "sample.pdf")]
    public async Task Upload_ConvertsValidFileAndMakesDownloadAvailable(DocumentConversionType type, string name)
    {
        var service = CreateService();
        using var input = new MemoryStream([1, 2, 3]);
        var file = new FormFile(input, 0, input.Length, "file", name);
        Guid id = await service.UploadAsync(type, file, CancellationToken.None);
        var status = await WaitAsync(service, type, id);

        Assert.Equal("completed", status.Status);
        Assert.Equal(100, status.Percentage);
        var result = Assert.IsType<DocumentConversionFile>(service.GetFile(type, id));
        Assert.Equal(new byte[] { 4, 5, 6 }, await File.ReadAllBytesAsync(result.Path));
        Assert.Null(service.GetStatus(type == DocumentConversionType.WordToPdf ?
            DocumentConversionType.PdfToWord : DocumentConversionType.WordToPdf, id));
        service.DeleteJob(type, id);
        Assert.Null(service.GetStatus(type, id));
    }

    [Theory]
    [InlineData(DocumentConversionType.WordToPdf, "test.pdf")]
    [InlineData(DocumentConversionType.PowerPointToPdf, "test.docx")]
    [InlineData(DocumentConversionType.ExcelToPdf, "test.pptx")]
    [InlineData(DocumentConversionType.PdfToPowerPoint, "test.pptx")]
    [InlineData(DocumentConversionType.PdfToExcel, "test.xlsx")]
    [InlineData(DocumentConversionType.PdfToMarkdown, "test.md")]
    public async Task Upload_RejectsWrongExtension(DocumentConversionType type, string name)
    {
        using var input = new MemoryStream([1]);
        var file = new FormFile(input, 0, input.Length, "file", name);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateService().UploadAsync(type, file, CancellationToken.None));
    }

    [Theory]
    [InlineData(DocumentConversionType.PdfToExcel, "tables")]
    [InlineData(DocumentConversionType.PdfToMarkdown, "selectable text")]
    public async Task Upload_ReportsExtractionFailure(DocumentConversionType type, string expectedMessage)
    {
        var service = CreateService();
        using var input = new MemoryStream(PdfExtractionTests.CreatePdf(""));
        Guid id = await service.UploadAsync(type,
            new FormFile(input, 0, input.Length, "file", "empty.pdf"), CancellationToken.None);
        var status = await WaitAsync(service, type, id);

        Assert.Equal("failed", status.Status);
        Assert.Contains(expectedMessage, status.Error);
        Assert.Null(service.GetFile(type, id));
    }

    [Fact]
    public async Task ConversionFailure_IsReportedInStatus()
    {
        var service = CreateService(fail: true);
        using var input = new MemoryStream([1]);
        Guid id = await service.UploadAsync(DocumentConversionType.WordToPdf,
            new FormFile(input, 0, input.Length, "file", "test.docx"), CancellationToken.None);
        var status = await WaitAsync(service, DocumentConversionType.WordToPdf, id);

        Assert.Equal("failed", status.Status);
        Assert.NotNull(status.Error);
        Assert.Null(service.GetFile(DocumentConversionType.WordToPdf, id));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private DocumentConversionService CreateService(bool fail = false) =>
        new(new FakeWordConverter(fail), new FakePdfConverter(), new PowerPointToPdfConvert("soffice"),
            new ExcelToPdfConvert("soffice"), new PdfToPowerPointConvert(new PdfToImageConvert(), "soffice"),
            new PdfToExcelConvert(), new PdfToMarkdownConvert(), NullLogger<DocumentConversionService>.Instance, root);

    private static async Task<DocumentConversionStatus> WaitAsync(
        IDocumentConversionService service, DocumentConversionType type, Guid id)
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            var status = service.GetStatus(type, id);
            if (status?.Status != "processing") return Assert.IsType<DocumentConversionStatus>(status);
            await Task.Delay(10);
        }
        throw new TimeoutException("Conversion did not finish in time.");
    }

    private sealed class FakeWordConverter(bool fail = false) : IWordToPdfConvert
    {
        public Task<byte[]> ConvertAsync(byte[] document, string extension, CancellationToken cancellationToken = default)
        {
            if (fail) throw new InvalidOperationException("test failure");
            return Task.FromResult<byte[]>([4, 5, 6]);
        }
    }

    private sealed class FakePdfConverter : IPdfToWordConvert
    {
        public byte[] Convert(byte[] pdf) => [4, 5, 6];
    }
}
