using System.Globalization;
using System.IO.Compression;
using System.Text;
using Backend.Tools.OfficeToPdf;
using Backend.Tools.PdfToImage.Contracts;
using SkiaSharp;

namespace Backend.Tools.PdfToPowerPoint;

public sealed class PdfToPowerPointConvert(IPdfToImageConvert converter, string executablePath)
{
    public async Task<byte[]> ConvertAsync(byte[] pdf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        IReadOnlyList<byte[]> images = converter.ConvertPdfToPngImages(pdf);
        if (images.Count == 0) throw new ArgumentException("The PDF contains no pages.", nameof(pdf));
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteText(archive, "mimetype", "application/vnd.oasis.opendocument.presentation", CompressionLevel.NoCompression);
            var pages = new StringBuilder();
            var manifest = new StringBuilder();
            for (int i = 0; i < images.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var bitmap = SKBitmap.Decode(images[i]) ??
                    throw new InvalidOperationException("Could not decode a rendered PDF page.");
                double scale = Math.Min(28.0 / bitmap.Width, 21.0 / bitmap.Height);
                double width = bitmap.Width * scale, height = bitmap.Height * scale;
                string path = $"Pictures/page{i + 1}.png";
                var image = archive.CreateEntry(path);
                using (var stream = image.Open()) stream.Write(images[i]);
                static string Cm(double value) => value.ToString("0.####", CultureInfo.InvariantCulture) + "cm";
                pages.Append($"<draw:page draw:name=\"Page {i + 1}\" draw:style-name=\"dp1\" draw:master-page-name=\"Default\">")
                    .Append($"<draw:frame draw:style-name=\"gr1\" svg:x=\"{Cm((28 - width) / 2)}\" svg:y=\"{Cm((21 - height) / 2)}\" svg:width=\"{Cm(width)}\" svg:height=\"{Cm(height)}\">")
                    .Append($"<draw:image xlink:href=\"{path}\" xlink:type=\"simple\" xlink:show=\"embed\" xlink:actuate=\"onLoad\"/></draw:frame></draw:page>");
                manifest.Append($"<manifest:file-entry manifest:full-path=\"{path}\" manifest:media-type=\"image/png\"/>");
            }

            const string ns = "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:style=\"urn:oasis:names:tc:opendocument:xmlns:style:1.0\" xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" xmlns:fo=\"urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0\" xmlns:svg=\"urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0\" xmlns:xlink=\"http://www.w3.org/1999/xlink\"";
            WriteText(archive, "content.xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-content {ns} office:version=\"1.2\"><office:automatic-styles><style:style style:name=\"dp1\" style:family=\"drawing-page\"/><style:style style:name=\"gr1\" style:family=\"graphic\"><style:graphic-properties draw:stroke=\"none\" draw:fill=\"none\"/></style:style></office:automatic-styles><office:body><office:presentation>{pages}</office:presentation></office:body></office:document-content>");
            WriteText(archive, "styles.xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-styles {ns} office:version=\"1.2\"><office:styles/><office:automatic-styles><style:page-layout style:name=\"PM1\"><style:page-layout-properties fo:page-width=\"28cm\" fo:page-height=\"21cm\" style:print-orientation=\"landscape\"/></style:page-layout></office:automatic-styles><office:master-styles><style:master-page style:name=\"Default\" style:page-layout-name=\"PM1\"/></office:master-styles></office:document-styles>");
            WriteText(archive, "META-INF/manifest.xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><manifest:manifest xmlns:manifest=\"urn:oasis:names:tc:opendocument:xmlns:manifest:1.0\" manifest:version=\"1.2\"><manifest:file-entry manifest:full-path=\"/\" manifest:media-type=\"application/vnd.oasis.opendocument.presentation\"/><manifest:file-entry manifest:full-path=\"content.xml\" manifest:media-type=\"text/xml\"/><manifest:file-entry manifest:full-path=\"styles.xml\" manifest:media-type=\"text/xml\"/>{manifest}</manifest:manifest>");
        }
        return await new OfficeToPdfConvert(executablePath).ConvertPresentationAsync(buffer.ToArray(), cancellationToken);
    }

    private static void WriteText(ZipArchive archive, string name, string content, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name, level).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
