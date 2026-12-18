namespace Starter.Api.Entities;

public sealed class Notification
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid IssueId { get; init; }
    public Issue Issue { get; init; } = null!;
    public Guid RecipientId { get; init; }
    public required string Kind { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
}
