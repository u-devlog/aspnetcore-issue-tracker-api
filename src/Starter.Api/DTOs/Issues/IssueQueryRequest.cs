using Starter.Api.Enums;

namespace Starter.Api.DTOs.Issues;

public sealed record IssueQueryRequest(int Page = 1, int PageSize = 20, string? Keyword = null,
    IssueStatus? Status = null, IssuePriority? Priority = null, IssueType? Type = null,
    string SortBy = "createdAt", string SortOrder = "desc", bool DeletedOnly = false, bool AssignedToMe = false, Guid? ProjectId = null);
