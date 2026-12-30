using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed class IssueReportService(AppDbContext db)
{
    public async Task<WorkReportResponse> ReportAsync(Guid user, DateOnly from, DateOnly to,
        Guid? projectId, Guid? assigneeId)
    {
        if (from <= DateOnly.MinValue || to >= DateOnly.MaxValue || to < from)
            throw new ValidationException("Invalid report date range.");

        // The report uses Korean calendar dates and the current state of issues registered in that period.
        var start = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue).AddHours(-9), DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-9), DateTimeKind.Utc);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(9));

        var rows = await db.AccessibleIssues(user).AsNoTracking()
            .Where(x => x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => new { x.ProjectId, x.AssigneeId, x.Status })
            .Select(g => new ReportBucket(g.Key.ProjectId, g.Key.AssigneeId, g.Key.Status,
                g.Count(), g.Count(x => x.Status != IssueStatus.DONE && x.DueDate < today)))
            .ToListAsync();

        var assigneeIds = rows.Where(x => x.AssigneeId.HasValue).Select(x => x.AssigneeId!.Value).Distinct().ToArray();
        var people = await db.Users.AsNoTracking().Where(x => assigneeIds.Contains(x.Id))
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new ReportAssignee(x.Id, x.Name)).ToListAsync();
        var personNames = people.ToDictionary(x => x.Id, x => x.Name);

        var filtered = rows.Where(x => (!projectId.HasValue || x.ProjectId == projectId) &&
            (!assigneeId.HasValue || x.AssigneeId == assigneeId)).ToList();
        var projectIds = filtered.Where(x => x.ProjectId.HasValue).Select(x => x.ProjectId!.Value).Distinct().ToArray();
        var projectNames = await db.Set<Project>().AsNoTracking().Where(x => projectIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name);

        List<ReportGroup> Groups(Func<ReportBucket, Guid?> key, Dictionary<Guid, string> names, string unassigned) =>
            filtered.GroupBy(key)
                .Select(g => new ReportGroup(g.Key,
                    g.Key is Guid id ? names.GetValueOrDefault(id, unassigned) : unassigned, Summarize(g)))
                .OrderByDescending(x => x.Counts.Total).ThenBy(x => x.Name).ThenBy(x => x.Id).ToList();

        return new(Summarize(filtered), Groups(x => x.ProjectId, projectNames, "미지정"),
            Groups(x => x.AssigneeId, personNames, "미지정"), people);
    }

    private sealed record ReportBucket(Guid? ProjectId, Guid? AssigneeId, IssueStatus Status, int Count, int Overdue);

    private static ReportCounts Summarize(IEnumerable<ReportBucket> rows)
    {
        var items = rows.ToList();
        int Count(IssueStatus state) => items.Where(x => x.Status == state).Sum(x => x.Count);
        return new(items.Sum(x => x.Count), Count(IssueStatus.OPEN), Count(IssueStatus.IN_PROGRESS),
            Count(IssueStatus.IN_REVIEW), Count(IssueStatus.DONE), items.Sum(x => x.Overdue));
    }
}
