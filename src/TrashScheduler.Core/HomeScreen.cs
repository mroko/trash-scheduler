namespace TrashScheduler.Core;

public enum Priority { Primary, Secondary, Tertiary }

public sealed record HomeItem(Collection Collection, Priority Priority);

public static class HomeScreen
{
    public const int MaxFurtherItems = 5;

    /// <summary>Items for the main screen in chronological order. The priorities change at 6:00.</summary>
    public static IReadOnlyList<HomeItem> Build(CollectionCalendar calendar, DateTimeOffset now)
    {
        var local = RedaTime.ToLocal(now);
        var today = DateOnly.FromDateTime(local);
        var tomorrow = today.AddDays(1);
        var started = TimeOnly.FromDateTime(local) >= RedaTime.CollectionStart;
        var items = new List<HomeItem>();

        if (calendar.Collections.LastOrDefault(c => c.Date < today) is { } past)
            items.Add(new HomeItem(past, Priority.Tertiary));
        if (calendar.On(today) is { } current)
            items.Add(new HomeItem(current, started ? Priority.Secondary : Priority.Primary));
        if (calendar.On(tomorrow) is { } next)
            items.Add(new HomeItem(next, started ? Priority.Primary : Priority.Secondary));

        items.AddRange(calendar.Collections
            .Where(c => c.Date > tomorrow)
            .Take(MaxFurtherItems)
            .Select((c, index) => new HomeItem(c, started && index == 0 ? Priority.Secondary : Priority.Tertiary)));
        return items;
    }

    /// <summary>When an open screen must be rebuilt: the next 6:00 or midnight.</summary>
    public static DateTimeOffset NextRefresh(DateTimeOffset now)
    {
        var local = RedaTime.ToLocal(now);
        var today = DateOnly.FromDateTime(local);
        return TimeOnly.FromDateTime(local) < RedaTime.CollectionStart
            ? RedaTime.ToInstant(today, RedaTime.CollectionStart)
            : RedaTime.ToInstant(today.AddDays(1), TimeOnly.MinValue);
    }
}
