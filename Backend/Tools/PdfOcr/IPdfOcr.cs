namespace Backend.Tools.PdfOcr;

public interface IPdfOcr
{
    Task<byte[]> ConvertAsync(byte[] pdf, CancellationToken cancellationToken);
}
