using Starter.Api.Enums;

namespace Starter.Api.DTOs.Issues;

public sealed record CreateIssueRequest(string Title, string? Description, IssueType Type,
    IssueStatus Status, IssuePriority Priority, Guid? AssigneeId, DateOnly? DueDate = null, Guid? ProjectId = null);
