using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    public async Task<DashboardResponse> DashboardAsync(Guid user, DateOnly today,
        int overduePage, int upcomingPage, int todayPage, int myOverduePage)
    {
        if (overduePage is < 1 or > 1000000 || upcomingPage is < 1 or > 1000000 ||
            todayPage is < 1 or > 1000000 || myOverduePage is < 1 or > 1000000 ||
            today > DateOnly.MaxValue.AddDays(-3))
            throw new ValidationException("Invalid dashboard query.");

        var visible = Accessible(user).AsNoTracking();
        var counts = await visible.GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);
        var total = counts.Values.Sum();
        var done = counts.GetValueOrDefault(IssueStatus.DONE);

        async Task<PagedResponse<IssueResponse>> Deadlines(IQueryable<Issue> query, int page)
        {
            const int size = 5;
            var count = await query.CountAsync();
            var rows = await query.OrderBy(x => x.DueDate).ThenBy(x => x.Id)
                .Skip((page - 1) * size).Take(size).ToListAsync();
            return new(count, page, size, await ResponsesAsync(user, rows));
        }

        var active = visible.Where(x => x.Status != IssueStatus.DONE);
        var mine = active.Where(x => x.AssigneeId == user);
        var through = today.AddDays(3);
        return new(total, counts.GetValueOrDefault(IssueStatus.OPEN),
            counts.GetValueOrDefault(IssueStatus.IN_PROGRESS), done,
            total == 0 ? 0 : Math.Round(100m * done / total, 1),
            await Deadlines(active.Where(x => x.DueDate < today), overduePage),
            await Deadlines(active.Where(x => x.DueDate >= today && x.DueDate <= through), upcomingPage),
            await Deadlines(mine.Where(x => x.DueDate == today), todayPage),
            await Deadlines(mine.Where(x => x.DueDate < today), myOverduePage));
    }
}
