using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Common.Exceptions;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed partial class IssueService
{
    private AttachmentStorage Files => attachments ?? throw new InvalidOperationException("Attachment storage not configured.");

    private IQueryable<IssueAttachment> VisibleAttachments(Guid user, Guid id)
    {
        var visible = db.AccessibleIssues(user).Where(x => x.Id == id);
        return db.Set<IssueAttachment>().Where(x => x.IssueId == id && visible.Any());
    }

    public async Task<PagedResponse<AttachmentResponse>> AttachmentsAsync(Guid user, Guid id, int page)
    {
        const int size = 10;
        if (page < 1 || page > int.MaxValue / size) throw new ValidationException("Invalid page.");
        if (!await db.AccessibleIssues(user).AnyAsync(x => x.Id == id)) throw new NotFoundException();
        var query = VisibleAttachments(user, id);
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new AttachmentResponse(x.Id, x.UploaderId, x.FileName, x.ContentType, x.Size, x.CreatedAt))
            .ToListAsync();
        return new(total, page, size, rows);
    }

    public async Task<AttachmentResponse> UploadAttachmentAsync(Guid user, Guid id, IFormFile file)
    {
        if (!await db.AccessibleIssues(user).AnyAsync(x => x.Id == id)) throw new NotFoundException();
        var name = AttachmentStorage.FileName(file.FileName);
        var attachmentId = Guid.NewGuid();
        var contentType = await Files.SaveAsync(attachmentId, file, name);
        var row = new IssueAttachment
        {
            Id = attachmentId, IssueId = id, UploaderId = user, FileName = name,
            ContentType = contentType, Size = file.Length
        };
        try
        {
            db.Add(row);
            await db.SaveChangesAsync();
        }
        catch
        {
            Files.Delete(attachmentId);
            throw;
        }
        return new(row.Id, row.UploaderId, row.FileName, row.ContentType, row.Size, row.CreatedAt);
    }

    public async Task<AttachmentDownload> DownloadAttachmentAsync(Guid user, Guid id, Guid attachmentId)
    {
        var row = await VisibleAttachments(user, id).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == attachmentId) ?? throw new NotFoundException();
        return new(Files.Open(row.Id), row.ContentType, row.FileName);
    }

    public async Task DeleteAttachmentAsync(Guid user, Guid id, Guid attachmentId)
    {
        var count = await VisibleAttachments(user, id).Where(x => x.Id == attachmentId &&
            (x.UploaderId == user || db.Users.Any(u => u.Id == user && u.Role == UserRole.ADMIN)))
            .ExecuteDeleteAsync();
        if (count == 0) throw new NotFoundException();
        Files.Delete(attachmentId);
    }
}
