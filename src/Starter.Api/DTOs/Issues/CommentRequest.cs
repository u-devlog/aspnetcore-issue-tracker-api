using System.Text.Json.Serialization;
using Starter.Api.Enums;

namespace Starter.Api.DTOs.Issues;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StatusRequest(IssueStatus? Status, string? Reason = null);
public sealed record CommentRequest(string? Body);
public sealed record CommentResponse(Guid Id, Guid AuthorId, string AuthorName, string Body,
    DateTime CreatedAt, DateTime? EditedAt);
