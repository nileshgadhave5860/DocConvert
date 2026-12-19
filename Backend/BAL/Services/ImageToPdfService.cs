using System.Collections.Concurrent;
using Backend.BAL.Contracts;
using Backend.Tools.ImageToPdf.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Backend.BAL.Services
{
    /// <summary>
    /// Stores uploads under {root}/{id}/ (images in "uploads", result in "output.pdf"),
    /// so everything is found from the ID alone.
    /// </summary>
    public class ImageToPdfService : IImageToPdfService
    {
        private const string Processing = "processing", Completed = "completed", Failed = "failed", Uploaded = "uploaded";
        private static readonly string[] AllowedExtensions = [".bmp", ".png", ".jpg", ".jpeg"];

        private readonly IImageToPdfConvert _converter;
        private readonly ILogger<ImageToPdfService> _logger;
        private readonly string _root;
        private readonly SemaphoreSlim _uploadLock = new(1, 1);
        private readonly ConcurrentDictionary<Guid, JobState> _jobs = new();

        public ImageToPdfService(IImageToPdfConvert converter, ILogger<ImageToPdfService> logger, string storageRoot)
        {
            ArgumentNullException.ThrowIfNull(converter);
            ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
            _converter = converter;
            _logger = logger;
            _root = Path.GetFullPath(storageRoot);
            Directory.CreateDirectory(_root);
        }

        public async Task<Guid> UploadImagesAsync(IReadOnlyList<IFormFile> images, CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid();
            try
            {
                await SaveImagesAsync(id, images, cancellationToken);
            }
            catch
            {
                DeleteJob(id);
                throw;
            }
            _jobs[id] = new JobState(Uploaded, 0, null);
            return id;
        }

        public async Task<int?> AddImagesAsync(Guid id, IReadOnlyList<IFormFile> images, CancellationToken cancellationToken)
        {
            if (!Directory.Exists(UploadsPath(id))) return null;
            if (GetStatus(id)!.Status is not (Uploaded or Failed))
            {
                throw new InvalidOperationException("Images can only be added before the conversion starts.");
            }
            await SaveImagesAsync(id, images, cancellationToken);
            return ListImages(id).Count;
        }

        public IReadOnlyList<string>? GetImages(Guid id) =>
            Directory.Exists(UploadsPath(id)) ? ListImages(id) : null;

        public bool StartConversion(Guid id)
        {
            if (!Directory.Exists(UploadsPath(id))) return false;

            var current = _jobs.GetOrAdd(id, new JobState(Uploaded, 0, null));
            if (current.Status is Processing or Completed) return true;
            if (!_jobs.TryUpdate(id, new JobState(Processing, 0, null), current)) return true;

            _ = Task.Run(() => RunConversion(id));
            return true;
        }

        public void DeleteJob(Guid id)
        {
            _jobs.TryRemove(id, out _);
            try
            {
                if (Directory.Exists(JobPath(id))) Directory.Delete(JobPath(id), recursive: true);
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception, "Could not delete files for {Id}", id);
            }
        }

        private async Task SaveImagesAsync(Guid id, IReadOnlyList<IFormFile> images, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(images);
            if (images.Count == 0 || images.Any(image => image is null || image.Length == 0))
            {
                throw new ArgumentException("At least one non-empty image is required.", nameof(images));
            }
            if (images.Any(image => !AllowedExtensions.Contains(Path.GetExtension(image.FileName).ToLowerInvariant())))
            {
                throw new ArgumentException("Only BMP, PNG, or JPEG images are supported.", nameof(images));
            }

            string uploads = UploadsPath(id);
            Directory.CreateDirectory(uploads);
            var saved = new List<string>();
            await _uploadLock.WaitAsync(cancellationToken);
            try
            {
                // Continues numbering after existing files so added images go to the end.
                int next = Directory.GetFiles(uploads).Length;
                foreach (var image in images)
                {
                    string path = Path.Combine(uploads, $"{++next:D5}{Path.GetExtension(image.FileName).ToLowerInvariant()}");
                    saved.Add(path);
                    await using var target = File.Create(path);
                    await image.CopyToAsync(target, cancellationToken);
                }
            }
            catch
            {
                foreach (var path in saved) File.Delete(path);
                throw;
            }
            finally
            {
                _uploadLock.Release();
            }
        }

        private List<string> ListImages(Guid id) => Directory.GetFiles(UploadsPath(id))
            .OrderBy(path => path, StringComparer.Ordinal).Select(Path.GetFileName).ToList()!;

        public ConversionStatus? GetStatus(Guid id)
        {
            if (_jobs.TryGetValue(id, out var state))
            {
                return new ConversionStatus(state.Percentage, state.Status, state.Error);
            }

            // After a restart, the files on disk are the source of truth.
            if (File.Exists(OutputPath(id))) return new ConversionStatus(100, Completed, null);
            if (Directory.Exists(UploadsPath(id))) return new ConversionStatus(0, Uploaded, null);
            return null;
        }

        public PdfFile? GetPdf(Guid id, string? fileName)
        {
            var status = GetStatus(id);
            if (status is not { Percentage: 100 } || !File.Exists(OutputPath(id))) return null;
            return new PdfFile(OutputPath(id), NormalizeName(fileName));
        }

        private void RunConversion(Guid id)
        {
            try
            {
                var files = Directory.GetFiles(UploadsPath(id)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                var images = files.Select(File.ReadAllBytes).ToList();
                byte[] pdf = _converter.ConvertImageToPdf(images,
                    (converted, total) => SetState(id, Processing, (int)((long)converted * 99 / total),                     null));

                // Write to a temp file first so a partial PDF is never downloadable.
                string temp = OutputPath(id) + ".tmp";
                File.WriteAllBytes(temp, pdf);
                File.Move(temp, OutputPath(id), overwrite: true);
                SetState(id, Completed, 100, null);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Conversion failed for {Id}", id);
                SetState(id, Failed, 0, "Conversion failed. Check that all files are                 valid BMP, PNG, or JPEG images.");
            }
        }

                        private void SetState(Guid id, string status, int percentage, string? error) =>
                            _jobs[id] = new JobState(status, percentage, error);

        private static string NormalizeName(string? fileName)
        {
            string name = string.IsNullOrWhiteSpace(fileName) ? "images.pdf" : Path.GetFileName(fileName.Trim());
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "" or "." or "..") name = "images.pdf";
            return name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? name : name + ".pdf";
        }

        private string JobPath(Guid id) => Path.Combine(_root, id.ToString("N"));
        private string UploadsPath(Guid id) => Path.Combine(JobPath(id), "uploads");
        private string OutputPath(Guid id) => Path.Combine(JobPath(id), "output.pdf");

        private sealed record JobState(string Status, int Percentage, string? Error);
    }
}
