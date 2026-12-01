namespace DocumentManagement.Api.Models;

public class Document
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string OriginalFileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}