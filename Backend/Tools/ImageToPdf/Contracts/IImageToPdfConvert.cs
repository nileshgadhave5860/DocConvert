namespace Backend.Tools.ImageToPdf.Contracts
{
    public interface IImageToPdfConvert
    {
        byte[] ConvertImageToPdf(byte[] imageBytes);
        byte[] ConvertImageToPdf(IReadOnlyList<byte[]> images, Action<int, int>? onImageConverted = null);
    }
}