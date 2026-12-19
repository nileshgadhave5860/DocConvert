namespace Backend.Tools.PdfToImage.Contracts
{
    public interface IPdfToImageConvert
    {
        IReadOnlyList<byte[]> ConvertPdfToPngImages(byte[] pdfBytes, int dpi = 150);
    }
}
