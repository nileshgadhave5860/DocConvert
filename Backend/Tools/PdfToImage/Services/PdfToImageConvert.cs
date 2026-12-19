using Backend.Tools.PdfToImage.Contracts;
using PDFtoImage;
using SkiaSharp;
using System.Runtime.Versioning;

namespace Backend.Tools.PdfToImage.Services
{
    public class PdfToImageConvert : IPdfToImageConvert
    {
        [SupportedOSPlatform("windows")]
        [SupportedOSPlatform("linux")]
        [SupportedOSPlatform("macos")]
        public IReadOnlyList<byte[]> ConvertPdfToPngImages(byte[] pdfBytes, int dpi = 150)
        {
            ArgumentNullException.ThrowIfNull(pdfBytes);
            if (pdfBytes.Length == 0)
            {
                throw new ArgumentException("PDF data cannot be empty.", nameof(pdfBytes));
            }

            if (dpi <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(dpi), "DPI must be greater than zero.");
            }

            using var pdfStream = new MemoryStream(pdfBytes, writable: false);
            var options = new RenderOptions { Dpi = dpi };
            var images = new List<byte[]>();

            foreach (SKBitmap bitmap in Conversion.ToImages(pdfStream, options: options))
            {
                using (bitmap)
                using (SKData png = bitmap.Encode(SKEncodedImageFormat.Png, quality: 100))
                {
                    images.Add(png.ToArray());
                }
            }

            return images;
        }
    }
}
