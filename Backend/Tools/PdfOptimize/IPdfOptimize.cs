namespace Backend.Tools.PdfOptimize;

public interface IPdfOptimize
{
    Task<byte[]> CompressAsync(byte[] pdf, CancellationToken cancellationToken);
    Task<byte[]> RepairAsync(byte[] pdf, CancellationToken cancellationToken);
}
