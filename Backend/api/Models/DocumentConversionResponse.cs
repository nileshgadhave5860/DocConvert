namespace Backend.api.Models;

/// <summary>Identifies an uploaded document conversion job.</summary>
public sealed record DocumentConversionCreatedResponse(Guid Id);

/// <summary>Reports document conversion progress and a user-safe error if conversion failed.</summary>
public sealed record DocumentConversionStatusResponse(int Percentage, string Status, string? Error);
