using TrashScheduler.Core;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace TrashScheduler.Parser;

/// <summary>Reads the text and the coloured shapes of the PDF. No image recognition.</summary>
public static class PdfReader
{
    private sealed record Text(string Value, double Left, double Right, double Baseline)
    {
        public double Centre => (Left + Right) / 2;
    }

    private sealed record Shape(PdfRectangle Box, Rgb Colour)
    {
        public bool Contains(double x, double y) => Box.Left <= x && x <= Box.Right && Box.Bottom <= y && y <= Box.Top;
    }

    private sealed record Day(int Number, int Column, double Baseline);

    public static IReadOnlyList<SourceMonth> Read(string path)
    {
        using var document = PdfDocument.Open(path);
        return document.GetPages().SelectMany(page => ReadPage(page, $"{Path.GetFileName(path)}, page {page.Number}")).ToList();
    }

    private static List<SourceMonth> ReadPage(Page page, string source)
    {
        var lines = ReadLines(page);
        if (lines.Count == 0)
            throw new ParserException($"{source}: no text found. It is probably a scanned image; enter the changes in overrides.json.");

        var shapes = page.Paths
            .Where(p => p.IsFilled && !p.IsClipping && p.FillColor is not null)
            .SelectMany(p => p.Select(part => (Box: part.GetBoundingRectangle(), Colour: ToRgb(p.FillColor!.ToRGBValues()))))
            .Where(s => s.Box is { Width: > 2, Height: > 2 })
            .Select(s => new Shape(s.Box!.Value, s.Colour))
            .ToList();

        var area = lines.Select(l => CityText.ParseArea(Join(l))).FirstOrDefault(a => a is not null)
            ?? throw new ParserException($"{source}: no area title found.");
        var legend = ReadLegend(lines, shapes, source);

        var months = new List<(DateOnly FirstDay, Dictionary<DateOnly, IReadOnlyList<WasteType>> Days)>();
        var calendarBottom = double.MaxValue;
        for (var i = 0; i < lines.Count; i++)
        {
            for (var w = 0; w + 1 < lines[i].Count; w++)
            {
                var (name, year) = (lines[i][w], lines[i][w + 1]);
                if (CityText.ParseMonth($"{name.Value} {year.Value}") is not { } firstDay)
                    continue;

                var where = $"{source}, {name.Value} {year.Value}";
                var (days, bottom) = ReadMonth(lines.Skip(i + 1).ToList(), (name.Left + year.Right) / 2, shapes, firstDay, legend, where);
                months.Add((firstDay, days));
                calendarBottom = Math.Min(calendarBottom, bottom);
            }
        }

        if (months.Count == 0)
            throw new ParserException($"{source}: no months found.");

        var streets = area == CityText.MultiFamilyArea ? "" : ReadStreets(lines, calendarBottom, source);
        return months.Select(m => new SourceMonth(area, m.FirstDay, m.Days, streets, source)).ToList();
    }

