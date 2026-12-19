using Backend.BAL.Services;
using Backend.Tools.ImageToPdf.Contracts;
using Microsoft.AspNetCore.Http;

namespace api.Tests;

public class ImageToPdfServiceTests
{
    [Fact]
    public async Task ConvertImageToPdfAsync_ReadsFilesInOrder()
    {
        var converter = new RecordingConverter();
        using var service = new ImageToPdfService(converter);
        IFormFile[] images = [CreateFile([1, 2]), CreateFile([3, 4])];

        await service.ConvertImageToPdfAsync(images, CancellationToken.None);

        Assert.Equal(new byte[] { 1, 2 }, converter.Images![0]);
        Assert.Equal(new byte[] { 3, 4 }, converter.Images[1]);
    }

    [Fact]
    public async Task ConvertImageToPdfAsync_RejectsEmptyFilesAndHonorsCancellation()
    {
        var converter = new RecordingConverter();
        using var service = new ImageToPdfService(converter);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ConvertImageToPdfAsync([CreateFile([])], CancellationToken.None));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ConvertImageToPdfAsync([CreateFile([1])], cancellation.Token));
        Assert.Null(converter.Images);
    }

    private static IFormFile CreateFile(byte[] bytes) =>
        new FormFile(new MemoryStream(bytes), 0, bytes.Length, "images", "image.png");

    private sealed class RecordingConverter : IImageToPdfConvert
    {
        public IReadOnlyList<byte[]>? Images { get; private set; }

        public byte[] ConvertImageToPdf(byte[] imageBytes) => throw new NotSupportedException();

        public byte[] ConvertImageToPdf(IReadOnlyList<byte[]> images, Action<int, int>? onImageConverted = null)
        {
            Images = images;
            return [37, 80, 68, 70];
        }
    }
}
