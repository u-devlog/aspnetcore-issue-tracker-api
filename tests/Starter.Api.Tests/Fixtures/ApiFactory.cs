using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.Extensions.DependencyInjection;
using Starter.Api.Data;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Testcontainers.PostgreSql;
using Xunit;

namespace Starter.Api.Tests.Fixtures;

[CollectionDefinition("Postgres")]
public class DatabaseCollection : ICollectionFixture<ApiFactory> { }

public class ApiFactory : IAsyncLifetime
{
    public HttpClient CreateClient() => factory.CreateClient();

    public HubConnection CreateNotificationConnection(HttpClient client) =>
        new HubConnectionBuilder().WithUrl("http://localhost/api/v1/hubs/notifications", options =>
        {
            options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            options.Transports = HttpTransportType.LongPolling;
            options.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization?.Parameter);
        }).Build();

    public async Task<int> GenerateRecurringAsync(DateOnly today)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<Starter.Api.Services.Interfaces.IIssueService>()
            .GenerateRecurringTasksAsync(today);
    }

    public async Task GrantAdminAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(x => x.Id == id);
        user.Role = Enums.UserRole.ADMIN;
        await db.SaveChangesAsync();
    }

    public async Task ExpireRefreshTokenAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var count = await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.RefreshExpires, DateTime.UtcNow.AddMinutes(-1)));
        Assert.Equal(1, count);
    }

    private readonly string attachmentDirectory = Path.Combine(Path.GetTempPath(), "issue-attachments-" + Guid.NewGuid());
    private PostgreSqlContainer? db;
    private WebApplicationFactory<Program> factory = null!;

    public async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable("STARTER_TEST_DB");
        if (connection == null)
        {
            db = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await db.StartAsync();
            connection = db.GetConnectionString();
        }
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Redis", Environment.GetEnvironmentVariable("STARTER_TEST_REDIS") ?? "")
             .UseSetting("ConnectionStrings:Db", connection)
             .UseSetting("Attachments:Directory", attachmentDirectory)
             .UseSetting("RecurringTasks:Enabled", "false")
             .UseSetting("Jwt:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
    }

    public async Task DisposeAsync()
    {
        if (factory != null) await factory.DisposeAsync();
        if (db != null) await db.DisposeAsync();
        if (Directory.Exists(attachmentDirectory)) Directory.Delete(attachmentDirectory, recursive: true);
    }

    public static async Task<JsonElement> ReadDataAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("success").GetBoolean());
        return json.GetProperty("data");
    }

    public static async Task<string> Login(HttpClient client, string email)
    {
        email = Guid.NewGuid().ToString("N") + email;
        var body = new { email, password = "Example123!", name = "Tester" };
        await ReadDataAsync(await client.PostAsJsonAsync("/api/v1/auth/register", body));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/auth/register", body)).StatusCode);
        var tokens = await ReadDataAsync(await client.PostAsJsonAsync("/api/v1/auth/login", body));
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("accessToken").GetString());
        return tokens.GetProperty("refreshToken").GetString()!;
    }
}
