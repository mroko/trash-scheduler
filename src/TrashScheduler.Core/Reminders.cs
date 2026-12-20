namespace TrashScheduler.Core;

public enum ReminderDay { DayBefore, SameDay }

public sealed record ReminderSettings(bool Enabled, ReminderDay Day, TimeOnly Time, IReadOnlySet<WasteType> Types)
{
    public static ReminderSettings Default { get; } =
        new(true, ReminderDay.DayBefore, new TimeOnly(19, 0), Enum.GetValues<WasteType>().ToHashSet());

    /// <summary>Day before: 06:00-23:59. Same day: 00:00-05:59.</summary>
    public static bool IsTimeAllowed(ReminderDay day, TimeOnly time) =>
        day == ReminderDay.DayBefore ? time >= RedaTime.CollectionStart : time < RedaTime.CollectionStart;
}

public sealed record Reminder(DateTimeOffset FireAt, Collection Collection);

public static class ReminderPlanner
{
    /// <summary>The next reminders after <paramref name="now"/>, earliest first.</summary>
    public static IReadOnlyList<Reminder> Upcoming(CollectionCalendar calendar, ReminderSettings settings, DateTimeOffset now, int count) =>
        All(calendar, settings, now).Where(r => r.FireAt > now).Take(count).ToList();

    /// <summary>
    /// The reminder whose time has come and whose collection has not started yet, or null. Used when an alarm
    /// fires and after a restart. The allowed reminder times guarantee there is never more than one.
    /// </summary>
    public static Reminder? Due(CollectionCalendar calendar, ReminderSettings settings, DateTimeOffset now) =>
        All(calendar, settings, now).FirstOrDefault(r =>
            r.FireAt <= now && now < RedaTime.ToInstant(r.Collection.Date, RedaTime.CollectionStart));

    private static IEnumerable<Reminder> All(CollectionCalendar calendar, ReminderSettings settings, DateTimeOffset now)
    {
        if (!settings.Enabled)
            yield break;
        if (!ReminderSettings.IsTimeAllowed(settings.Day, settings.Time))
            throw new ArgumentException($"{settings.Time} is not allowed for {settings.Day}.", nameof(settings));

        var today = DateOnly.FromDateTime(RedaTime.ToLocal(now));
        foreach (var collection in calendar.Collections.Where(c => c.Date >= today))
        {
            var types = collection.Types.Where(settings.Types.Contains).ToList();
            if (types.Count == 0)
                continue;

            var fireDate = settings.Day == ReminderDay.DayBefore ? collection.Date.AddDays(-1) : collection.Date;
            yield return new Reminder(RedaTime.ToInstant(fireDate, settings.Time), collection with { Types = types });
        }
    }
}
