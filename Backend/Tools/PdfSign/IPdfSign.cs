namespace Backend.Tools.PdfSign;

public interface IPdfSign
{
    byte[] SignWithCertificate(byte[] pdf, byte[] certificate, string password);
    byte[] AddSignatureImage(byte[] pdf, byte[] image, int pageNumber);
}
