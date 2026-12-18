using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using Starter.Api.Data;
using Starter.Api.DTOs.Issues;
using Page = Starter.Api.Common.Responses.PagedResponse<Starter.Api.DTOs.Issues.IssueResponse>;

namespace Starter.Api.Services;

public sealed class IssueListCache : IDisposable
{
    private readonly ConnectionMultiplexer? redis;
    private readonly ILogger<IssueListCache> log;

    public IssueListCache(IConfiguration configuration, ILogger<IssueListCache> log)
    {
        this.log = log;
        var endpoint = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(endpoint)) return;

        var options = ConfigurationOptions.Parse(endpoint);
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 1;
        options.ConnectTimeout = 1000;
        options.AsyncTimeout = 500;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        redis = ConnectionMultiplexer.Connect(options);
    }

    public async Task<Page> GetAsync(AppDbContext db, Guid user, IssueQueryRequest search, Func<Task<Page>> load)
    {
        if (redis?.IsConnected != true) return await load();

        var revision = await db.Database.SqlQueryRaw<Guid>(
            """SELECT revision AS "Value" FROM issue_cache_revision WHERE singleton""").SingleAsync();
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(search)));
        var key = $"issues:v1:{revision:N}:{user:N}:{hash}";
        var store = redis.GetDatabase();
        try
        {
            var value = await store.StringGetAsync(key);
            if (value.HasValue && JsonSerializer.Deserialize<Page>(value.ToString()) is { } page)
                return page;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            log.LogWarning("Redis read failed ({Error}), using PostgreSQL", ex.GetType().Name);
            return await load();
        }
        catch (JsonException)
        {
            log.LogWarning("Invalid cached issue page, reloading");
        }

        var result = await load();
        try
        {
            await store.StringSetAsync(key, JsonSerializer.Serialize(result), TimeSpan.FromSeconds(60));
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            log.LogWarning("Redis write failed ({Error})", ex.GetType().Name);
        }
        return result;
    }

    public void Dispose() => redis?.Dispose();
}
