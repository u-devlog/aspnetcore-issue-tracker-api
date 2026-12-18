namespace Starter.Api.Entities;

public sealed class IssueComment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid IssueId { get; init; }
    public Guid AuthorId { get; init; }
    public User Author { get; init; } = null!;
    public required string Body { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; set; }
}
