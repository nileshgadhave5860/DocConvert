using Backend.Tools.PdfToImage.Contracts;
using Backend.Tools.PdfToWord.Contracts;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using SkiaSharp;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Backend.Tools.PdfToWord.Services;

public sealed class PdfToWordConvert(IPdfToImageConvert converter) : IPdfToWordConvert
{
    public byte[] Convert(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        IReadOnlyList<byte[]> images = converter.ConvertPdfToPngImages(pdf);
        if (images.Count == 0) throw new ArgumentException("The PDF contains no pages.", nameof(pdf));

        using var output = new MemoryStream();
        using (var document = WordprocessingDocument.Create(output, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;
            for (int i = 0; i < images.Count; i++)
            {
                using var bitmap = SKBitmap.Decode(images[i]) ??
                    throw new InvalidOperationException("Could not decode a rendered PDF page.");
                double scale = Math.Min(6.5 * 914400 / bitmap.Width, 8.0 * 914400 / bitmap.Height);
                long width = (long)(bitmap.Width * scale);
                long height = (long)(bitmap.Height * scale);
                var part = main.AddImagePart(ImagePartType.Png);
                using (var imageStream = new MemoryStream(images[i], writable: false)) part.FeedData(imageStream);
                if (i > 0) body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                body.Append(new Paragraph(new Run(CreateDrawing(main.GetIdOfPart(part), (uint)(i + 1), width, height))));
            }
            body.Append(new SectionProperties(
                new PageSize { Width = 12240, Height = 15840 },
                new PageMargin { Top = 1440, Right = 1440, Bottom = 1440, Left = 1440 }));
            main.Document.Save();
        }
        return output.ToArray();
    }

    private static Drawing CreateDrawing(string relationshipId, uint id, long width, long height) =>
        new(new DW.Inline(
            new DW.Extent { Cx = width, Cy = height },
            new DW.DocProperties { Id = id, Name = $"Page {id}" },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(
                        new PIC.NonVisualDrawingProperties { Id = 0, Name = $"page-{id}.png" },
                        new PIC.NonVisualPictureDrawingProperties()),
                    new PIC.BlipFill(
                        new A.Blip { Embed = relationshipId },
                        new A.Stretch(new A.FillRectangle())),
                    new PIC.ShapeProperties(
                        new A.Transform2D(new A.Offset { X = 0, Y = 0 },
                            new A.Extents { Cx = width, Cy = height }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })));
}
