using Microsoft.EntityFrameworkCore;
using Starter.Api.Data;

namespace Starter.Api.Extensions;

public static class DatabaseExtensions
{
    public static void AddDatabase(this IServiceCollection services, IConfiguration config) =>
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(config.GetConnectionString("Db")));

    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
        await database.EnsureCreatedAsync();
        // EnsureCreated does not upgrade existing PostgreSQL tables.
        await database.ExecuteSqlRawAsync("""
            ALTER TABLE "USERS" ADD COLUMN IF NOT EXISTS "ROLE" text NOT NULL DEFAULT 'USER'
            """);
    }
}
