namespace Backend.Tools.PdfOperations;

public sealed record PageSelection(int FileIndex, int PageNumber);

public interface IPdfOperations
{
    IReadOnlyList<int> GetPageCounts(IReadOnlyList<byte[]> files);
    byte[] Merge(IReadOnlyList<byte[]> files);
    byte[] Extract(byte[] file, string ranges);
    byte[] Split(byte[] file);
    byte[] Rotate(byte[] file, int degrees);
    byte[] Organize(IReadOnlyList<byte[]> files, IReadOnlyList<PageSelection> pages);
}
