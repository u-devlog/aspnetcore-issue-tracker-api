using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;

namespace Starter.Api.Services.Interfaces;

public interface IIssueService
{
    Task<IssueResponse> GetAsync(Guid user, Guid id);
    Task<PagedResponse<IssueResponse>> ListAsync(Guid user, IssueQueryRequest search);
    Task<IssueResponse> CreateAsync(Guid user, CreateIssueRequest input);
    Task<IssueResponse> UpdateAsync(Guid user, Guid id, UpdateIssueRequest input);
    Task<IssueResponse> RestoreAsync(Guid user, Guid id);
    Task<PagedResponse<Entities.IssueHistory>> HistoryAsync(Guid user, Guid id, int page, int pageSize);
    Task<List<RecurringTaskResponse>> RecurringTasksAsync(Guid user);
    Task<Guid> CreateRecurringTaskAsync(Guid user, RecurringTaskRequest request);
    Task UpdateRecurringTaskAsync(Guid user, Guid id, RecurringTaskRequest request);
    Task ActivateRecurringTaskAsync(Guid user, Guid id, RecurringTaskActivation request);
    Task<int> GenerateRecurringTasksAsync(DateOnly today, CancellationToken cancellationToken = default);
    Task<List<ProjectResponse>> ProjectsAsync(Guid user);
    Task<Guid> CreateProjectAsync(Guid user, ProjectRequest request);
    Task UpdateProjectAsync(Guid user, Guid id, ProjectRequest request);
    Task ArchiveProjectAsync(Guid user, Guid id, ArchiveProjectRequest request);
    Task<PagedResponse<IssueResponse>> CalendarAsync(Guid user, DateOnly from, DateOnly to, int page, Guid? projectId = null);
    Task<byte[]> ExportIssuesAsync(Guid user, IssueQueryRequest search);
    Task<byte[]> ExportReportAsync(Guid user, DateOnly from, DateOnly to, Guid? projectId, Guid? assigneeId);
    Task<WorkReportResponse> ReportAsync(Guid user, DateOnly from, DateOnly to, Guid? projectId, Guid? assigneeId);
    Task<DashboardResponse> DashboardAsync(Guid user, DateOnly today, int overduePage, int upcomingPage);
    Task<NotificationPage> NotificationsAsync(Guid user, int page);
    Task ReadNotificationAsync(Guid user, Guid id);
    Task ChangeStatusAsync(Guid user, Guid id, StatusRequest request);
    Task<PagedResponse<CommentResponse>> CommentsAsync(Guid user, Guid id, int page);
    Task AddCommentAsync(Guid user, Guid id, CommentRequest request);
    Task EditCommentAsync(Guid user, Guid id, Guid commentId, CommentRequest request);
    Task DeleteCommentAsync(Guid user, Guid id, Guid commentId);
    Task<PagedResponse<AttachmentResponse>> AttachmentsAsync(Guid user, Guid id, int page);
    Task<AttachmentResponse> UploadAttachmentAsync(Guid user, Guid id, IFormFile file);
    Task<AttachmentDownload> DownloadAttachmentAsync(Guid user, Guid id, Guid attachmentId);
    Task DeleteAttachmentAsync(Guid user, Guid id, Guid attachmentId);
    Task DeleteAsync(Guid user, Guid id);
}
