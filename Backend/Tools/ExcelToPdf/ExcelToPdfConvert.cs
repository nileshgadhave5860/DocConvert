using Backend.Tools.OfficeToPdf;

namespace Backend.Tools.ExcelToPdf;

public sealed class ExcelToPdfConvert(string executablePath)
{
    public Task<byte[]> ConvertAsync(byte[] document, string extension, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(extension, ".xls", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only XLS and XLSX files are supported.", nameof(extension));
        return new OfficeToPdfConvert(executablePath).ConvertAsync(
            document, extension.ToLowerInvariant(), "calc_pdf_Export", cancellationToken);
    }
}
