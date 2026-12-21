namespace Starter.Api.Entities;

public sealed class IssueAttachment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid IssueId { get; init; }
    public Guid UploaderId { get; init; }
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public long Size { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}
