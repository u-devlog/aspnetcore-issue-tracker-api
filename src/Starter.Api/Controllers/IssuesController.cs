using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Services;
using Starter.Api.Services.Interfaces;

namespace Starter.Api.Controllers;

[Route("api/v1/issues")]
public sealed class IssuesController(IIssueService service, IssueReportService reports, IssueExportService exports)
    : AuthenticatedController
{
    [HttpGet]
    public async Task<ApiResponse<PagedResponse<IssueResponse>>> List([FromQuery] IssueQueryRequest query) =>
        new(await service.ListAsync(UserId, query));

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] IssueQueryRequest query)
    {
        var data = await exports.ExportIssuesAsync(UserId, query);
        Response.Headers.CacheControl = "no-store";
        return File(data, Services.ExcelExports.ContentType, $"issues-{DateTime.UtcNow.AddHours(9):yyyy-MM-dd}.xlsx");
    }

    [HttpGet("report/export")]
    public async Task<IActionResult> ExportReport(DateOnly? from, DateOnly? to,
        Guid? projectId = null, Guid? assigneeId = null)
    {
        var data = await exports.ExportReportAsync(UserId,
            from ?? throw new FluentValidation.ValidationException("Start date is required."),
            to ?? throw new FluentValidation.ValidationException("End date is required."), projectId, assigneeId);
        Response.Headers.CacheControl = "no-store";
        return File(data, Services.ExcelExports.ContentType, $"work-report-{from:yyyy-MM-dd}-{to:yyyy-MM-dd}.xlsx");
    }

    [HttpGet("calendar")]
    public async Task<ApiResponse<PagedResponse<IssueResponse>>> Calendar(DateOnly? from, DateOnly? to, int page = 1, Guid? projectId = null) =>
        new(await service.CalendarAsync(UserId,
            from ?? throw new FluentValidation.ValidationException("Start date is required."),
            to ?? throw new FluentValidation.ValidationException("End date is required."), page, projectId));

    [HttpGet("report")]
    public async Task<ApiResponse<WorkReportResponse>> Report(DateOnly? from, DateOnly? to,
        Guid? projectId = null, Guid? assigneeId = null) =>
        new(await reports.ReportAsync(UserId,
            from ?? throw new FluentValidation.ValidationException("Start date is required."),
            to ?? throw new FluentValidation.ValidationException("End date is required."), projectId, assigneeId));

    [HttpGet("dashboard")]
    public async Task<ApiResponse<DashboardResponse>> Dashboard(
        DateOnly? today = null, int overduePage = 1, int upcomingPage = 1) =>
        new(await service.DashboardAsync(UserId, today ?? DateOnly.FromDateTime(DateTime.UtcNow),
            overduePage, upcomingPage));

    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<IssueResponse>> Get(Guid id) =>
        new(await service.GetAsync(UserId, id));

    [HttpPost]
    [ProducesResponseType<ApiResponse<IssueResponse>>(201)]
    public async Task<IActionResult> Create(CreateIssueRequest request)
    {
        var row = await service.CreateAsync(UserId, request);
        return CreatedAtAction(nameof(Get), new { id = row.Id },
            new ApiResponse<IssueResponse>(row));
    }

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<IssueResponse>> Update(Guid id, UpdateIssueRequest request) =>
        new(await service.UpdateAsync(UserId, id, request));

    [HttpPatch("{id:guid}/status")]
    public async Task<ApiResponse<bool>> ChangeStatus(Guid id, StatusRequest request)
    {
        await service.ChangeStatusAsync(UserId, id, request);
        return new(true);
    }

    [HttpGet("{id:guid}/comments")]
    public async Task<ApiResponse<PagedResponse<CommentResponse>>> Comments(Guid id, int page = 1) =>
        new(await service.CommentsAsync(UserId, id, page));

    [HttpPost("{id:guid}/comments")]
    public async Task<ApiResponse<bool>> AddComment(Guid id, CommentRequest request)
    {
        await service.AddCommentAsync(UserId, id, request);
        return new(true);
    }

    [HttpPut("{id:guid}/comments/{commentId:guid}")]
    public async Task<ApiResponse<bool>> EditComment(Guid id, Guid commentId, CommentRequest request)
    {
        await service.EditCommentAsync(UserId, id, commentId, request);
        return new(true);
    }

    [HttpDelete("{id:guid}/comments/{commentId:guid}")]
    public async Task<ApiResponse<bool>> DeleteComment(Guid id, Guid commentId)
    {
        await service.DeleteCommentAsync(UserId, id, commentId);
        return new(true);
    }

    [HttpGet("{id:guid}/attachments")]
    public async Task<ApiResponse<PagedResponse<AttachmentResponse>>> Attachments(Guid id, int page = 1) =>
        new(await service.AttachmentsAsync(UserId, id, page));

    [HttpPost("{id:guid}/attachments")]
    [RequestSizeLimit(Services.AttachmentStorage.MaxRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = Services.AttachmentStorage.MaxFileSize)]
    public async Task<ApiResponse<AttachmentResponse>> UploadAttachment(Guid id, IFormFile file) =>
        new(await service.UploadAttachmentAsync(UserId, id, file));

    [HttpGet("{id:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(Guid id, Guid attachmentId)
    {
        var file = await service.DownloadAttachmentAsync(UserId, id, attachmentId);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpDelete("{id:guid}/attachments/{attachmentId:guid}")]
    public async Task<ApiResponse<bool>> DeleteAttachment(Guid id, Guid attachmentId)
    {
        await service.DeleteAttachmentAsync(UserId, id, attachmentId);
        return new(true);
    }

    [HttpGet("{id:guid}/history")]
    public async Task<ApiResponse<PagedResponse<Entities.IssueHistory>>> History(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        new(await service.HistoryAsync(UserId, id, page, pageSize));

    [HttpPost("{id:guid}/restore")]
    public async Task<ApiResponse<IssueResponse>> Restore(Guid id) =>
        new(await service.RestoreAsync(UserId, id));

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<bool>> Delete(Guid id)
    {
        await service.DeleteAsync(UserId, id);
        return new(true);
    }
}
