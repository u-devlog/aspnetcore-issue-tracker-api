namespace Starter.Api.DTOs.Issues;

public sealed record ProjectRequest(string? Name, string? Description);
public sealed record ArchiveProjectRequest(bool? Archived);
public sealed record ProjectResponse(Guid Id, string Name, string? Description, Guid OwnerId,
    DateTime? ArchivedAt, bool CanManage, int Total, int Open, int InProgress, int InReview, int Done);
