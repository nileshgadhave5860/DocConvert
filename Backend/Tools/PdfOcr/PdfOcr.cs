using Backend.Tools.PdfToImage.Contracts;
using Tesseract;

namespace Backend.Tools.PdfOcr;

public sealed class PdfOcr(IPdfToImageConvert renderer, string tessdataPath) : IPdfOcr
{
    private const int Dpi = 150;
    private readonly SemaphoreSlim slots = new(2);

    public async Task<byte[]> ConvertAsync(byte[] pdf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("A non-empty PDF is required.");
        if (!File.Exists(Path.Combine(tessdataPath, "eng.traineddata")) ||
            !File.Exists(Path.Combine(tessdataPath, "pdf.ttf")))
            throw new InvalidOperationException("English OCR data or the PDF font is not configured.");

        await slots.WaitAsync(cancellationToken);
        try { return await Task.Run(() => Convert(pdf, cancellationToken), cancellationToken); }
        finally { slots.Release(); }
    }

    private byte[] Convert(byte[] pdf, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<byte[]> images = renderer.ConvertPdfToPngImages(pdf, Dpi);
        if (images.Count == 0) throw new ArgumentException("The PDF contains no pages.");
        string directory = Path.Combine(Path.GetTempPath(), "paperkit-ocr", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string outputBase = Path.Combine(directory, "output");
            using (var engine = new TesseractEngine(tessdataPath, "eng", EngineMode.Default))
            using (var output = ResultRenderer.CreatePdfRenderer(outputBase, tessdataPath, false))
            using (output.BeginDocument("OCR document"))
            {
                foreach (byte[] image in images)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var pix = Pix.LoadFromMemory(image);
                    pix.XRes = Dpi;
                    pix.YRes = Dpi;
                    using var page = engine.Process(pix);
                    if (!output.AddPage(page)) throw new InvalidOperationException("The OCR engine failed to write a page.");
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            byte[] result = File.ReadAllBytes(outputBase + ".pdf");
            if (!result.AsSpan().StartsWith("%PDF-"u8))
                throw new InvalidOperationException("The OCR engine produced an invalid PDF.");
            return result;
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
