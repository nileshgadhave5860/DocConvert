using Microsoft.AspNetCore.Http;

namespace Backend.BAL.Contracts;

public enum DocumentConversionType
{
    WordToPdf, PdfToWord, PowerPointToPdf, ExcelToPdf, PdfToPowerPoint, PdfToExcel, PdfToMarkdown
}

public interface IDocumentConversionService
{
    Task<Guid> UploadAsync(DocumentConversionType type, IFormFile file, CancellationToken cancellationToken);
    DocumentConversionStatus? GetStatus(DocumentConversionType type, Guid id);
    DocumentConversionFile? GetFile(DocumentConversionType type, Guid id);
    void DeleteJob(DocumentConversionType type, Guid id);
}

public sealed record DocumentConversionStatus(int Percentage, string Status, string? Error);
public sealed record DocumentConversionFile(string Path, string FileName, string ContentType);
