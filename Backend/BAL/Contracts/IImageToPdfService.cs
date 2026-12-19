using Microsoft.AspNetCore.Http;

namespace Backend.BAL.Contracts
{
    public interface IImageToPdfService
    {
        /// <summary>Saves the images on the server and returns the ID that identifies them.</summary>
        Task<Guid> UploadImagesAsync(IReadOnlyList<IFormFile> images, CancellationToken cancellationToken);

        /// <summary>Appends images to an existing upload. Returns the total image count, or null if the ID is unknown.</summary>
        Task<int?> AddImagesAsync(Guid id, IReadOnlyList<IFormFile> images, CancellationToken cancellationToken);

        /// <summary>Lists the stored image names in conversion order, or null if the ID is unknown.</summary>
        IReadOnlyList<string>? GetImages(Guid id);

        /// <summary>Queues a background conversion of the uploaded images. Returns false if the ID is unknown.</summary>
        bool StartConversion(Guid id);

        /// <summary>Deletes all server files and state for the ID.</summary>
        void DeleteJob(Guid id);

        /// <summary>Returns the conversion status, or null if the ID is unknown.</summary>
        ConversionStatus? GetStatus(Guid id);

        /// <summary>Returns the generated PDF path once the conversion is 100% complete, otherwise null.</summary>
        PdfFile? GetPdf(Guid id, string? fileName);
    }

    public sealed record ConversionStatus(int Percentage, string Status, string? Error);
    public sealed record PdfFile(string Path, string FileName);
}
