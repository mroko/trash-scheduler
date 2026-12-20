using ClosedXML.Excel;
using TrashScheduler.Core;

namespace TrashScheduler.Parser;

public static class ExcelReader
{
    public static IReadOnlyList<SourceMonth> Read(string path, Action<string> log)
    {
        var file = Path.GetFileName(path);
        using var workbook = new XLWorkbook(path);
        var result = new List<SourceMonth>();
        foreach (var sheet in workbook.Worksheets)
        {
            if (sheet.Visibility == XLWorksheetVisibility.Visible)
                result.AddRange(ReadSheet(workbook, sheet, $"{file}, {sheet.Name}", log));
            else
                log($"{file}, {sheet.Name}: hidden sheet skipped");
        }

        return result;
    }

    private static List<SourceMonth> ReadSheet(XLWorkbook workbook, IXLWorksheet sheet, string source, Action<string> log)
    {
        var texts = sheet.CellsUsed(XLCellsUsedOptions.Contents)
            .Select(c => (Cell: c, Text: CityText.Clean(c.GetString())))
            .Where(c => c.Text.Length > 0)
            .ToList();

        var area = texts.Select(t => CityText.ParseArea(t.Text)).FirstOrDefault(a => a is not null)
            ?? throw new ParserException($"{source}: no area title found.");
        var legend = ReadLegend(workbook, sheet, texts, source);
        var streets = area == CityText.MultiFamilyArea ? "" : ReadStreets(texts, source);

        var months = new List<SourceMonth>();
        var hidden = new List<string>();
        foreach (var (cell, text) in texts)
        {
            if (CityText.ParseMonth(text) is not { } firstDay)
                continue;
            if (cell.WorksheetRow().IsHidden || cell.WorksheetColumn().IsHidden)
            {
                hidden.Add(text);
                continue;
            }

            var where = $"{source}, {text}";
            months.Add(new SourceMonth(area, firstDay, ReadMonth(workbook, sheet, cell.Address, firstDay, legend, where), streets, source));
        }

        if (hidden.Count > 0)
            log($"{source}: hidden months skipped: {string.Join(", ", hidden)}");
        if (months.Count == 0)
            throw new ParserException($"{source}: no months found.");
        return months;
    }

    private static Dictionary<DateOnly, IReadOnlyList<WasteType>> ReadMonth(
        XLWorkbook workbook, IXLWorksheet sheet, IXLAddress header, DateOnly firstDay, Legend legend, string where)
    {
        // The weekday row under the month name gives the columns; a day is a block of small cells, each with its own colour
        var labelRow = header.RowNumber + 1;
        var columns = new List<int>();
        for (var column = header.ColumnNumber; columns.Count < 7 && column < header.ColumnNumber + 30; column++)
        {
            if (CityText.Clean(sheet.Cell(labelRow, column).GetString()) == CityText.Weekdays[columns.Count])
                columns.Add(column);
        }

        if (columns.Count < 7)
            throw new ParserException($"{where}: weekday names not found.");

        var dayWidth = columns[1] - columns[0];
        var daysInMonth = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        var found = new List<(int Day, int Column, int Row)>();
        for (var row = labelRow + 1; row <= labelRow + 18 && found.Count < daysInMonth; row++)
        {
            for (var i = 0; i < 7 && found.Count < daysInMonth; i++)
            {
                if (int.TryParse(sheet.Cell(row, columns[i]).GetString(), out var day))
                    found.Add((day, i, row));
            }
        }

        MonthCheck.Verify(firstDay, found.Select(d => (d.Day, d.Column)).ToList(), where);

        var rows = found.Select(d => d.Row).Distinct().ToList();
        var dayHeight = rows.Zip(rows.Skip(1), (a, b) => b - a).Min();
        var result = new Dictionary<DateOnly, IReadOnlyList<WasteType>>();
        foreach (var (day, i, row) in found)
        {
            var types = new HashSet<WasteType>();
            for (var r = row; r < row + dayHeight; r++)
            {
                for (var c = columns[i]; c < columns[i] + dayWidth; c++)
                {
                    if (legend.Resolve(FillOf(workbook, sheet.Cell(r, c)), $"{where}, day {day}") is { } type)
                        types.Add(type);
                }
            }

            if (types.Count > 0)
                result.Add(firstDay.AddDays(day - 1), types.Order().ToList());
        }

        return result;
    }

    private static Legend ReadLegend(XLWorkbook workbook, IXLWorksheet sheet, List<(IXLCell Cell, string Text)> texts, string source)
    {
        var colours = new Dictionary<WasteType, Rgb>();
        foreach (var (cell, text) in texts)
        {
            if (CityText.ParseLegendName(text) is not { } type)
                continue;

            // The colour sample is just left of the name
            for (var column = cell.Address.ColumnNumber - 1; column >= Math.Max(1, cell.Address.ColumnNumber - 4); column--)
            {
                var colour = FillOf(workbook, sheet.Cell(cell.Address.RowNumber, column));
                if (colour.IsCloseTo(Rgb.White))
                    continue;
                colours[type] = colour;
                break;
            }
        }

        return new Legend(colours, source);
    }

    private static string ReadStreets(List<(IXLCell Cell, string Text)> texts, string source)
    {
        var label = texts.FirstOrDefault(t => t.Text == CityText.StreetsLabel).Cell
            ?? throw new ParserException($"{source}: street list not found.");
        return texts
            .Where(t => t.Cell.Address.RowNumber == label.Address.RowNumber && t.Cell.Address.ColumnNumber > label.Address.ColumnNumber)
            .OrderBy(t => t.Cell.Address.ColumnNumber)
            .Select(t => t.Text)
            .FirstOrDefault() ?? throw new ParserException($"{source}: the street list is empty.");
    }

    private static Rgb FillOf(XLWorkbook workbook, IXLCell cell)
    {
        var fill = cell.Style.Fill;
        if (fill.PatternType == XLFillPatternValues.None)
            return Rgb.White;

        var colour = fill.BackgroundColor;
        if (colour.ColorType != XLColorType.Theme)
            return new Rgb(colour.Color.R, colour.Color.G, colour.Color.B);

        var theme = workbook.Theme.ResolveThemeColor(colour.ThemeColor).Color;
        return Tint(new Rgb(theme.R, theme.G, theme.B), colour.ThemeTint);
    }

    /// <summary>Excel's rule for "darker" and "lighter" theme colours: only the HSL lightness changes.</summary>
    private static Rgb Tint(Rgb colour, double tint)
    {
        double r = colour.R / 255.0, g = colour.G / 255.0, b = colour.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        var lightness = (max + min) / 2;
        var newLightness = tint < 0 ? lightness * (1 + tint) : lightness + (1 - lightness) * tint;

        // Same hue and saturation: the distances of the channels from the lightness scale with the available range
        var range = 1 - Math.Abs(2 * lightness - 1);
        var scale = range < 1e-9 ? 0 : (1 - Math.Abs(2 * newLightness - 1)) / range;
        return new Rgb(Apply(r), Apply(g), Apply(b));

        int Apply(double channel) => (int)Math.Round((newLightness + (channel - lightness) * scale) * 255);
    }
}
