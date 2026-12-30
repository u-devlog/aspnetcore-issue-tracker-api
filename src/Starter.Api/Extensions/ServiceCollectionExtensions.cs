using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Starter.Api.Common.Responses;
using Starter.Api.DTOs.Auth;
using Starter.Api.DTOs.Issues;
using Starter.Api.Entities;
using Starter.Api.Services;
using Starter.Api.Services.Interfaces;
using Starter.Api.Validators;

namespace Starter.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IIssueService, IssueService>();
        services.AddScoped<IssueReportService>();
        services.AddScoped<IssueExportService>();
        services.AddScoped<ChecklistService>();
        services.AddSingleton<AttachmentStorage>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IValidator<RegisterRequest>, RegisterRequestValidator>();
        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddScoped<IValidator<IssueQueryRequest>, IssueQueryRequestValidator>();
        services.AddScoped<IValidator<CreateIssueRequest>, CreateIssueRequestValidator>();
        services.AddScoped<IValidator<UpdateIssueRequest>, UpdateIssueRequestValidator>();

        services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(allowIntegerValues: false)))
            .ConfigureApiBehaviorOptions(o =>
            {
                o.SuppressMapClientErrors = true;
                o.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(
                    new ErrorResponse(false, "Invalid request.", context.HttpContext.TraceIdentifier));
            });
    }
}
