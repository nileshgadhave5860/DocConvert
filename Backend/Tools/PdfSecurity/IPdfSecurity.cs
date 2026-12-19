namespace Backend.Tools.PdfSecurity;

public interface IPdfSecurity
{
    byte[] Protect(byte[] pdf, string password);
    byte[] Unlock(byte[] pdf, string password);
}
