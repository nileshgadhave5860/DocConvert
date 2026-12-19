using System.Text;
using System.Runtime.Versioning;
using Backend.Tools.PdfToImage.Services;
using Backend.Tools.ImageToPdf.Services;
using UglyToad.PdfPig;
using Ocr = Backend.Tools.PdfOcr.PdfOcr;

namespace PdfOcr.Tests;

public sealed class OcrFactAttribute : FactAttribute
{
    public OcrFactAttribute()
    {
        string? path = Environment.GetEnvironmentVariable("TESSDATA_PATH");
        if (path is null || !File.Exists(Path.Combine(path, "eng.traineddata")) ||
            !File.Exists(Path.Combine(path, "pdf.ttf")))
            Skip = "Set TESSDATA_PATH to a directory containing eng.traineddata and pdf.ttf.";
    }
}

[SupportedOSPlatform("windows")]
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("macos")]
public class PdfOcrTests
{
    [OcrFact]
    public async Task Convert_ProducesSearchableTextAndPreservesPageSize()
    {
        var renderer = new PdfToImageConvert();
        byte[] image = renderer.ConvertPdfToPngImages(CreatePdf(), 150).Single();
        byte[] scanned = new ImageToPdfConvert().ConvertImageToPdf(image);
        using var source = PdfDocument.Open(scanned);
        Assert.True(string.IsNullOrWhiteSpace(source.GetPage(1).Text));
        var converter = new Ocr(renderer, Environment.GetEnvironmentVariable("TESSDATA_PATH")!);
        byte[] result = await converter.ConvertAsync(scanned, CancellationToken.None);
        using var output = PdfDocument.Open(result);
        Assert.Equal(1, output.NumberOfPages);
        var page = output.GetPage(1);
        Assert.Contains("HELLO", page.Text, StringComparison.OrdinalIgnoreCase);
        Assert.InRange(page.Width, source.GetPage(1).Width - 1, source.GetPage(1).Width + 1);
        Assert.InRange(page.Height, source.GetPage(1).Height - 1, source.GetPage(1).Height + 1);
    }

    [Fact]
    public async Task Convert_ReportsMissingOcrData()
    {
        var converter = new Ocr(new PdfToImageConvert(), Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => converter.ConvertAsync([1], CancellationToken.None));
    }

    private static byte[] CreatePdf()
    {
        string content = "BT /F1 30 Tf 35 300 Td (HELLO WORLD) Tj ET";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream"
        ];
        using var output = new MemoryStream();
        void Write(string text) => output.Write(Encoding.ASCII.GetBytes(text));
        Write("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        for (int i = 0; i < objects.Length; i++)
        {
            offsets.Add(output.Position);
            Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        long xref = output.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (long offset in offsets.Skip(1)) Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return output.ToArray();
    }
}
