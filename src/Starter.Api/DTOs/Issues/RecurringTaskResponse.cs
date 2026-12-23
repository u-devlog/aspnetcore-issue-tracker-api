using Starter.Api.Enums;

namespace Starter.Api.DTOs.Issues;

public sealed record RecurringTaskRequest(string? Title, string? Description, IssueType? Type, IssuePriority? Priority,
    Guid? AssigneeId, Guid? ProjectId, RecurrenceFrequency? Frequency, DateOnly? StartDate);
public sealed record RecurringTaskActivation(bool? Active);
public sealed record RecurringTaskResponse(Guid Id, Guid OwnerId, string Title, string? Description,
    IssueType Type, IssuePriority Priority, Guid? AssigneeId, Users.AssigneeResponse? Assignee, Guid? ProjectId,
    string? ProjectName, RecurrenceFrequency Frequency, DateOnly StartDate, DateOnly? NextDate, bool Active);
