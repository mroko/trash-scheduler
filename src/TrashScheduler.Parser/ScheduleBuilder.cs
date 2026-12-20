using TrashScheduler.Core;

namespace TrashScheduler.Parser;

/// <summary>Combines everything the city published, plus the overrides, into one schedule.</summary>
public sealed class ScheduleBuilder(StreetCatalog catalog, StreetRules rules, IReadOnlyList<Override> overrides, Action<string> warn)
{
    private sealed record StreetMonth(DateOnly FirstDay, DateOnly LastDay, List<(string Area, StreetEntry Entry)> Entries);

    public ScheduleData Build(IReadOnlyList<SourceMonth> published, DateTimeOffset now)
    {
        if (published.Count == 0)
            throw new ParserException("No schedules found.");

        var streetParser = new StreetListParser(catalog, rules.Numbers, warn);
        var parsed = published
            .Select(m => (Month: m, Entries: streetParser.Parse(m.StreetText, m.Source)))
            .GroupBy(m => (m.Month.Area, m.Month.FirstDay))
            .ToList();

        // The same month from two files, such as Excel and PDF, must say the same
        foreach (var copies in parsed)
        {
            foreach (var other in copies.Skip(1))
                Compare(copies.First().Month, other.Month, copies.First().Entries, other.Entries);
        }

        var months = parsed.Select(g => g.First()).OrderBy(m => m.Month.FirstDay).ToList();
        var areas = months.Select(m => m.Month.Area).Distinct().Order(StringComparer.Ordinal).ToList();
        var coverage = areas.ToDictionary(a => a, a => Coverage(months.Where(m => m.Month.Area == a).Select(m => m.Month)));
        var collections = areas.ToDictionary(
            a => a,
            a => new SortedDictionary<DateOnly, IReadOnlyList<WasteType>>(
                months.Where(m => m.Month.Area == a).SelectMany(m => m.Month.Days).ToDictionary()));
        ApplyOverrides(collections, coverage);

        var streetMonths = months
            .Where(m => m.Month.Area != CityText.MultiFamilyArea)
            .GroupBy(m => m.Month.FirstDay)
            .Select(g => new StreetMonth(g.Key, g.First().Month.LastDay, g.SelectMany(m => m.Entries.Select(e => (m.Month.Area, e))).ToList()))
            .ToList();

        return new ScheduleData
        {
            SchemaVersion = ScheduleData.SupportedSchemaVersion,
            GeneratedAt = now,
            Areas = areas.Select(a => a == CityText.MultiFamilyArea
                ? new Area(a, "Zabudowa wielorodzinna", Housing.Multi)
                : new Area(a, "Rejon " + a, Housing.Single)).ToList(),
            Coverage = coverage,
            Streets = Streets(streetMonths),
            Collections = collections.ToDictionary(c => c.Key, c => (IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>>)c.Value),
        };
    }

    private static void Compare(SourceMonth a, SourceMonth b, IReadOnlyList<StreetEntry> streetsA, IReadOnlyList<StreetEntry> streetsB)
    {
        var differences = a.Days.Keys.Union(b.Days.Keys).Order()
            .Select(d => (Date: d, A: Names(a, d), B: Names(b, d)))
            .Where(d => d.A != d.B)
            .Select(d => $"{d.Date:yyyy-MM-dd}: {d.A} / {d.B}")
            .Concat(streetsA.Select(e => e.Key).Except(streetsB.Select(e => e.Key)).Select(k => $"street only in the first: {k}"))
            .Concat(streetsB.Select(e => e.Key).Except(streetsA.Select(e => e.Key)).Select(k => $"street only in the second: {k}"))
            .ToList();
        if (differences.Count > 0)
        {
            throw new ParserException(
                $"Contradicting schedules for area {a.Area}, {a.FirstDay:yyyy-MM}:\n  first: {a.Source}\n  second: {b.Source}\n  "
                + string.Join("\n  ", differences.Take(15)) + (differences.Count > 15 ? $"\n  and {differences.Count - 15} more" : ""));
        }

        static string Names(SourceMonth month, DateOnly day) =>
            month.Days.TryGetValue(day, out var types) ? PolishText.Names(types) : "nothing";
    }

    private static IReadOnlyList<DateRange> Coverage(IEnumerable<SourceMonth> months)
    {
        var ranges = new List<DateRange>();
        foreach (var month in months)
        {
            if (ranges.Count > 0 && ranges[^1].To.AddDays(1) == month.FirstDay)
                ranges[^1] = ranges[^1] with { To = month.LastDay };
            else
                ranges.Add(new DateRange(month.FirstDay, month.LastDay));
        }

        return ranges;
    }

    private void ApplyOverrides(
        Dictionary<string, SortedDictionary<DateOnly, IReadOnlyList<WasteType>>> collections,
        Dictionary<string, IReadOnlyList<DateRange>> coverage)
    {
        var seen = new HashSet<(string, DateOnly)>();
        foreach (var change in overrides)
        {
            var name = $"overrides.json, area {change.Area}, {change.Date:yyyy-MM-dd}";
            if (!collections.TryGetValue(change.Area, out var days))
                throw new ParserException($"{name}: unknown area.");
            if (!seen.Add((change.Area, change.Date)))
                throw new ParserException($"{name}: listed twice.");
            if (!coverage[change.Area].Any(r => r.Contains(change.Date)))
                throw new ParserException($"{name}: the date is outside the published schedule.");

            var types = change.Types.Distinct().Order().ToList();
            if (types.SequenceEqual(days.GetValueOrDefault(change.Date) ?? []))
                warn($"{name}: changes nothing");
            if (types.Count == 0)
                days.Remove(change.Date);
            else
                days[change.Date] = types;
        }
    }

    private List<Street> Streets(List<StreetMonth> months)
    {
        var published = months.SelectMany(m => m.Entries.Select(e => e.Entry.Street)).Distinct().ToList();
        var result = new List<Street>();
        foreach (var name in catalog.Names.Concat(published.Except(catalog.Names)))
        {
            var periods = new List<(string Key, string Area, StreetEntry Entry, DateOnly From, DateOnly To)>();
            var conflicts = new List<string>();
            foreach (var month in months)
            {
                var entries = month.Entries.Where(e => e.Entry.Street == name).ToList();
                if (entries.Select(e => e.Area).Distinct().Count() > 1 && entries.Any(e => e.Entry.Numbers is null))
                {
                    conflicts.Add(string.Join(" and ", entries.Select(e => e.Area).Distinct()));
                    continue;
                }

                foreach (var (area, entry) in entries)
                {
                    var key = area + " " + entry.Key;
                    var index = periods.FindIndex(p => p.Key == key && p.To.AddDays(1) == month.FirstDay);
                    if (index >= 0)
                        periods[index] = periods[index] with { To = month.LastDay };
                    else
                        periods.Add((key, area, entry, month.FirstDay, month.LastDay));
                }
            }

            if (conflicts.Count > 0)
                warn($"{name} is listed in areas {string.Join("; ", conflicts.Distinct())} without house numbers, skipped");

            result.Add(new Street(name, periods.Select(p => new StreetAssignment
            {
                Area = p.Area,
                ValidFrom = p.From,
                ValidTo = p.To == months[^1].LastDay ? null : p.To,
                Numbers = p.Entry.Numbers,
            }).ToList()));
        }

        return result;
    }
}
