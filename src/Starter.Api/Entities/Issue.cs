using Starter.Api.Enums;

namespace Starter.Api.Entities;

public sealed class Issue
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CreatedBy { get; init; }
    public Guid? AssigneeId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? RecurringTaskId { get; init; }
    public DateOnly? OccurrenceDate { get; init; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public IssueType Type { get; set; }
    public IssueStatus Status { get; set; }
    public string? ReviewReason { get; set; }
    public IssuePriority Priority { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
