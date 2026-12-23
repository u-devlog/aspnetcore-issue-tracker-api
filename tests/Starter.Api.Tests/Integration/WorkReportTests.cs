using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class WorkReportTests(ApiFactory factory)
{
    [Fact]
    public async Task ReportAggregatesRegisteredIssuesAndRespectsVisibilityAndFilters()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "report-owner@test.com");
        await Login(worker, "report-worker@test.com");
        await Login(other, "report-other@test.com");
        var assignee = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var project = (await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/projects", new { name = "Report project" }))).GetGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(9));
        var yesterday = today.AddDays(-1);
        const string issues = "/api/v1/issues";
        var report = issues + $"/report?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}";

        async Task<Guid> Add(Guid? projectId, Guid? assigneeId, string status = "OPEN") =>
            (await ReadDataAsync(await owner.PostAsJsonAsync(issues, new
            {
                title = "Report work", type = "TASK", priority = "MEDIUM", status,
                dueDate = yesterday, projectId, assigneeId
            }))).GetProperty("id").GetGuid();

        await Add(project, assignee);
        var complete = await Add(project, null, "IN_PROGRESS");
        var statusUrl = issues + "/" + complete + "/status";
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "DONE" }));
        await Add(null, null);
        var deleted = await Add(project, assignee);
        await ReadDataAsync(await owner.DeleteAsync(issues + "/" + deleted));

        static int Count(JsonElement r, string key) => r.GetProperty("summary").GetProperty(key).GetInt32();
        var result = await ReadDataAsync(await owner.GetAsync(report));
        Assert.Equal(3, Count(result, "total"));
        Assert.Equal(2, Count(result, "open"));
        Assert.Equal(1, Count(result, "done"));
        Assert.Equal(2, Count(result, "overdue"));
        Assert.Equal(33.3m, result.GetProperty("summary").GetProperty("completionRate").GetDecimal());
        Assert.Equal("Report project", result.GetProperty("projects")[0].GetProperty("name").GetString());
        Assert.Equal(2, result.GetProperty("projects")[0].GetProperty("counts").GetProperty("total").GetInt32());
        Assert.Equal(2, result.GetProperty("assignees").GetArrayLength());
        Assert.Equal(assignee, result.GetProperty("assigneeOptions")[0].GetProperty("id").GetGuid());
        Assert.Equal(2, Count(await ReadDataAsync(await owner.GetAsync(report + "&projectId=" + project)), "total"));
        Assert.Equal(1, Count(await ReadDataAsync(await owner.GetAsync(report + "&projectId=" + project + "&assigneeId=" + assignee)), "total"));
        Assert.Equal(1, Count(await ReadDataAsync(await worker.GetAsync(report)), "total"));
        var hidden = await ReadDataAsync(await other.GetAsync(report + "&projectId=" + project));
        Assert.Equal(0, Count(hidden, "total"));
        Assert.Empty(hidden.GetProperty("assigneeOptions").EnumerateArray());
        Assert.Empty(hidden.GetProperty("projects").EnumerateArray());
        var previous = await ReadDataAsync(await owner.GetAsync(issues + $"/report?from={yesterday:yyyy-MM-dd}&to={yesterday:yyyy-MM-dd}"));
        Assert.Equal(0, Count(previous, "total"));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(issues + $"/report?from={today:yyyy-MM-dd}&to={yesterday:yyyy-MM-dd}")).StatusCode);
        using var guest = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(report)).StatusCode);
    }
}
