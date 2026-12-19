namespace Backend.api.Models
{
    /// <summary>Total number of images stored for an upload ID.</summary>
    public sealed record ImageCountResponse(Guid Id, int Count);
}
