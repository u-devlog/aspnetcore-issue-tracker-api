using Serilog;
using Starter.Api.Common.Responses;
using Starter.Api.Extensions;
using Starter.Api.Middlewares;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, log) => log.MinimumLevel.Warning()
    .MinimumLevel.Override("Serilog.AspNetCore.RequestLoggingMiddleware", Serilog.Events.LogEventLevel.Information)
    .WriteTo.Console());
builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddSingleton<Starter.Api.Services.IssueListCache>();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddApiDocumentation();

var app = builder.Build();
await app.InitializeDatabaseAsync();

app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseStatusCodePages(c => c.HttpContext.Response.WriteAsJsonAsync(
    new ErrorResponse(false, $"HTTP {c.HttpContext.Response.StatusCode}", c.HttpContext.TraceIdentifier)));
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
