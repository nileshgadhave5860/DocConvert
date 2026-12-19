namespace Backend.api.Models
{
    /// <summary>Reports conversion progress and whether the operation is processing, completed, or failed.</summary>
    public sealed record PdfProgressResponse(int Percentage, string Status);
}
