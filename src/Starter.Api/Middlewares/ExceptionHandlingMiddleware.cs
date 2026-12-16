using FluentValidation;
using Serilog;
using Starter.Api.Common.Responses;
using Starter.Api.Common.Exceptions;

namespace Starter.Api.Middlewares;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (Exception ex) when (!ctx.Response.HasStarted)
        {
            var (code, message) = ex switch
            {
                ValidationException v => (400, v.Message),
                BadHttpRequestException b => (b.StatusCode, "Invalid request."),
                UnauthorizedAccessException => (401, "Invalid credentials or token."),
                NotFoundException => (404, "Resource not found."),
                Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => (409, "Issue changed. Reload and retry."),
                ConflictException => (409, "Email already registered."),
                _ => (500, "Internal server error.")
            };
            if (code == 500) Log.Error(ex, "Unhandled error {TraceId}", ctx.TraceIdentifier);
            ctx.Response.StatusCode = code;
            await ctx.Response.WriteAsJsonAsync(new ErrorResponse(false, message, ctx.TraceIdentifier));
        }
    }
}
