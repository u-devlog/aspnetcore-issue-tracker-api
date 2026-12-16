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
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
    }
}
