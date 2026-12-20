using ClosedXML.Excel;
using TrashScheduler.Core;
using TrashScheduler.Parser;

namespace TrashScheduler.Parser.Tests;

/// <summary>A small workbook laid out like the city's, damaged in different ways.</summary>
public class ExcelErrorTests
{
    private static readonly (string Name, XLColor Colour)[] LegendRows =
    [
        ("ZMIESZANE", XLColor.Black), ("ODPADY ZIELONE", XLColor.FromArgb(198, 89, 17)), ("ODPADY BIO Z KUCHNI", XLColor.FromArgb(255, 0, 255)),
        ("MAKULATURA", XLColor.FromArgb(0, 176, 240)), ("SZKŁO", XLColor.FromArgb(0, 176, 80)), ("PLASTIK", XLColor.FromArgb(255, 255, 0)),
        ("POPIOŁY", XLColor.FromArgb(166, 166, 166)), ("GABARYTY", XLColor.FromArgb(112, 48, 160)),
    ];

    /// <summary>April 2026 starts on Wednesday: day 1 is in row 7, day 6 in row 9.</summary>
    private static IReadOnlyList<SourceMonth> Read(Action<IXLWorksheet>? damage = null, Action<string>? log = null)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Rejon 1");
        for (var i = 0; i < LegendRows.Length; i++)
        {
            sheet.Cell(i + 1, 20).Style.Fill.SetBackgroundColor(LegendRows[i].Colour);
            sheet.Cell(i + 1, 21).Value = LegendRows[i].Name;
        }

        sheet.Cell(1, 1).Value = "REJON 1 - zabudowa jednorodzinna";
        sheet.Cell(5, 1).Value = "KWIECIEŃ 2026";
        for (var i = 0; i < 7; i++)
            sheet.Cell(6, 1 + 2 * i).Value = CityText.Weekdays[i];
        for (var day = 1; day <= 30; day++)
            sheet.Cell(7 + 2 * ((day + 1) / 7), 1 + 2 * ((day + 1) % 7)).Value = day;

        // Day 1: plastic. Day 2: mixed on the left, glass on the right
        sheet.Range(7, 5, 8, 6).Style.Fill.SetBackgroundColor(XLColor.FromArgb(255, 255, 0));
        sheet.Range(7, 7, 8, 7).Style.Fill.SetBackgroundColor(XLColor.Black);
        sheet.Range(7, 8, 8, 8).Style.Fill.SetBackgroundColor(XLColor.FromArgb(0, 176, 80));
        sheet.Cell(30, 1).Value = "ULICE";
        sheet.Cell(30, 2).Value = "Polna, Leśna";
        damage?.Invoke(sheet);

        var path = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid()}.xlsx");
        workbook.SaveAs(path);
        try
        {
            return ExcelReader.Read(path, log ?? (_ => { }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string ErrorOf(Action<IXLWorksheet> damage) => Assert.Throws<ParserException>(() => Read(damage)).Message;

    [Fact]
    public void An_undamaged_sheet_is_read()
    {
        var month = Assert.Single(Read());

        Assert.Equal("Polna, Leśna", month.StreetText);
        Assert.Equal(2, month.Days.Count);
        Assert.Equal([WasteType.Plastic], month.Days[new DateOnly(2026, 4, 1)]);
        Assert.Equal([WasteType.Glass, WasteType.Mixed], month.Days[new DateOnly(2026, 4, 2)]);
    }

    [Fact]
    public void Swapped_colours_in_the_legend_are_followed()
    {
        var month = Assert.Single(Read(s =>
        {
            s.Cell(5, 20).Style.Fill.SetBackgroundColor(XLColor.FromArgb(255, 255, 0));
            s.Cell(6, 20).Style.Fill.SetBackgroundColor(XLColor.FromArgb(0, 176, 80));
        }));

        Assert.Equal([WasteType.Glass], month.Days[new DateOnly(2026, 4, 1)]);
    }

    [Fact]
    public void An_unknown_colour_stops_with_the_exact_day() =>
        Assert.Contains("KWIECIEŃ 2026, day 1: the colour #FF0000", ErrorOf(s => s.Cell(8, 6).Style.Fill.SetBackgroundColor(XLColor.Red)));

    [Fact]
    public void A_wrong_month_title_is_noticed_by_the_weekdays() =>
        Assert.Contains("day 1 is under ŚR, but it is WT", ErrorOf(s => s.Cell(5, 1).Value = "WRZESIEŃ 2026"));

    [Fact]
    public void A_missing_day_is_noticed() => Assert.Contains("expected days 1-30", ErrorOf(s => s.Cell(9, 1).Clear(XLClearOptions.Contents)));

    [Fact]
    public void A_missing_legend_entry_is_noticed() => Assert.Contains("no colour for Szkło", ErrorOf(s => s.Cell(5, 21).Clear(XLClearOptions.Contents)));

    [Fact]
    public void Two_waste_types_with_one_colour_are_noticed() =>
        Assert.Contains("not unique", ErrorOf(s => s.Cell(5, 20).Style.Fill.SetBackgroundColor(XLColor.FromArgb(255, 255, 0))));

    [Fact]
    public void Missing_titles_are_noticed()
    {
        Assert.Contains("no area title", ErrorOf(s => s.Cell(1, 1).Value = "REJON"));
        Assert.Contains("no months", ErrorOf(s => s.Cell(5, 1).Value = "KWIECIEŃ"));
        Assert.Contains("street list", ErrorOf(s => s.Cell(30, 1).Value = ""));
        Assert.Contains("weekday names", ErrorOf(s => s.Cell(6, 3).Value = "Wtorek"));
    }
}
