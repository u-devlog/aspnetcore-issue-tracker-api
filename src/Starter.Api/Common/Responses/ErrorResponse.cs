namespace Starter.Api.Common.Responses;

public sealed record ErrorResponse(bool Success, string Error, string TraceId);
