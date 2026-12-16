namespace Starter.Api.Common.Responses;

public sealed record ApiResponse<T>(T Data, bool Success = true);
