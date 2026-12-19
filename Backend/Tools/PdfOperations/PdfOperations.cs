using System.IO.Compression;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Backend.Tools.PdfOperations;

public sealed class PdfOperations : IPdfOperations
{
    public IReadOnlyList<int> GetPageCounts(IReadOnlyList<byte[]> files)
    {
        using var inputs = new PdfInputs(files);
        return inputs.Documents.Select(document => document.PageCount).ToArray();
    }

    public byte[] Merge(IReadOnlyList<byte[]> files)
    {
        if (files.Count < 2) throw new ArgumentException("Select at least two PDF files.");
        using var inputs = new PdfInputs(files);
        using var result = new PdfDocument();
        foreach (var document in inputs.Documents)
            foreach (var page in document.Pages)
                result.AddPage(page);
        return Save(result);
    }

    public byte[] Extract(byte[] file, string ranges)
    {
        using var inputs = new PdfInputs([file]);
        var source = inputs.Documents[0];
        var pageNumbers = ParseRanges(ranges, source.PageCount);
        using var result = new PdfDocument();
        foreach (int number in pageNumbers) result.AddPage(source.Pages[number - 1]);
        return Save(result);
    }

    public byte[] Split(byte[] file)
    {
        using var inputs = new PdfInputs([file]);
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var source = inputs.Documents[0];
            for (int i = 0; i < source.PageCount; i++)
            {
                using var page = new PdfDocument();
                page.AddPage(source.Pages[i]);
                using var entry = zip.CreateEntry($"page-{i + 1:D4}.pdf").Open();
                byte[] data = Save(page);
                entry.Write(data);
            }
        }
        return output.ToArray();
    }

    public byte[] Rotate(byte[] file, int degrees)
    {
        if (degrees is not (90 or 180 or 270))
            throw new ArgumentException("Rotation must be 90, 180, or 270 degrees.");
        using var inputs = new PdfInputs([file]);
        using var result = new PdfDocument();
        foreach (var source in inputs.Documents[0].Pages)
        {
            var page = result.AddPage(source);
            page.Rotate = ((page.Rotate + degrees) % 360 + 360) % 360;
        }
        return Save(result);
    }

    public byte[] Organize(IReadOnlyList<byte[]> files, IReadOnlyList<PageSelection> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 0) throw new ArgumentException("Keep at least one page.");
        using var inputs = new PdfInputs(files);
        using var result = new PdfDocument();
        var seen = new HashSet<PageSelection>();
        foreach (var selection in pages)
        {
            if (selection is null || selection.FileIndex < 0 || selection.FileIndex >= inputs.Documents.Count ||
                selection.PageNumber < 1 || selection.PageNumber > inputs.Documents[selection.FileIndex].PageCount)
                throw new ArgumentException("A selected page is outside the uploaded PDFs.");
            if (!seen.Add(selection)) throw new ArgumentException("A page cannot be selected more than once.");
            result.AddPage(inputs.Documents[selection.FileIndex].Pages[selection.PageNumber - 1]);
        }
        return Save(result);
    }

    private static IReadOnlyList<int> ParseRanges(string ranges, int pageCount)
    {
        if (string.IsNullOrWhiteSpace(ranges)) throw new ArgumentException("Enter page numbers or ranges.");
        var pages = new List<int>();
        var seen = new HashSet<int>();
        foreach (string part in ranges.Split(','))
        {
            string[] bounds = part.Trim().Split('-');
            if (bounds.Length is < 1 or > 2 || !int.TryParse(bounds[0].Trim(), out int start))
                throw new ArgumentException("Use page numbers or ranges such as 1-3, 5.");
            int end = start;
            if (bounds.Length == 2 && !int.TryParse(bounds[1].Trim(), out end))
                throw new ArgumentException("Use page numbers or ranges such as 1-3, 5.");
            if (start < 1 || end < start || end > pageCount)
                throw new ArgumentException($"Page ranges must be between 1 and {pageCount}.");
            for (int page = start; page <= end; page++)
            {
                if (!seen.Add(page)) throw new ArgumentException("Page ranges cannot overlap.");
                pages.Add(page);
            }
        }
        return pages;
    }

    private static byte[] Save(PdfDocument document)
    {
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }

    private sealed class PdfInputs : IDisposable
    {
        private readonly List<MemoryStream> streams = [];
        public List<PdfDocument> Documents { get; } = [];

        public PdfInputs(IReadOnlyList<byte[]> files)
        {
            ArgumentNullException.ThrowIfNull(files);
            if (files.Count == 0) throw new ArgumentException("Select at least one PDF file.");
            try
            {
                foreach (var file in files)
                {
                    if (file is null || file.Length == 0) throw new ArgumentException("PDF files cannot be empty.");
                    var stream = new MemoryStream(file, writable: false);
                    streams.Add(stream);
                    PdfDocument document;
                    try
                    {
                        document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
                    }
                    catch (Exception exception) when (exception is PdfReaderException or InvalidOperationException)
                    {
                        throw new ArgumentException("A PDF is invalid, unsupported, or password-protected.", exception);
                    }
                    Documents.Add(document);
                    if (document.PageCount == 0) throw new ArgumentException("PDF files must contain at least one page.");
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            foreach (var document in Documents) document.Dispose();
            foreach (var stream in streams) stream.Dispose();
        }
    }
}
