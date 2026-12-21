using Starter.Api.Common.Responses;

namespace Starter.Api.DTOs.Issues;

public sealed record DashboardResponse(int Total, int Open, int InProgress, int Done,
    decimal CompletionRate, PagedResponse<IssueResponse> Overdue, PagedResponse<IssueResponse> Upcoming,
    PagedResponse<IssueResponse> MyToday, PagedResponse<IssueResponse> MyOverdue);
