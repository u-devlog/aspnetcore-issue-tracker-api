using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.DTOs.Issues;

public record IssueResponse(Guid Id, string Title, string? Description, IssueType Type,
    IssueStatus Status, IssuePriority Priority, Guid CreatedBy, Guid? AssigneeId, DateTime CreatedAt, DateTime UpdatedAt,
    DateOnly? DueDate = null, string? ReviewReason = null, Guid? ProjectId = null, Guid? RecurringTaskId = null, DateOnly? OccurrenceDate = null)
{
    public string? ProjectName { get; init; }
    public Users.AssigneeResponse? Requester { get; init; }
    public Users.AssigneeResponse? Assignee { get; init; }

    public static IssueResponse From(Issue row) => new(row.Id, row.Title, row.Description,
        row.Type, row.Status, row.Priority, row.CreatedBy, row.AssigneeId, row.CreatedAt, row.UpdatedAt, row.DueDate, row.ReviewReason, row.ProjectId, row.RecurringTaskId, row.OccurrenceDate);
}
