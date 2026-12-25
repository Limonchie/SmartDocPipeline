namespace SmartDoc.Api.Models;

public sealed class Document
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Status { get; set; } = DocumentStatuses.Processing;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class DocumentStatuses
{
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}
