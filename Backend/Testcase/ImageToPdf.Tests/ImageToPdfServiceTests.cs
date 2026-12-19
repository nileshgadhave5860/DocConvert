using Backend.Tools.ImageToPdf.Services;
using PdfSharp.Pdf.IO;

namespace ImageToPdf.Tests;

public class ImageToPdfServiceTests
{
    private readonly ImageToPdfConvert service = new();

    [Theory]
    [InlineData(40, 20)]
    [InlineData(20, 40)]
    public void ConvertImageToPdf_CreatesPageMatchingImageDimensions(int width, int height)
    {
        byte[] pdf = service.ConvertImageToPdf(CreateBitmap(width, height));

        using var stream = new MemoryStream(pdf);
        using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        Assert.Single(document.Pages);
        Assert.Equal(width * 0.75, document.Pages[0].Width.Point, 2);
        Assert.Equal(height * 0.75, document.Pages[0].Height.Point, 2);
    }

    [Fact]
    public void ConvertImageToPdf_PreservesJpegData()
    {
        byte[] image = Convert.FromBase64String(
            "/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAEAAgDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwD8qqKKKAP/2Q==");

        byte[] pdf = service.ConvertImageToPdf(image);

        Assert.True(pdf.AsSpan().IndexOf(image) >= 0);
    }

    [Fact]
    public void ConvertImageToPdf_AcceptsTransparentPng()
    {
        byte[] image = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAECAYAAACzzX7wAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAAMSURBVBhXY2AYeAAAAIQAAZZ8vGUAAAAASUVORK5CYII=");

        using var stream = new MemoryStream(service.ConvertImageToPdf(image));
        using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        Assert.Single(document.Pages);
        Assert.Equal(6, document.Pages[0].Width.Point);
        Assert.Equal(3, document.Pages[0].Height.Point);
    }

    [Fact]
    public void ConvertImageToPdf_LimitsPageSizeForVeryWideImages()
    {
        using var stream = new MemoryStream(service.ConvertImageToPdf(CreateBitmap(20000, 4)));
        using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);

        Assert.Equal(14400, document.Pages[0].Width.Point);
        Assert.Equal(3, document.Pages[0].Height.Point);
    }

    [Fact]
    public void ConvertImageToPdf_RejectsInvalidInput()
    {
        Assert.Throws<ArgumentNullException>(() => service.ConvertImageToPdf((byte[])null!));
        Assert.Throws<ArgumentException>(() => service.ConvertImageToPdf(Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() => service.ConvertImageToPdf([1, 2, 3]));
    }

    [Fact]
    public void ConvertImageToPdf_CreatesPagesInImageOrder()
    {
        byte[][] images = [CreateBitmap(40, 20), CreateBitmap(20, 40)];
        var progress = new List<(int Converted, int Total)>();

        using var stream = new MemoryStream(service.ConvertImageToPdf(images,
            (converted, total) => progress.Add((converted, total))));
        using var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        Assert.Equal(2, document.PageCount);
        Assert.Equal(30, document.Pages[0].Width.Point);
        Assert.Equal(15, document.Pages[0].Height.Point);
        Assert.Equal(15, document.Pages[1].Width.Point);
        Assert.Equal(30, document.Pages[1].Height.Point);
        Assert.Equal(new[] { (1, 2), (2, 2) }, progress);
    }

    [Fact]
    public void ConvertImageToPdf_RejectsEmptyImageListsAndEntries()
    {
        Assert.Throws<ArgumentException>(() => service.ConvertImageToPdf(Array.Empty<byte[]>()));
        Assert.Throws<ArgumentException>(() => service.ConvertImageToPdf(new byte[][] { [] }));
        Assert.Throws<ArgumentException>(() => service.ConvertImageToPdf(new byte[][] { null! }));
    }

    private static byte[] CreateBitmap(int width, int height)
    {
        int rowSize = (width * 3 + 3) & ~3;
        int pixelSize = rowSize * height;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0x4D42);
        writer.Write(54 + pixelSize);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(0);
        writer.Write(pixelSize);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(new byte[pixelSize]);
        return stream.ToArray();
    }
}
