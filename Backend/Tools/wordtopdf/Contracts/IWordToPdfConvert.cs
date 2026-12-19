namespace Backend.Tools.WordToPdf.Contracts;

public interface IWordToPdfConvert
{
    Task<byte[]> ConvertAsync(byte[] document, string extension, CancellationToken cancellationToken = default);
}
