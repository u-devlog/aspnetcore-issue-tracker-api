using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using Starter.Api.Tests.Fixtures;
using Xunit;
using static Starter.Api.Tests.Fixtures.ApiFactory;

namespace Starter.Api.Tests.Integration;

[Collection("Postgres")]
public class ExcelExportTests(ApiFactory factory)
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public async Task ExportsAllFilteredRowsAndThreeReportSheetsWithExistingPermissions()
    {
        using var owner = factory.CreateClient();
        using var worker = factory.CreateClient();
        using var other = factory.CreateClient();
        await Login(owner, "excel-owner@test.com");
        await Login(worker, "excel-worker@test.com");
        await Login(other, "excel-other@test.com");
        var assignee = (await ReadDataAsync(await worker.GetAsync("/api/v1/users/me"))).GetProperty("id").GetGuid();
        var project = (await ReadDataAsync(await owner.PostAsJsonAsync("/api/v1/projects", new { name = "엑셀 프로젝트" }))).GetGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(9));
        const string issues = "/api/v1/issues";
        const string formulaTitle = "=1+1 export & <업무>";
        async Task<Guid> Add(string title, Guid? projectId, Guid? assigneeId, string status = "OPEN") =>
            (await ReadDataAsync(await owner.PostAsJsonAsync(issues, new
            {
                title, projectId, assigneeId, status, type = "TASK", priority = "HIGH", dueDate = today.AddDays(-1)
            }))).GetProperty("id").GetGuid();

        await Add(formulaTitle, project, assignee);
        var completed = await Add("export B", project, null, "IN_PROGRESS");
        var statusUrl = issues + "/" + completed + "/status";
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "IN_REVIEW" }));
        await ReadDataAsync(await owner.PatchAsJsonAsync(statusUrl, new { status = "DONE" }));
        await Add("other project", null, null);
        var deleted = await Add("export deleted", project, assignee);
        await ReadDataAsync(await owner.DeleteAsync(issues + "/" + deleted));

        var filters = "?projectId=" + project + "&keyword=export&priority=HIGH&sortBy=title&sortOrder=desc";
        var path = issues + "/export" + filters + "&page=2&pageSize=1";
        var list = await ReadDataAsync(await owner.GetAsync(issues + filters));
        var expectedTitles = list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("title").GetString());
        var sheets = await Workbook(await owner.GetAsync(path));
        Assert.Single(sheets);
        var rows = Rows(sheets[0]);
        Assert.Equal(3, rows.Length);
        Assert.Equal("제목", Value(rows[0][0]));
        Assert.Equal(expectedTitles, rows.Skip(1).Select(row => Value(row[0])));
        var formulaRow = Assert.Single(rows.Skip(1).Where(r => Value(r[0]) == formulaTitle));
        Assert.Equal("inlineStr", formulaRow[0].Attribute("t")!.Value);
        Assert.Null(formulaRow[0].Element(Ns + "f"));
        Assert.Equal("엑셀 프로젝트", Value(formulaRow[8]));
        Assert.Equal("높음", Value(formulaRow[3]));
        Assert.Equal(today.AddDays(-1).ToString("yyyy-MM-dd"), Value(formulaRow[7]));
        Assert.Equal(2, Rows((await Workbook(await worker.GetAsync(path)))[0]).Length);
        Assert.Single(Rows((await Workbook(await other.GetAsync(path)))[0]));
        Assert.Single(Rows((await Workbook(await owner.GetAsync(path + "&assignedToMe=true")))[0]));
        Assert.Equal(2, Rows((await Workbook(await owner.GetAsync(path + "&status=DONE")))[0]).Length);

        var reportFilters = $"?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}&projectId={project}";
        var reportPath = issues + "/report/export" + reportFilters;
        var reportSummary = (await ReadDataAsync(await owner.GetAsync(issues + "/report" + reportFilters)))
            .GetProperty("summary");
        var report = await Workbook(await owner.GetAsync(reportPath));
        Assert.Equal(3, report.Length);
        var summary = Rows(report[0])[1];
        Assert.Equal("2", Value(summary[2]));
        Assert.Equal("1", Value(summary[6]));
        Assert.Equal("1", Value(summary[7]));
        Assert.Equal("50", Value(summary[8]));
        Assert.Equal(reportSummary.GetProperty("total").GetRawText(), Value(summary[2]));
        Assert.Equal(reportSummary.GetProperty("done").GetRawText(), Value(summary[6]));
        Assert.Equal(reportSummary.GetProperty("overdue").GetRawText(), Value(summary[7]));
        Assert.Equal("n", summary[8].Attribute("t")!.Value);
        Assert.Equal("엑셀 프로젝트", Value(Rows(report[1])[1][0]));
        Assert.Equal(3, Rows(report[2]).Length);
        var filtered = await Workbook(await owner.GetAsync(reportPath + "&assigneeId=" + assignee));
        Assert.Equal("1", Value(Rows(filtered[0])[1][2]));
        var hidden = await Workbook(await other.GetAsync(reportPath));
        Assert.Equal("0", Value(Rows(hidden[0])[1][2]));
        Assert.Single(Rows(hidden[1]));
        using var guest = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(reportPath)).StatusCode);
    }

    private static XElement[][] Rows(XDocument sheet) =>
        sheet.Descendants(Ns + "row").Select(r => r.Elements(Ns + "c").ToArray()).ToArray();

    private static string Value(XElement cell) => cell.Value;

    private static async Task<XDocument[]> Workbook(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.NotNull(zip.GetEntry("_rels/.rels"));
        Assert.NotNull(zip.GetEntry("xl/_rels/workbook.xml.rels"));
        using var workbook = zip.GetEntry("xl/workbook.xml")!.Open();
        var count = XDocument.Load(workbook).Descendants(Ns + "sheet").Count();
        return Enumerable.Range(1, count).Select(i =>
        {
            using var sheet = zip.GetEntry($"xl/worksheets/sheet{i}.xml")!.Open();
            return XDocument.Load(sheet);
        }).ToArray();
    }
}
