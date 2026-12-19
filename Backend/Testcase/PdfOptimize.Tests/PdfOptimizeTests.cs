using System.Text;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf;
using Optimizer = Backend.Tools.PdfOptimize.PdfOptimize;

namespace PdfOptimize.Tests;

public sealed class QpdfFactAttribute : FactAttribute
{
    public QpdfFactAttribute()
    {
        if (!File.Exists(Environment.GetEnvironmentVariable("QPDF_EXECUTABLE")))
            Skip = "Set QPDF_EXECUTABLE to the qpdf executable to run these integration tests.";
    }
}

public class PdfOptimizeTests
{
    [QpdfFact]
    public async Task Compress_ReducesSizeAndPreservesPages()
    {
        var (pdf, _) = CreatePdf();
        var optimizer = new Optimizer(Environment.GetEnvironmentVariable("QPDF_EXECUTABLE")!);
        byte[] result = await optimizer.CompressAsync(pdf, CancellationToken.None);
        Assert.True(result.Length < pdf.Length);
        using var document = PdfReader.Open(new MemoryStream(result), PdfDocumentOpenMode.Import);
        Assert.Equal(1, document.PageCount);
    }

    [QpdfFact]
    public async Task Repair_RecoversDamagedCrossReference()
    {
        var (pdf, offset) = CreatePdf();
        string broken = Encoding.ASCII.GetString(pdf).Replace($"startxref\n{offset}\n", "startxref\n1\n");
        var optimizer = new Optimizer(Environment.GetEnvironmentVariable("QPDF_EXECUTABLE")!);
        byte[] result = await optimizer.RepairAsync(Encoding.ASCII.GetBytes(broken), CancellationToken.None);
        using var document = PdfReader.Open(new MemoryStream(result), PdfDocumentOpenMode.Import);
        Assert.Equal(1, document.PageCount);
    }

    [QpdfFact]
    public async Task Repair_RejectsInvalidInput()
    {
        var optimizer = new Optimizer(Environment.GetEnvironmentVariable("QPDF_EXECUTABLE")!);
        await Assert.ThrowsAsync<ArgumentException>(() => optimizer.RepairAsync([1, 2, 3], CancellationToken.None));
    }

    [QpdfFact]
    public async Task Compress_RejectsEncryptedPdfEvenWhenNoPasswordIsNeededToView()
    {
        using var pdf = new PdfDocument();
        pdf.AddPage();
        pdf.SecuritySettings.OwnerPassword = "owner";
        using var buffer = new MemoryStream();
        pdf.Save(buffer, false);
        var optimizer = new Optimizer(Environment.GetEnvironmentVariable("QPDF_EXECUTABLE")!);
        await Assert.ThrowsAsync<ArgumentException>(() => optimizer.CompressAsync(buffer.ToArray(), CancellationToken.None));
    }

    private static (byte[] Pdf, long Xref) CreatePdf()
    {
        string content = string.Concat(Enumerable.Repeat("0 0 m 100 100 l S\n", 3000));
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 500] /Resources << >> /Contents 4 0 R >>",
            $"<< /Length {content.Length} >>\nstream\n{content}endstream"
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
        return (output.ToArray(), xref);
    }
}
