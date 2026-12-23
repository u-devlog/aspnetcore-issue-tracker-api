using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    public async Task<byte[]> ExportIssuesAsync(Guid user, IssueQueryRequest search)
    {
        queryRules.ValidateAndThrow(search);
        if (search.DeletedOnly)
            throw new ValidationException("Only active issues can be exported.");

        var limit = ExcelExports.MaxDataRows;
        var issues = await OrderedIssues(user, search).Take(limit + 1).ToListAsync();
        if (issues.Count > limit)
            throw new ValidationException("Too many issues for a single Excel worksheet.");

        return ExcelExports.Issues(await ResponsesAsync(user, issues));
    }

    public async Task<byte[]> ExportReportAsync(Guid user, DateOnly from, DateOnly to,
        Guid? projectId, Guid? assigneeId) =>
        ExcelExports.Report(await ReportAsync(user, from, to, projectId, assigneeId), from, to);
}
