using System.Collections.Concurrent;
using Backend.BAL.Contracts;
using Backend.Tools.ExcelToPdf;
using Backend.Tools.PdfToExcel;
using Backend.Tools.PdfToMarkdown;
using Backend.Tools.PdfToPowerPoint;
using Backend.Tools.PdfToWord.Contracts;
using Backend.Tools.PowerPointToPdf;
using Backend.Tools.WordToPdf.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Backend.BAL.Services;

public sealed class DocumentConversionService(
    IWordToPdfConvert wordToPdf,
    IPdfToWordConvert pdfToWord,
    PowerPointToPdfConvert powerPointToPdf,
    ExcelToPdfConvert excelToPdf,
    PdfToPowerPointConvert pdfToPowerPoint,
    PdfToExcelConvert pdfToExcel,
    PdfToMarkdownConvert pdfToMarkdown,
    ILogger<DocumentConversionService> logger,
    string storageRoot) : IDocumentConversionService
{
    private const long MaxUploadBytes = 500L * 1024 * 1024;
    private readonly ConcurrentDictionary<(DocumentConversionType, Guid), DocumentConversionStatus> jobs = new();
    private readonly SemaphoreSlim conversionSlots = new(2);
    private readonly string root = Path.GetFullPath(storageRoot);

    public async Task<Guid> UploadAsync(DocumentConversionType type, IFormFile file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length <= 0 || file.Length > MaxUploadBytes)
            throw new ArgumentException("A non-empty file under 500 MB is required.", nameof(file));

        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!GetDetails(type).Extensions.Contains(extension))
            throw new ArgumentException($"Supported file types: {string.Join(", ", GetDetails(type).Extensions)}.", nameof(file));

        var id = Guid.NewGuid();
        string directory = JobPath(type, id);
        Directory.CreateDirectory(directory);
        try
        {
            string temporary = Path.Combine(directory, "upload.tmp");
            await using (var stream = File.Create(temporary))
            {
                await file.CopyToAsync(stream, cancellationToken);
            }
            File.Move(temporary, Path.Combine(directory, "input" + extension));
        }
        catch
        {
            DeleteJob(type, id);
            throw;
        }

        Queue(type, id);
        return id;
    }

    public DocumentConversionStatus? GetStatus(DocumentConversionType type, Guid id)
    {
        if (jobs.TryGetValue((type, id), out var status)) return status;
        if (File.Exists(OutputPath(type, id))) return new DocumentConversionStatus(100, "completed", null);
        if (FindInput(type, id) is not null)
        {
            Queue(type, id);
            return jobs.GetValueOrDefault((type, id));
        }
        return null;
    }

    public DocumentConversionFile? GetFile(DocumentConversionType type, Guid id)
    {
        if (GetStatus(type, id) is not { Status: "completed" } || !File.Exists(OutputPath(type, id)))
            return null;
        var details = GetDetails(type);
        return new DocumentConversionFile(OutputPath(type, id), "document" + details.OutputExtension, details.ContentType);
    }

    public void DeleteJob(DocumentConversionType type, Guid id)
    {
        jobs.TryRemove((type, id), out _);
        try
        {
            string path = JobPath(type, id);
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Could not delete conversion job {Type} {Id}", type, id);
        }
    }

    private void Queue(DocumentConversionType type, Guid id)
    {
        if (jobs.TryAdd((type, id), new DocumentConversionStatus(0, "processing", null)))
            _ = Task.Run(() => ConvertAsync(type, id));
    }

    private async Task ConvertAsync(DocumentConversionType type, Guid id)
    {
        await conversionSlots.WaitAsync();
        try
        {
            string input = FindInput(type, id) ?? throw new FileNotFoundException("Conversion input was not found.");
            byte[] data = await File.ReadAllBytesAsync(input);
            byte[] result = type switch
            {
                DocumentConversionType.WordToPdf => await wordToPdf.ConvertAsync(data, Path.GetExtension(input)),
                DocumentConversionType.PdfToWord => pdfToWord.Convert(data),
                DocumentConversionType.PowerPointToPdf => await powerPointToPdf.ConvertAsync(data, Path.GetExtension(input)),
                DocumentConversionType.ExcelToPdf => await excelToPdf.ConvertAsync(data, Path.GetExtension(input)),
                DocumentConversionType.PdfToPowerPoint => await pdfToPowerPoint.ConvertAsync(data),
                DocumentConversionType.PdfToExcel => pdfToExcel.Convert(data),
                DocumentConversionType.PdfToMarkdown => pdfToMarkdown.Convert(data),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
            string temporary = OutputPath(type, id) + ".tmp";
            await File.WriteAllBytesAsync(temporary, result);
            File.Move(temporary, OutputPath(type, id), overwrite: true);
            jobs[(type, id)] = new DocumentConversionStatus(100, "completed", null);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Document conversion failed for {Type} {Id}", type, id);
            string message = type switch
            {
                DocumentConversionType.PdfToExcel => "Conversion failed. The PDF may be invalid or contain no extractable tables.",
                DocumentConversionType.PdfToMarkdown => "Conversion failed. The PDF may be invalid or contain no selectable text.",
                _ => "Conversion failed. Check that the input file is valid and supported."
            };
            jobs[(type, id)] = new DocumentConversionStatus(0, "failed", message);
        }
        finally
        {
            conversionSlots.Release();
        }
    }

    private string? FindInput(DocumentConversionType type, Guid id)
    {
        return GetDetails(type).Extensions.Select(extension => Path.Combine(JobPath(type, id), "input" + extension))
            .FirstOrDefault(File.Exists);
    }

    private string JobPath(DocumentConversionType type, Guid id) =>
        Path.Combine(root, GetDetails(type).Folder, id.ToString("N"));

    private string OutputPath(DocumentConversionType type, Guid id) =>
        Path.Combine(JobPath(type, id), "output" + GetDetails(type).OutputExtension);

    private static ConversionDetails GetDetails(DocumentConversionType type) => type switch
    {
        DocumentConversionType.WordToPdf => new("word-to-pdf", [".doc", ".docx"], ".pdf", "application/pdf"),
        DocumentConversionType.PdfToWord => new("pdf-to-word", [".pdf"], ".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
        DocumentConversionType.PowerPointToPdf => new("powerpoint-to-pdf", [".ppt", ".pptx"], ".pdf", "application/pdf"),
        DocumentConversionType.ExcelToPdf => new("excel-to-pdf", [".xls", ".xlsx"], ".pdf", "application/pdf"),
        DocumentConversionType.PdfToPowerPoint => new("pdf-to-powerpoint", [".pdf"], ".pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation"),
        DocumentConversionType.PdfToExcel => new("pdf-to-excel", [".pdf"], ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
        DocumentConversionType.PdfToMarkdown => new("pdf-to-markdown", [".pdf"], ".md", "text/markdown"),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private sealed record ConversionDetails(string Folder, string[] Extensions, string OutputExtension, string ContentType);
}
