using System.Net;
using System.Net.Http.Json;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class RoleApiTests(ApiFactory factory)
{
    [Fact]
    public async Task RoleChangesTakeEffectWithExistingAccessToken()
    {
        using var admin = factory.CreateClient();
        using var member = factory.CreateClient();
        await Login(admin, "admin@example.com");
        await Login(member, "member@example.com");
        const string me = "/api/v1/users/me";
        var adminId = (await ReadDataAsync(await admin.GetAsync(me))).GetProperty("id").GetGuid();
        await factory.GrantAdminAsync(adminId);
        var profile = await ReadDataAsync(await member.GetAsync(me));
        Assert.Equal("USER", profile.GetProperty("role").GetString());
        var roleUrl = $"/api/v1/users/{profile.GetProperty("id").GetGuid()}/role";
        var promote = new { role = "ADMIN" };
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync(roleUrl, promote)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(roleUrl, new { role = "UNKNOWN" })).StatusCode);

        const string issues = "/api/v1/issues";
        var body = new { title = Guid.NewGuid().ToString(), type = "TASK", status = "OPEN", priority = "LOW" };
        var row = await ReadDataAsync(await admin.PostAsJsonAsync(issues, body));
        var url = issues + "/" + row.GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(url)).StatusCode);

        await ReadDataAsync(await admin.PutAsJsonAsync(roleUrl, promote));
        var page = await ReadDataAsync(await member.GetAsync(issues + "?keyword=" + body.title));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        await ReadDataAsync(await member.GetAsync(url));
        await ReadDataAsync(await member.PutAsJsonAsync(url, body with { status = "IN_PROGRESS" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsJsonAsync(roleUrl, new { role = "USER" })).StatusCode);

        var filtered = issues + "?keyword=" + body.title;
        Assert.Equal(1, (await ReadDataAsync(await member.GetAsync(filtered))).GetProperty("total").GetInt32());
        await ReadDataAsync(await admin.PutAsJsonAsync(roleUrl, new { role = "USER" }));
        Assert.Equal(0, (await ReadDataAsync(await member.GetAsync(filtered))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync(roleUrl, promote)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.DeleteAsync(url)).StatusCode);
        await ReadDataAsync(await admin.PutAsJsonAsync(roleUrl, promote));
        await ReadDataAsync(await member.DeleteAsync(url));
    }
}
