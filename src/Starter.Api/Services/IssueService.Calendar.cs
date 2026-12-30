using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    public async Task<PagedResponse<IssueResponse>> CalendarAsync(Guid user, DateOnly from, DateOnly to, int page, Guid? projectId = null)
    {
        const int size = 100;
        if (to < from || to.DayNumber - from.DayNumber > 61 || page is < 1 or > 1000000)
            throw new ValidationException("Invalid calendar range or page.");

        var query = db.AccessibleIssues(user).AsNoTracking()
            .Where(x => x.DueDate >= from && x.DueDate <= to);
        if (projectId.HasValue) query = query.Where(x => x.ProjectId == projectId);
        var total = await query.CountAsync();
        var rows = await query.OrderBy(x => x.DueDate).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync();
        return new(total, page, size, await db.IssueResponsesAsync(user, rows));
    }
}
