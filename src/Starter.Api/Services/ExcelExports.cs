using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Starter.Api.DTOs.Issues;
using Starter.Api.Enums;

namespace Starter.Api.Services;

internal static class ExcelExports
{
    internal const int MaxDataRows = 1_048_575;
    internal const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";
    private sealed record Sheet(string Name, string[] Headers, IEnumerable<object?[]> Rows);

    public static byte[] Issues(IEnumerable<IssueResponse> issues) =>
        Workbook(new Sheet("업무 목록",
            ["제목", "유형", "상태", "우선순위", "업무요청자", "업무담당자", "등록일(KST)", "마감일", "프로젝트"],
            issues.Select(x => new object?[]
            {
                x.Title,
                x.Type switch { IssueType.FEATURE => "기능", IssueType.BUG => "버그", _ => "작업" },
                x.Status switch { IssueStatus.IN_PROGRESS => "진행 중", IssueStatus.IN_REVIEW => "검수 대기",
                    IssueStatus.DONE => "완료", _ => "대기" },
                x.Priority switch { IssuePriority.HIGH => "높음", IssuePriority.LOW => "낮음", _ => "보통" },
                x.Requester?.Name, x.Assignee?.Name,
                x.CreatedAt.AddHours(9).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                x.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), x.ProjectName
            })));

    public static byte[] Report(WorkReportResponse report, DateOnly from, DateOnly to)
    {
        string[] headers = ["등록 업무", "대기", "진행 중", "검수 대기", "완료 업무", "기한 초과", "완료율(%)"];
        object?[] Counts(ReportCounts c) =>
            [c.Total, c.Open, c.InProgress, c.InReview, c.Done, c.Overdue, c.CompletionRate];

        Sheet Groups(string name, string label, IEnumerable<ReportGroup> groups) =>
            new(name, [label, .. headers], groups.Select(g => new object?[] { g.Name }.Concat(Counts(g.Counts)).ToArray()));

        return Workbook(
            new Sheet("리포트 요약", ["시작일(KST)", "종료일(KST)", .. headers],
                new[] { new object?[] { from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }.Concat(Counts(report.Summary)).ToArray() }),
            Groups("프로젝트별 현황", "프로젝트", report.Projects),
            Groups("담당자별 현황", "업무담당자", report.Assignees));
    }

    private static byte[] Workbook(params Sheet[] sheets)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Xml(string path, XElement document)
            {
                using var entry = zip.CreateEntry(path).Open();
                new XDocument(document).Save(entry);
            }

            var sheetIndexes = Enumerable.Range(1, sheets.Length).ToArray();
            Xml("[Content_Types].xml", new XElement(Types + "Types",
                new XElement(Types + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Types + "Default", new XAttribute("Extension", "xml"),
                    new XAttribute("ContentType", "application/xml")),
                new XElement(Types + "Override", new XAttribute("PartName", "/xl/workbook.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                sheetIndexes.Select(i => new XElement(Types + "Override",
                    new XAttribute("PartName", $"/xl/worksheets/sheet{i}.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));

            XElement Relationship(string id, string type, string target) =>
                new(PackageRelationships + "Relationship", new XAttribute("Id", id),
                    new XAttribute("Type", OfficeRelationships.NamespaceName + "/" + type), new XAttribute("Target", target));

            Xml("_rels/.rels", new XElement(PackageRelationships + "Relationships",
                Relationship("rId1", "officeDocument", "xl/workbook.xml")));
            Xml("xl/_rels/workbook.xml.rels", new XElement(PackageRelationships + "Relationships",
                sheetIndexes.Select(i => Relationship($"rId{i}", "worksheet", $"worksheets/sheet{i}.xml"))));
            Xml("xl/workbook.xml", new XElement(Spreadsheet + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", OfficeRelationships),
                new XElement(Spreadsheet + "sheets", sheetIndexes.Select(i => new XElement(Spreadsheet + "sheet",
                    new XAttribute("name", sheets[i - 1].Name), new XAttribute("sheetId", i),
                    new XAttribute(OfficeRelationships + "id", $"rId{i}"))))));

            for (var i = 0; i < sheets.Length; i++)
                WriteSheet(zip, sheets[i], i + 1);
        }
        return stream.ToArray();
    }

    private static void WriteSheet(ZipArchive zip, Sheet sheet, int index)
    {
        using var entry = zip.CreateEntry($"xl/worksheets/sheet{index}.xml").Open();
        using var xml = XmlWriter.Create(entry, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        var ns = Spreadsheet.NamespaceName;
        xml.WriteStartElement("worksheet", ns);
        xml.WriteStartElement("sheetData", ns);

        var rowNumber = 0;
        void Row(IEnumerable<object?> cells)
        {
            rowNumber++;
            if (rowNumber > MaxDataRows + 1)
                throw new FluentValidation.ValidationException("Too many rows for an Excel worksheet.");
            xml.WriteStartElement("row", ns);
            xml.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));
            var column = 0;
            foreach (var value in cells)
            {
                xml.WriteStartElement("c", ns);
                xml.WriteAttributeString("r", ((char)('A' + column++)) + rowNumber.ToString(CultureInfo.InvariantCulture));
                if (value is int or decimal)
                {
                    xml.WriteAttributeString("t", "n");
                    xml.WriteElementString("v", ns, Convert.ToString(value, CultureInfo.InvariantCulture));
                }
                else
                {
                    // Inline text cells preserve titles as text, even when they start with '='.
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", ns);
                    xml.WriteStartElement("t", ns);
                    xml.WriteAttributeString("xml", "space", XNamespace.Xml.NamespaceName, "preserve");
                    xml.WriteString(XmlText(value?.ToString() ?? ""));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }

        Row(sheet.Headers);
        foreach (var row in sheet.Rows) Row(row);
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static string XmlText(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var rune in value.EnumerateRunes())
            if (rune.Value > char.MaxValue || XmlConvert.IsXmlChar((char)rune.Value))
                result.Append(rune.ToString());
        return Regex.Replace(result.ToString(), "_x[0-9a-fA-F]{4}_", match => "_x005F_" + match.Value[1..]);
    }
}
