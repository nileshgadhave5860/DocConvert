using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Signatures;

namespace Backend.Tools.PdfSign;

public sealed class PdfSign : IPdfSign
{
    public byte[] SignWithCertificate(byte[] pdf, byte[] certificate, string password)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        if (certificate.Length == 0) throw new ArgumentException("A PFX certificate is required.");
        using var input = new MemoryStream(ValidatePdf(pdf), writable: false);
        using var document = Open(input);
        X509Certificate2 signingCertificate;
        try { signingCertificate = X509CertificateLoader.LoadPkcs12(certificate, password, X509KeyStorageFlags.EphemeralKeySet); }
        catch (CryptographicException exception)
        {
            throw new ArgumentException("The certificate or its password is invalid.", exception);
        }
        using (signingCertificate)
        {
            if (!signingCertificate.HasPrivateKey) throw new ArgumentException("The certificate must contain a private key.");
            var signer = new PdfSharpDefaultSigner(signingCertificate, PdfMessageDigestType.SHA256);
            DigitalSignatureHandler.ForDocument(document, signer, new DigitalSignatureOptions());
            return Save(document);
        }
    }

    public byte[] AddSignatureImage(byte[] pdf, byte[] image, int pageNumber)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Length == 0) throw new ArgumentException("A signature image is required.");
        using var input = new MemoryStream(ValidatePdf(pdf), writable: false);
        using var document = Open(input);
        if (pageNumber < 1 || pageNumber > document.PageCount)
            throw new ArgumentException("The signature page is outside the PDF.");
        using var imageStream = new MemoryStream(image, writable: false);
        XImage signature;
        try { signature = XImage.FromStream(imageStream); }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
        {
            throw new ArgumentException("The signature image is invalid or unsupported.", exception);
        }
        using (signature)
        {
            var page = document.Pages[pageNumber - 1];
            double maxWidth = Math.Min(160, page.Width.Point * 0.35);
            double maxHeight = Math.Min(80, page.Height.Point * 0.2);
            double scale = Math.Min(maxWidth / signature.PixelWidth, maxHeight / signature.PixelHeight);
            double width = signature.PixelWidth * scale, height = signature.PixelHeight * scale;
            using var graphics = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            graphics.DrawImage(signature, page.Width.Point - width - 18, page.Height.Point - height - 18, width, height);
        }
        return Save(document);
    }

    private static byte[] ValidatePdf(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("A non-empty PDF is required.");
        return pdf;
    }

    private static PdfDocument Open(Stream stream)
    {
        try { return PdfReader.Open(stream, PdfDocumentOpenMode.Modify); }
        catch (Exception exception) when (exception is PdfReaderException or InvalidOperationException)
        {
            throw new ArgumentException("The PDF is invalid, unsupported, or password-protected.", exception);
        }
    }

    private static byte[] Save(PdfDocument document)
    {
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }
}
