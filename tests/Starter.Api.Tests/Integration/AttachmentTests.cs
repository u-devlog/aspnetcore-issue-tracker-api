using System.Net;
using System.Net.Http.Json;
using System.Text;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class AttachmentTests(ApiFactory factory)
{
    private static async Task<HttpResponseMessage> Upload(HttpClient client, string path, string name, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", name);
        return await client.PostAsync(path, form);
    }

    [Fact]
    public async Task AttachmentsRespectIssueAccessAndUploaderDeletion()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        static async Task<Guid> Me(HttpClient client) =>
            (await ReadDataAsync(await client.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var issue = await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/issues",
            new { title = "Attachment", type = "TASK", priority = "LOW", status = "OPEN", assigneeId = await Me(worker) }));
        var issueUrl = "/api/v1/issues/" + issue.GetProperty("id").GetGuid();
        var path = issueUrl + "/attachments";
        var bytes = Encoding.UTF8.GetBytes("Attachment contents");
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(other, path, "test.txt", bytes)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(worker, path, "fake.png", bytes)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(worker, path, "test.html", bytes)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(worker, path, "empty.txt", [])).StatusCode);
        var oversized = await Upload(worker, path, "large.txt", new byte[10 * 1024 * 1024 + 1]);
        Assert.True(oversized.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge);

        var row = await ReadDataAsync(await Upload(worker, path, "../notes.txt", bytes));
        Assert.Equal("notes.txt", row.GetProperty("fileName").GetString());
        var url = path + "/" + row.GetProperty("id").GetGuid();
        Assert.Equal(1, (await ReadDataAsync(await owner.GetAsync(path))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync(url)).StatusCode);
        var download = await owner.GetAsync(url);
        Assert.Equal("text/plain", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());
        await ReadDataAsync(await owner.DeleteAsync(issueUrl));
        Assert.Equal(HttpStatusCode.NotFound, (await worker.GetAsync(url)).StatusCode);
        await ReadDataAsync(await owner.PostAsync(issueUrl + "/restore", null));
        await ReadDataAsync(await worker.DeleteAsync(url));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(url)).StatusCode);

        var adminDelete = await ReadDataAsync(await Upload(worker, path, "again.txt", bytes));
        await factory.GrantAdminAsync(await Me(other));
        await ReadDataAsync(await other.DeleteAsync(path + "/" + adminDelete.GetProperty("id").GetGuid()));
        Assert.Equal(0, (await ReadDataAsync(await worker.GetAsync(path))).GetProperty("total").GetInt32());
    }
}
