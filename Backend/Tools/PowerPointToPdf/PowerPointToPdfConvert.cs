using Backend.Tools.OfficeToPdf;

namespace Backend.Tools.PowerPointToPdf;

public sealed class PowerPointToPdfConvert(string executablePath)
{
    public Task<byte[]> ConvertAsync(byte[] document, string extension, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(extension, ".ppt", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".pptx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only PPT and PPTX files are supported.", nameof(extension));
        return new OfficeToPdfConvert(executablePath).ConvertAsync(
            document, extension.ToLowerInvariant(), "impress_pdf_Export", cancellationToken);
    }
}
