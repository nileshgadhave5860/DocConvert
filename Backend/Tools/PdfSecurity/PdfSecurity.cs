using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Backend.Tools.PdfSecurity;

public sealed class PdfSecurity : IPdfSecurity
{
    public byte[] Protect(byte[] pdf, string password)
    {
        Validate(pdf, password);
        using var input = new MemoryStream(pdf, writable: false);
        using var document = Open(input, null);
        var settings = document.SecuritySettings;
        if (settings.IsEncrypted)
            throw new ArgumentException("Unlock the PDF before protecting it.");
        document.SecurityHandler.SetEncryptionToV5(true);
        settings.UserPassword = password;
        settings.OwnerPassword = password;
        return Save(document);
    }

    public byte[] Unlock(byte[] pdf, string password)
    {
        Validate(pdf, password);
        using var input = new MemoryStream(pdf, writable: false);
        using var document = Open(input, password);
        using var inspection = UglyToad.PdfPig.PdfDocument.Open(pdf, new UglyToad.PdfPig.ParsingOptions { Password = password });
        if (!inspection.IsEncrypted)
            throw new ArgumentException("The PDF is not password-protected.");
        document.SecurityHandler.SetEncryptionToNoneAndResetPasswords();
        return Save(document);
    }

    private static void Validate(byte[] pdf, string password)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("A non-empty PDF is required.");
        if (string.IsNullOrWhiteSpace(password)) throw new ArgumentException("A password is required.");
    }

    private static PdfDocument Open(Stream stream, string? password)
    {
        try { return PdfReader.Open(stream, password, PdfDocumentOpenMode.Modify); }
        catch (Exception exception) when (exception is PdfReaderException or InvalidOperationException)
        {
            throw new ArgumentException("The PDF is invalid, unsupported, or the password is incorrect.", exception);
        }
    }

    private static byte[] Save(PdfDocument document)
    {
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }
}
