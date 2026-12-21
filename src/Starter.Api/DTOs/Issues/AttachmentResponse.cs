namespace Starter.Api.DTOs.Issues;

public sealed record AttachmentResponse(Guid Id, Guid UploaderId, string FileName, string ContentType, long Size, DateTime CreatedAt);
public sealed record AttachmentDownload(Stream Content, string ContentType, string FileName);
