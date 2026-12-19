using System.IO.Compression;
using Backend.Tools.PdfOperations;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Operations = Backend.Tools.PdfOperations.PdfOperations;

namespace PdfOperations.Tests;

public class PdfOperationsTests
{
    private readonly Operations operations = new();

    [Fact]
    public void Merge_PreservesFileAndPageOrder()
    {
        byte[] result = operations.Merge([Pdf(100, 200), Pdf(300)]);
        Assert.Equal(new[] { 100d, 200d, 300d }, Widths(result));
        Assert.Equal(new[] { 2, 1 }, operations.GetPageCounts([Pdf(100, 200), Pdf(300)]));
    }

    [Fact]
    public void Extract_PreservesRequestedPageOrder()
    {
        byte[] result = operations.Extract(Pdf(100, 200, 300, 400), "3-4, 1");
        Assert.Equal(new[] { 300d, 400d, 100d }, Widths(result));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("2-1")]
    [InlineData("1-4")]
    [InlineData("1-2,2")]
    [InlineData("1,")]
    public void Extract_RejectsInvalidOrOverlappingRanges(string ranges)
    {
        Assert.Throws<ArgumentException>(() => operations.Extract(Pdf(100, 200, 300), ranges));
    }

    [Fact]
    public void Split_CreatesOneOrderedPdfPerPage()
    {
        using var archive = new ZipArchive(new MemoryStream(operations.Split(Pdf(100, 200))), ZipArchiveMode.Read);
        Assert.Equal(new[] { "page-0001.pdf", "page-0002.pdf" }, archive.Entries.Select(entry => entry.Name));
        Assert.Equal(new[] { 100d, 200d }, archive.Entries.Select(entry =>
        {
            using var input = entry.Open();
            using var copy = new MemoryStream();
            input.CopyTo(copy);
            return Widths(copy.ToArray()).Single();
        }));
    }

    [Theory]
    [InlineData(90, 180)]
    [InlineData(180, 270)]
    [InlineData(270, 0)]
    public void Rotate_AddsToExistingPageRotation(int degrees, int expected)
    {
        using var source = new PdfDocument();
        source.AddPage().Rotate = 90;
        using var input = new MemoryStream();
        source.Save(input, false);
        using var output = PdfReader.Open(new MemoryStream(operations.Rotate(input.ToArray(), degrees)), PdfDocumentOpenMode.Import);
        Assert.Equal(expected, output.Pages[0].Rotate);
    }

    [Fact]
    public void Organize_ReordersRemovesAndAddsPagesFromAnotherPdf()
    {
        byte[] result = operations.Organize([Pdf(100, 200, 300), Pdf(400, 500)],
            [new(1, 2), new(0, 3), new(0, 1)]);
        Assert.Equal(new[] { 500d, 300d, 100d }, Widths(result));
    }

    [Fact]
    public void Operations_RejectInvalidInputs()
    {
        Assert.Throws<ArgumentException>(() => operations.Merge([Pdf(100)]));
        Assert.Throws<ArgumentException>(() => operations.Rotate(Pdf(100), 45));
        Assert.Throws<ArgumentException>(() => operations.GetPageCounts([[1, 2, 3]]));
        Assert.Throws<ArgumentException>(() => operations.Organize([Pdf(100)], []));
        Assert.Throws<ArgumentException>(() => operations.Organize([Pdf(100)], [new(0, 2)]));
        Assert.Throws<ArgumentException>(() => operations.Organize([Pdf(100)], [new(0, 1), new(0, 1)]));
    }

    [Fact]
    public void Inspect_RejectsPasswordProtectedPdf()
    {
        using var pdf = new PdfDocument();
        pdf.AddPage();
        pdf.SecuritySettings.UserPassword = "test-password";
        using var output = new MemoryStream();
        pdf.Save(output, false);
        Assert.Throws<ArgumentException>(() => operations.GetPageCounts([output.ToArray()]));
    }

    private static byte[] Pdf(params double[] widths)
    {
        using var pdf = new PdfDocument();
        foreach (double width in widths) pdf.AddPage().Width = XUnit.FromPoint(width);
        using var output = new MemoryStream();
        pdf.Save(output, false);
        return output.ToArray();
    }

    private static double[] Widths(byte[] pdf)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        return document.Pages.Cast<PdfPage>().Select(page => page.Width.Point).ToArray();
    }
}
