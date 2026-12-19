using Backend.Tools.ImageToPdf.Contracts;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Backend.Tools.ImageToPdf.Services
{
    public class ImageToPdfConvert:IImageToPdfConvert
    {
        /// <summary>
        /// Creates a single-page PDF from a supported bitmap image.
        /// The page follows the image's aspect ratio and retains its original pixels.
        /// </summary>
        /// <param name="imageBytes">A BMP, PNG, or JPEG image.</param>
        /// <returns>The generated PDF bytes.</returns>
        public byte[] ConvertImageToPdf(byte[] imageBytes)
        {
            ArgumentNullException.ThrowIfNull(imageBytes);
            return ConvertImageToPdf(new[] { imageBytes });
        }

        /// <summary>Creates a PDF with one page per image, in the supplied order.</summary>
        public byte[] ConvertImageToPdf(IReadOnlyList<byte[]> images, Action<int, int>? onImageConverted = null)
        {
            ArgumentNullException.ThrowIfNull(images);
            if (images.Count == 0)
            {
                throw new ArgumentException("At least one image is required.", nameof(images));
            }

            const double pointsPerPixel = 72.0 / 96.0;
            const double maxPageSize = 14400;
            const double minPageSize = 3;

            using var document = new PdfDocument();
            using var output = new MemoryStream();

            int converted = 0;
            foreach (byte[] imageBytes in images)
            {
                if (imageBytes is null || imageBytes.Length == 0)
                {
                    throw new ArgumentException("Image data cannot be null or empty.", nameof(images));
                }

                using var input = new MemoryStream(imageBytes, writable: false);
                XImage decodedImage;
                try
                {
                    decodedImage = XImage.FromStream(input);
                }
                catch (InvalidOperationException exception)
                {
                    throw new ArgumentException("Image data is invalid or unsupported.", nameof(images), exception);
                }
                catch (NotSupportedException exception)
                {
                    throw new ArgumentException("Image data is invalid or unsupported.", nameof(images), exception);
                }
                using var image = decodedImage;
                double scale = Math.Min(pointsPerPixel, maxPageSize / Math.Max(image.PixelWidth, image.PixelHeight));
                double imageWidth = image.PixelWidth * scale;
                double imageHeight = image.PixelHeight * scale;
                var page = document.AddPage();
                page.Width = XUnit.FromPoint(Math.Max(minPageSize, imageWidth));
                page.Height = XUnit.FromPoint(Math.Max(minPageSize, imageHeight));

                using var graphics = XGraphics.FromPdfPage(page);
                graphics.DrawImage(image, (page.Width.Point - imageWidth) / 2,
                    (page.Height.Point - imageHeight) / 2, imageWidth, imageHeight);
                onImageConverted?.Invoke(++converted, images.Count);
            }

            document.Save(output, false);
            return output.ToArray();
        }
    }
}
