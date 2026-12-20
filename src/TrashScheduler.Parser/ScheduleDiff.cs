using TrashScheduler.Core;

namespace TrashScheduler.Parser;

public static class ScheduleDiff
{
    public static bool SameContent(ScheduleData a, ScheduleData b) =>
        ScheduleJson.Write(a with { GeneratedAt = default }) == ScheduleJson.Write(b with { GeneratedAt = default });

    /// <summary>What changes for the users of the published file, in readable lines.</summary>
    public static IReadOnlyList<string> Describe(ScheduleData? old, ScheduleData current)
    {
        var lines = new List<string>();
        foreach (var area in current.Areas)
        {
            var before = old?.Collections.GetValueOrDefault(area.Id);
            var after = current.Collections.GetValueOrDefault(area.Id);
            var dates = (before?.Keys ?? []).Union(after?.Keys ?? []).Order()
                .Select(d => (Date: d, Before: Names(before, d), After: Names(after, d)))
                .Where(d => d.Before != d.After)
                .ToList();
            if (dates.Count == 0)
                continue;

            lines.Add($"{area.Name}: {dates.Count} days change");
            if (dates.Count <= 20)
                lines.AddRange(dates.Select(d => $"  {d.Date:yyyy-MM-dd}: {d.Before} -> {d.After}"));
        }

        lines.AddRange((old?.Areas ?? []).Where(a => current.Areas.All(c => c.Id != a.Id)).Select(a => $"{a.Name}: REMOVED"));

        var streetsBefore = Streets(old);
        var streetsAfter = Streets(current);
        var changed = streetsAfter.Where(s => streetsBefore.GetValueOrDefault(s.Key) != s.Value).Select(s => s.Key)
            .Concat(streetsBefore.Keys.Except(streetsAfter.Keys))
            .ToList();
        if (changed.Count > 0)
            lines.Add($"Streets: {changed.Count} change{(changed.Count <= 20 ? ": " + string.Join(", ", changed) : "")}");
        return lines;

        static string Names(IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>>? days, DateOnly date) =>
            days is not null && days.TryGetValue(date, out var types) ? PolishText.Names(types) : "nothing";

        static Dictionary<string, string> Streets(ScheduleData? data) => (data?.Streets ?? []).ToDictionary(
            s => s.Name,
            s => string.Join("; ", s.Assignments.Select(a => $"{a.ValidFrom:O}-{a.ValidTo:O} {a.Area} {new StreetEntry("", a.Numbers).Key}")));
    }
}
