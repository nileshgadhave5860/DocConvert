using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Backend.Tools.PdfToMarkdown;

public sealed class PdfToMarkdownConvert
{
    public byte[] Convert(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("PDF data cannot be empty.", nameof(pdf));
        using var document = PdfDocument.Open(pdf);
        var pages = document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page).Trim()).ToList();
        if (pages.All(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("No selectable text was found in the PDF.");

        var markdown = new StringBuilder();
        for (int i = 0; i < pages.Count; i++)
        {
            markdown.Append("## Page ").Append(i + 1).AppendLine().AppendLine();
            if (string.IsNullOrWhiteSpace(pages[i]))
                markdown.AppendLine("[No selectable text on this page.]");
            else
                markdown.AppendLine(EscapeMarkdown(pages[i]));
            markdown.AppendLine();
        }
        return new UTF8Encoding(false).GetBytes(markdown.ToString());
    }

    private static string EscapeMarkdown(string text)
    {
        const string special = @"\`*_{}[]<>#+-.!|()";
        var result = new StringBuilder(text.Length);
        foreach (char character in text)
        {
            if (special.Contains(character)) result.Append('\\');
            result.Append(character);
        }
        return result.ToString();
    }
}
