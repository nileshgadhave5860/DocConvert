using Backend.Tools.OfficeToPdf;
using Backend.Tools.WordToPdf.Contracts;

namespace Backend.Tools.WordToPdf.Services;

public sealed class WordToPdfConvert(string executablePath) : IWordToPdfConvert
{
    public Task<byte[]> ConvertAsync(byte[] document, string extension, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(extension, ".doc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".docx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only DOC and DOCX files are supported.", nameof(extension));
        return new OfficeToPdfConvert(executablePath).ConvertAsync(
            document, extension.ToLowerInvariant(), "writer_pdf_Export", cancellationToken);
    }
}
