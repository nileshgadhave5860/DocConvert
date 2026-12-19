using Backend.Tools.PdfToImage.Services;
using PdfSharp.Pdf;
using System.Runtime.Versioning;

namespace PdfToImage.Tests;

[SupportedOSPlatform("windows")]
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("macos")]
public class PdfToImageConvertTests
{
    private readonly PdfToImageConvert converter = new();

    [Fact]
    public void ConvertPdfToPngImages_RendersEachPageInOrder()
    {
        byte[] pdf = CreatePdf(2);

        IReadOnlyList<byte[]> images = converter.ConvertPdfToPngImages(pdf, dpi: 72);

        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.Equal(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, image.Take(8)));
    }

    [Fact]
    public void ConvertPdfToPngImages_RejectsEmptyInputAndInvalidDpi()
    {
        Assert.Throws<ArgumentNullException>(() => converter.ConvertPdfToPngImages(null!));
        Assert.Throws<ArgumentException>(() => converter.ConvertPdfToPngImages([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertPdfToPngImages(CreatePdf(1), dpi: 0));
    }

    private static byte[] CreatePdf(int pageCount)
    {
        using var document = new PdfDocument();
        for (int page = 0; page < pageCount; page++)
        {
            document.AddPage();
        }

        using var output = new MemoryStream();
        document.Save(output, closeStream: false);
        return output.ToArray();
    }
}
