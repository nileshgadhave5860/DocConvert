using System.Text;
using Backend.Tools.PdfToExcel;
using Backend.Tools.PdfToMarkdown;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace DocumentConversion.Tests;

public class PdfExtractionTests
{
    [Fact]
    public void PdfToExcel_ExtractsTableCellsAsEditableText()
    {
        string content = "0 0 0 RG 1 w 50 650 m 300 650 l S 50 620 m 300 620 l S 50 590 m 300 590 l S " +
            "50 590 m 50 650 l S 175 590 m 175 650 l S 300 590 m 300 650 l S " +
            "BT /F1 14 Tf 60 630 Td (Product) Tj ET BT /F1 14 Tf 185 630 Td (Price) Tj ET " +
            "BT /F1 14 Tf 60 600 Td (Apple) Tj ET BT /F1 14 Tf 185 600 Td (12) Tj ET";
        byte[] result = new PdfToExcelConvert().Convert(CreatePdf(content));

        using var workbook = SpreadsheetDocument.Open(new MemoryStream(result), false);
        var values = workbook.WorkbookPart!.WorksheetParts.Single().Worksheet.Descendants<Cell>()
            .Select(cell => cell.InlineString?.Text?.Text).ToArray();
        Assert.Equal(new[] { "Product", "Price", "Apple", "12" }, values);
        Assert.Empty(new OpenXmlValidator().Validate(workbook));
    }

    [Fact]
    public void PdfToExcel_RejectsPdfWithoutTables()
    {
        Assert.Throws<InvalidOperationException>(() => new PdfToExcelConvert().Convert(CreatePdf("")));
    }

    [Fact]
    public void PdfToMarkdown_ExtractsAndEscapesSelectableText()
    {
        byte[] result = new PdfToMarkdownConvert().Convert(
            CreatePdf("BT /F1 14 Tf 60 630 Td (Hello *world*) Tj ET"));
        string markdown = Encoding.UTF8.GetString(result);
        Assert.Contains("## Page 1", markdown);
        Assert.Contains("Hello \\*world\\*", markdown);
    }

    [Fact]
    public void PdfToMarkdown_RejectsPdfWithoutSelectableText()
    {
        Assert.Throws<InvalidOperationException>(() => new PdfToMarkdownConvert().Convert(CreatePdf("")));
    }

    internal static byte[] CreatePdf(string content)
    {
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream"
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