    private static (Dictionary<DateOnly, IReadOnlyList<WasteType>> Days, double Bottom) ReadMonth(
        List<List<Text>> linesBelow, double centre, List<Shape> shapes, DateOnly firstDay, Legend legend, string where)
    {
        // Three months stand side by side; pick the seven weekday names around this month's title
        var labels = linesBelow
            .Select(line => line.Where(t => CityText.Weekdays.Contains(t.Value)).ToList())
            .Where(line => line.Count >= 7 && line.Count % 7 == 0)
            .Take(1)
            .SelectMany(line => line.Chunk(7))
            .FirstOrDefault(week => week[0].Left <= centre && centre <= week[6].Right);
        if (labels is null || !labels.Select(l => l.Value).SequenceEqual(CityText.Weekdays))
            throw new ParserException($"{where}: weekday names not found.");

        var width = (labels[6].Centre - labels[0].Centre) / 6;
        var left = labels[0].Centre - width / 2;
        var daysInMonth = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        var days = linesBelow
            .Where(line => line[0].Baseline < labels[0].Baseline)
            .SelectMany(line => line)
            .Where(t => t.Left >= left && t.Left < left + 7 * width && t.Value.Length <= 2 && t.Value.All(char.IsAsciiDigit))
            .Take(daysInMonth)
            .Select(t => new Day(int.Parse(t.Value), (int)((t.Left - left) / width), t.Baseline))
            .ToList();
        MonthCheck.Verify(firstDay, days.Select(d => (d.Number, d.Column)).ToList(), where);

        var rows = days.Select(d => d.Baseline).Distinct().ToList();
        var height = rows.Zip(rows.Skip(1), (a, b) => a - b).Where(d => d > 3).Min();
        double[] shares = [.15, .4, .6, .85];
        var result = new Dictionary<DateOnly, IReadOnlyList<WasteType>>();
        foreach (var day in days)
        {
            // Look at 16 points spread over the cell; the number stands in its upper part
            var types = new HashSet<WasteType>();
            foreach (var x in shares)
            {
                foreach (var y in shares)
                {
                    var (px, py) = (left + (day.Column + x) * width, day.Baseline + (.28 - y) * height);
                    var top = shapes.LastOrDefault(s => s.Contains(px, py));
                    if (top is not null && legend.Resolve(top.Colour, $"{where}, day {day.Number}") is { } type)
                        types.Add(type);
                }
            }

            if (types.Count > 0)
                result.Add(firstDay.AddDays(day.Number - 1), types.Order().ToList());
        }

        return (result, days[^1].Baseline);
    }

    private static Legend ReadLegend(List<List<Text>> lines, List<Shape> shapes, string source)
    {
        var colours = new Dictionary<WasteType, Rgb>();
        foreach (var line in lines)
        {
            // The legend shares its lines with the page title, so try every ending of the line
            for (var start = 0; start < line.Count; start++)
            {
                if (CityText.ParseLegendName(Join(line.Skip(start))) is not { } type)
                    continue;

                var sample = shapes.LastOrDefault(s => s.Contains(line[start].Left - 8, line[start].Baseline + 2) && s.Box.Width < 40);
                if (sample is not null)
                    colours[type] = sample.Colour;
            }
        }

        return new Legend(colours, source);
    }

    private static string ReadStreets(List<List<Text>> lines, double calendarBottom, string source)
    {
        var below = lines.Where(l => l[0].Baseline < calendarBottom - 5).SelectMany(l => l).ToList();
        if (!below.Any(t => t.Value == CityText.StreetsLabel))
            throw new ParserException($"{source}: street list not found.");
        return CityText.Clean(Join(below.Where(t => t.Value != CityText.StreetsLabel)));
    }

    /// <summary>Words grouped into lines, top to bottom, left to right.</summary>
    private static List<List<Text>> ReadLines(Page page)
    {
        var lines = new List<List<Text>>();
        var words = page.GetWords()
            .Select(w => new Text(CityText.Clean(w.Text), w.BoundingBox.Left, w.BoundingBox.Right, w.Letters[0].StartBaseLine.Y))
            .Where(w => w.Value.Length > 0)
            .OrderByDescending(w => w.Baseline);
        foreach (var word in words)
        {
            if (lines.Count > 0 && lines[^1][0].Baseline - word.Baseline < 2.5)
                lines[^1].Add(word);
            else
                lines.Add([word]);
        }

        return lines.Select(l => l.OrderBy(w => w.Left).ToList()).ToList();
    }

    private static string Join(IEnumerable<Text> texts) => string.Join(' ', texts.Select(t => t.Value));

    private static Rgb ToRgb((double R, double G, double B) colour) =>
        new((int)Math.Round(colour.R * 255), (int)Math.Round(colour.G * 255), (int)Math.Round(colour.B * 255));
}
