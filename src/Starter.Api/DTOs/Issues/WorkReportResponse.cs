namespace Starter.Api.DTOs.Issues;

public sealed record ReportCounts(int Total, int Open, int InProgress, int InReview, int Done, int Overdue)
{
    public decimal CompletionRate => Total == 0 ? 0 : Math.Round(100m * Done / Total, 1);
}

public sealed record ReportGroup(Guid? Id, string Name, ReportCounts Counts);
public sealed record ReportAssignee(Guid Id, string Name);
public sealed record WorkReportResponse(ReportCounts Summary, List<ReportGroup> Projects,
    List<ReportGroup> Assignees, List<ReportAssignee> AssigneeOptions);
