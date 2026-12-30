using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Services;

public sealed class IssueExportService(AppDbContext db, IValidator<IssueQueryRequest> queryRules,
    IssueReportService reports)
{
    public async Task<byte[]> ExportIssuesAsync(Guid user, IssueQueryRequest search)
    {
        queryRules.ValidateAndThrow(search);
        if (search.DeletedOnly)
            throw new ValidationException("Only active issues can be exported.");

        var limit = ExcelExports.MaxDataRows;
        var issues = await db.OrderedIssues(user, search).Take(limit + 1).ToListAsync();
        if (issues.Count > limit)
            throw new ValidationException("Too many issues for a single Excel worksheet.");

        return ExcelExports.Issues(await db.IssueResponsesAsync(user, issues));
    }

    public async Task<byte[]> ExportReportAsync(Guid user, DateOnly from, DateOnly to,
        Guid? projectId, Guid? assigneeId) =>
        ExcelExports.Report(await reports.ReportAsync(user, from, to, projectId, assigneeId), from, to);
}
