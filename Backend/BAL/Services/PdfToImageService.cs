using System.Collections.Concurrent;
using System.IO.Compression;
using Backend.BAL.Contracts;
using Backend.Tools.PdfToImage.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Backend.BAL.Services
{
    public sealed class PdfToImageService : IPdfToImageService
    {
        private const long MaxPdfBytes = 500L * 1024 * 1024;
        private const string Processing = "processing", Completed = "completed", Failed = "failed";

        private readonly IPdfToImageConvert _converter;
        private readonly ILogger<PdfToImageService> _logger;
        private readonly string _root;
        private readonly ConcurrentDictionary<Guid, JobState> _jobs = new();

        public PdfToImageService(IPdfToImageConvert converter, ILogger<PdfToImageService> logger, string storageRoot)
        {
            ArgumentNullException.ThrowIfNull(converter);
            ArgumentNullException.ThrowIfNull(logger);
            ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
            _converter = converter;
            _logger = logger;
            _root = Path.GetFullPath(storageRoot);
            Directory.CreateDirectory(_root);
        }

        public async Task<Guid> UploadPdfAsync(IFormFile pdf, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(pdf);
            if (pdf.Length <= 0)
            {
                throw new ArgumentException("A non-empty PDF file is required.", nameof(pdf));
            }
            if (pdf.Length > MaxPdfBytes)
            {
                throw new ArgumentException("The PDF exceeds the 500 MB upload limit.", nameof(pdf));
            }
            if (!string.Equals(Path.GetExtension(pdf.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Only PDF files are supported.", nameof(pdf));
            }

            var id = Guid.NewGuid();
            Directory.CreateDirectory(JobPath(id));
            try
            {
                await using var target = File.Create(PdfPath(id));
                await pdf.CopyToAsync(target, cancellationToken);
            }
            catch
            {
                DeleteJob(id);
                throw;
            }

            _jobs[id] = new JobState(Processing, 0, null);
            _ = Task.Run(() => RunConversion(id));
            return id;
        }

        public PdfToImageStatus? GetStatus(Guid id)
        {
            if (_jobs.TryGetValue(id, out var state))
            {
                return new PdfToImageStatus(state.Percentage, state.Status, state.Error);
            }

            if (File.Exists(ArchivePath(id)))
            {
                return new PdfToImageStatus(100, Completed, null);
            }

            if (File.Exists(PdfPath(id)) && _jobs.TryAdd(id, new JobState(Processing, 0, null)))
            {
                _ = Task.Run(() => RunConversion(id));
                return new PdfToImageStatus(0, Processing, null);
            }

            return null;
        }

        public PdfToImageArchive? GetImagesArchive(Guid id)
        {
            var status = GetStatus(id);
            if (status is not { Percentage: 100, Status: Completed } || !File.Exists(ArchivePath(id)))
            {
                return null;
            }

            return new PdfToImageArchive(ArchivePath(id), "images.zip");
        }

        public void DeleteJob(Guid id)
        {
            _jobs.TryRemove(id, out _);
            try
            {
                if (Directory.Exists(JobPath(id)))
                {
                    Directory.Delete(JobPath(id), recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "Could not delete files for PDF-to-image job {Id}", id);
            }
        }

        private void RunConversion(Guid id)
        {
            string temporaryArchivePath = ArchivePath(id) + ".tmp";
            try
            {
                byte[] pdf = File.ReadAllBytes(PdfPath(id));
                IReadOnlyList<byte[]> images = _converter.ConvertPdfToPngImages(pdf);
                if (images.Count == 0)
                {
                    throw new InvalidOperationException("The PDF contains no pages.");
                }

                using (var output = File.Create(temporaryArchivePath))
                using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
                {
                    for (int page = 0; page < images.Count; page++)
                    {
                        var entry = archive.CreateEntry($"page-{page + 1:D4}.png", CompressionLevel.Fastest);
                        using var entryStream = entry.Open();
                        entryStream.Write(images[page]);
                    }
                }

                File.Move(temporaryArchivePath, ArchivePath(id), overwrite: true);
                _jobs[id] = new JobState(Completed, 100, null);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "PDF-to-image conversion failed for {Id}", id);
                try
                {
                    if (File.Exists(temporaryArchivePath))
                    {
                        File.Delete(temporaryArchivePath);
                    }
                }
                catch (Exception cleanupException) when (
                    cleanupException is IOException or UnauthorizedAccessException)
                {
                    _logger.LogWarning(cleanupException, "Could not remove temporary archive for {Id}", id);
                }
                _jobs[id] = new JobState(Failed, 0, "Conversion failed. Verify the PDF is valid and try again.");
            }
        }

        private string JobPath(Guid id) => Path.Combine(_root, id.ToString("N"));
        private string PdfPath(Guid id) => Path.Combine(JobPath(id), "input.pdf");
        private string ArchivePath(Guid id) => Path.Combine(JobPath(id), "images.zip");

        private sealed record JobState(string Status, int Percentage, string? Error);
    }
}