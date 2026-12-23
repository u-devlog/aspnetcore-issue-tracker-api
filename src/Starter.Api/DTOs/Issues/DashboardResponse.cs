using Starter.Api.Common.Responses;

namespace Starter.Api.DTOs.Issues;

public sealed record DashboardResponse(int Total, int Open, int InProgress, int InReview, int Done,
    decimal CompletionRate, PagedResponse<IssueResponse> Overdue, PagedResponse<IssueResponse> Upcoming);
