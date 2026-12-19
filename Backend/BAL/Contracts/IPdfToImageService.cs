using Microsoft.AspNetCore.Http;

namespace Backend.BAL.Contracts
{
    public interface IPdfToImageService
    {
        Task<Guid> UploadPdfAsync(IFormFile pdf, CancellationToken cancellationToken);
        PdfToImageStatus? GetStatus(Guid id);
        PdfToImageArchive? GetImagesArchive(Guid id);
        void DeleteJob(Guid id);
    }

    public sealed record PdfToImageStatus(int Percentage, string Status, string? Error);
    public sealed record PdfToImageArchive(string Path, string FileName);
}