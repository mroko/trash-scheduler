using TrashScheduler.Core;
using TrashScheduler.Parser;

namespace TrashScheduler.Parser.Tests;

/// <summary>The files published for 2026. The expected numbers were counted with independent scripts before the parser existed.</summary>
public class RealFilesTests
{
    private const string Excel = "HARMONOGRAM-2026-od-dnia-01.04.2026.xlsx";
    private const string PdfFromApril = "Harmonogram-Reda-2026.pdf";
    private const string PdfToMarch = "Harmonogram-2026.pdf";

    private static readonly Repository Repository = Repository.Find(AppContext.BaseDirectory);
    private static readonly List<string> Warnings = [];
    private static readonly Lazy<ScheduleData> Year2026 = new(() =>
    {
        var rules = HandFiles.Read<StreetRules>(Repository.StreetRules);
        var catalog = new StreetCatalog(HandFiles.Read<IReadOnlyList<string>>(Repository.Teryt), rules.Aliases);
        string[] files = [Excel, PdfFromApril, PdfToMarch];
        return new ScheduleBuilder(catalog, rules, [], Warnings.Add).Build(files.SelectMany(f => Read(f)).ToList(), DateTimeOffset.UnixEpoch);
    });

    private static IReadOnlyList<SourceMonth> Read(string file, Action<string>? log = null) =>
        SourceFiles.Read(Path.Combine(Repository.Sources, file), log ?? (_ => { }));

    private static DateOnly Day(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd");

    [Theory]
    [InlineData(Excel, 9, new[] { 81, 73, 92, 92, 93, 72, 206 })]
    [InlineData(PdfFromApril, 9, new[] { 81, 73, 92, 92, 93, 72, 206 })]
    [InlineData(PdfToMarch, 3, new[] { 30, 25, 32, 33, 30, 27, 67 })]
    public void Every_collection_day_is_found(string file, int months, int[] days)
    {
        var areas = Read(file).GroupBy(m => m.Area).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();

        Assert.Equal(["1", "2", "3", "4", "5", "6", "multi"], areas.Select(a => a.Key));
        Assert.All(areas, a => Assert.Equal(months, a.Count()));
        Assert.Equal(days, areas.Select(a => a.Sum(m => m.Days.Count)));
    }

    [Fact]
    public void Excel_and_pdf_agree_on_every_day_and_street()
    {
        static IEnumerable<string> Flat(string file) => Read(file)
            .OrderBy(m => m.Area, StringComparer.Ordinal).ThenBy(m => m.FirstDay)
            .SelectMany(m => m.Days.OrderBy(d => d.Key).Select(d => $"{m.Area} {d.Key:O} {string.Join(",", d.Value)}").Append(m.StreetText));

        Assert.Equal(Flat(Excel), Flat(PdfFromApril));
    }

    [Fact]
    public void Hidden_months_are_skipped_and_reported()
    {
        var log = new List<string>();

        Assert.DoesNotContain(Read(Excel, log.Add), m => m.FirstDay < Day("2026-04-01"));
        Assert.Equal(7, log.Count(l => l.EndsWith("hidden months skipped: STYCZEŃ 2026, LUTY 2026, MARZEC 2026")));
    }

    [Theory]
    [InlineData("1", "2026-01-02", new[] { WasteType.Bio })]
    [InlineData("1", "2026-04-10", new[] { WasteType.Bio, WasteType.Paper })]
    [InlineData("1", "2026-12-29", new[] { WasteType.Green, WasteType.Ashes })]
    [InlineData("4", "2026-12-05", new[] { WasteType.Large })]
    [InlineData("multi", "2026-04-07", new[] { WasteType.Bio, WasteType.Paper, WasteType.Mixed })]
    public void Days_read_by_eye_from_the_calendar_match(string area, string date, WasteType[] types) =>
        Assert.Equal(types, Year2026.Value.Collections[area][Day(date)]);

    [Fact]
    public void Both_editions_join_into_one_full_year()
    {
        Assert.All(Year2026.Value.Coverage.Values, ranges => Assert.Equal([new DateRange(Day("2026-01-01"), Day("2026-12-31"))], ranges));
        Assert.Equal(953, Year2026.Value.Collections.Values.Sum(days => days.Count));
        Assert.DoesNotContain(Year2026.Value.Collections["multi"].Values, types => types.Contains(WasteType.Ashes));
    }

    [Theory]
    [InlineData("Pucka", "58", "2026-12-20", "5")]
    [InlineData("Pucka", "58b", "2026-12-20", null)]
    [InlineData("Pucka", "58d", "2026-12-20", "3")]
    [InlineData("Pucka", "61", "2026-12-20", "2")]
    [InlineData("Pucka", "3", "2026-02-01", "6")]
    [InlineData("Aleja Lipowa", "24B1", "2026-12-20", "4")]
    [InlineData("Potokowa", "1", "2026-12-20", null)]
    [InlineData("Marii Konopnickiej", "7", "2026-12-20", "1")]
    [InlineData("Malinowa", "2", "2026-03-31", null)]
    [InlineData("Malinowa", "2", "2026-04-01", "2")]
    public void Addresses_lead_to_the_right_area(string street, string number, string date, string? area)
    {
        Assert.Contains(Year2026.Value.Streets, s => s.Name == street);

        Assert.Equal(area, AddressLookup.FindArea(Year2026.Value, street, HouseNumber.Parse(number), Day(date)));
    }

    [Fact]
    public void Potokowa_is_the_only_conflict_and_is_reported()
    {
        _ = Year2026.Value;

        Assert.Equal("Potokowa is listed in areas 1 and 6 without house numbers, skipped", Assert.Single(Warnings, w => w.Contains("listed in areas")));
    }

    [Fact]
    public void The_result_survives_writing_and_reading()
    {
        var json = ScheduleJson.Write(Year2026.Value);

        Assert.True(ScheduleDiff.SameContent(Year2026.Value, ScheduleJson.Read(json)));
    }
}
