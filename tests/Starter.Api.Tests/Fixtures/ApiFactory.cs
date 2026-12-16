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
            b.UseSetting("ConnectionStrings:Db", connection)
             .UseSetting("Jwt:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
    }

    public async Task DisposeAsync()
    {
        if (factory != null) await factory.DisposeAsync();
        if (db != null) await db.DisposeAsync();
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
