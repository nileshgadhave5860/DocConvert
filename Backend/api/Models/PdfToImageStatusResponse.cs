namespace Backend.api.Models
{
    /// <summary>Reports the status and any user-safe error for a PDF-to-image conversion job.</summary>
    public sealed record PdfToImageStatusResponse(int Percentage, string Status, string? Error);
}
