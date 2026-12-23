using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class ProjectTests(ApiFactory factory)
{
    [Fact]
    public async Task ProjectManagementAndFiltersPreserveIssueAccess()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "owner@test.com");
        await Login(worker, "worker@test.com");
        await Login(other, "other@test.com");
        const string projects = "/api/v1/projects";
        const string issues = "/api/v1/issues";
        var workerId = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var project = (await ReadDataAsync(await owner.PostAsJsonAsync(projects, new { name = "Project A" }))).GetGuid();
        var privateProject = (await ReadDataAsync(await owner.PostAsJsonAsync(projects, new { name = "Private" }))).GetGuid();
        var projectUrl = projects + "/" + project;
        Assert.Empty((await ReadDataAsync(await worker.GetAsync(projects))).EnumerateArray());
        var body = new { title = "Assigned", type = "TASK", status = "OPEN", priority = "HIGH", assigneeId = (Guid?)workerId, projectId = (Guid?)project, dueDate = "2028-02-02" };
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(issues, body)).StatusCode);
        var row = await ReadDataAsync(await owner.PostAsJsonAsync(issues, body));
        var url = issues + "/" + row.GetProperty("id").GetGuid();
        await ReadDataAsync(await owner.PostAsJsonAsync(issues, body with { title = "Owner only", assigneeId = null }));
        await ReadDataAsync(await owner.PostAsJsonAsync(issues, body with { projectId = privateProject, assigneeId = null }));
        await ReadDataAsync(await owner.PostAsJsonAsync(issues, body with { projectId = null }));

        var list = await ReadDataAsync(await worker.GetAsync(projects));
        Assert.Single(list.EnumerateArray());
        Assert.Equal("Project A", list[0].GetProperty("name").GetString());
        Assert.Equal(1, list[0].GetProperty("total").GetInt32());
        Assert.False(list[0].GetProperty("canManage").GetBoolean());
        Assert.Empty((await ReadDataAsync(await other.GetAsync(projects))).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PutAsJsonAsync(projectUrl, new { name = "Rename" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PatchAsJsonAsync(projectUrl + "/archive", new { archived = true })).StatusCode);
        var filter = issues + "?projectId=" + project;
        var workerItems = await ReadDataAsync(await worker.GetAsync(filter));
        Assert.Equal(1, workerItems.GetProperty("total").GetInt32());
        Assert.Equal("Project A", workerItems.GetProperty("items")[0].GetProperty("projectName").GetString());
        Assert.Equal(2, (await ReadDataAsync(await owner.GetAsync(filter))).GetProperty("total").GetInt32());
        Assert.Equal(1, (await ReadDataAsync(await worker.GetAsync(issues + "/calendar?from=2028-02-01&to=2028-02-29&projectId=" + project))).GetProperty("total").GetInt32());

        await ReadDataAsync(await owner.PutAsJsonAsync(projectUrl, new { name = "Renamed" }));
        workerItems = await ReadDataAsync(await worker.GetAsync(filter));
        Assert.Equal("Renamed", workerItems.GetProperty("items")[0].GetProperty("projectName").GetString());
        await ReadDataAsync(await owner.PatchAsJsonAsync(projectUrl + "/archive", new { archived = true }));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(issues, body)).StatusCode);
        await ReadDataAsync(await owner.PutAsJsonAsync(url, body with { title = "Still connected" }));
        await ReadDataAsync(await owner.PutAsJsonAsync(url, body with { projectId = null }));
        Assert.Equal(0, (await ReadDataAsync(await worker.GetAsync(filter))).GetProperty("total").GetInt32());
        await ReadDataAsync(await owner.PatchAsJsonAsync(projectUrl + "/archive", new { archived = false }));
        await ReadDataAsync(await owner.PutAsJsonAsync(url, body));
        Assert.Equal(1, (await ReadDataAsync(await worker.GetAsync(filter))).GetProperty("total").GetInt32());
    }
}
