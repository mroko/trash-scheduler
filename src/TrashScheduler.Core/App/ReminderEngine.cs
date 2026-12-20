namespace TrashScheduler.Core.App;

/// <summary>System alarms. Setting an alarm again with the same number replaces it.</summary>
public interface IAlarms
{
    void Set(int number, DateTimeOffset at);
    void Cancel(int number);
}

public interface INotifications
{
    /// <summary>False when the phone does not allow the app to show notifications.</summary>
    /// <param name="colours">One for each waste type in the text.</param>
    bool ShowReminder(string text, IReadOnlyList<string> colours);

    /// <param name="link">Web page to open instead of the app.</param>
    bool ShowInfo(InfoKind kind, string title, string text, string? link = null);

    void Hide(InfoKind kind);
}

// The order gives the numbers of the notifications, so new values go to the end
public enum InfoKind { DataEnding, AddressUnknown, AppOutdated, WebsiteChanged, WebsiteUnavailable, WebsiteFormat }

/// <summary>
/// The only place that shows reminders and sets alarms. Every event (alarm, restart, new data, changed
/// settings, opening the app) calls <see cref="Refresh"/>, which works out what is right at this moment.
/// A lost alarm is therefore repaired by the next event of any kind.
/// </summary>
public sealed class ReminderEngine(
    JsonFile<AppSettings> settingsFile,
    JsonFile<AppState> stateFile,
    ScheduleStore schedule,
    IAlarms alarms,
    INotifications notifications,
    TimeProvider time)
{
    public const int AlarmCount = 14;

    private readonly Lock _lock = new();

    /// <summary>The schedule for the user's area, or null before setup or the first download.</summary>
    public CollectionCalendar? Calendar() => Calendar(settingsFile.Read());

    /// <summary>The next reminder and the colours it will have, or null when there is none.</summary>
    public (Reminder Reminder, IReadOnlyList<string> Colours)? Next()
    {
        var settings = settingsFile.Read();
        return Calendar(settings) is { } calendar
            && ReminderPlanner.Upcoming(calendar, settings.Reminders, time.GetUtcNow(), 1) is [var next]
                ? (next, Colours(next, settings))
                : null;
    }

    /// <summary>Stores new settings. A changed reminder may be shown again for the same collection.</summary>
    public void Save(AppSettings settings)
    {
        lock (_lock)
        {
            settingsFile.Write(settings);
            stateFile.Write(stateFile.Read() with { LastReminderFor = null, LastDataStatus = null, AddressWarningShown = false });
        }

        Refresh("settings");
    }

    public void Refresh(string trigger)
    {
        lock (_lock)
        {
            var now = time.GetUtcNow();
            var settings = settingsFile.Read();
            if (Calendar(settings) is not { } calendar)
            {
                SetAlarms([]);
                return;
            }

            var before = stateFile.Read();
            var state = ShowDueReminder(before, settings, calendar, now, trigger);
            SetAlarms(ReminderPlanner.Upcoming(calendar, settings.Reminders, now, AlarmCount));
            state = CheckData(state, calendar, now);
            state = CheckAddress(state, settings, now);
            state = CheckAppVersion(state);
            if (state != before)
                stateFile.Write(state);
        }
    }

    private CollectionCalendar? Calendar(AppSettings settings)
    {
        if (settings.Area is null || schedule.Load() is not { } data)
            return null;
        return new CollectionCalendar(settings.UseTestData ? TestSchedule.Create(data, Today(time.GetUtcNow())) : data, settings.Area);
    }

    private AppState ShowDueReminder(AppState state, AppSettings settings, CollectionCalendar calendar, DateTimeOffset now, string trigger)
    {
        if (ReminderPlanner.Due(calendar, settings.Reminders, now) is not { } due || state.LastReminderFor == due.Collection.Date)
            return state;
        if (!notifications.ShowReminder(PolishText.Notification(due.Collection, Today(now)), Colours(due, settings)))
            return state;

        var entry = new ReminderLogEntry(due.Collection.Date, due.FireAt, now, trigger);
        return state with { LastReminderFor = due.Collection.Date, Log = state.Log.Prepend(entry).Take(AppState.LogLength).ToList() };
    }

    private void SetAlarms(IReadOnlyList<Reminder> reminders)
    {
        for (var i = 0; i < AlarmCount; i++)
        {
            if (i < reminders.Count)
                alarms.Set(i, reminders[i].FireAt);
            else
                alarms.Cancel(i);
        }
    }

    private AppState CheckData(AppState state, CollectionCalendar calendar, DateTimeOffset now)
    {
        var status = DataStatus.Check(calendar, Today(now));
        if (status == state.LastDataStatus)
            return state;
        if (status.Level != DataLevel.Ok && !notifications.ShowInfo(InfoKind.DataEnding, "Kończy się harmonogram", PolishText.DataWarning(status, Today(now))))
            return state;
        return state with { LastDataStatus = status };
    }

    private AppState CheckAddress(AppState state, AppSettings settings, DateTimeOffset now)
    {
        if (settings.Area is not { Street: { } street } area || schedule.Load() is not { } data)
            return state;

        if (AddressLookup.FindArea(data, street, area.Number, Today(now)) is { } found)
        {
            // Remember the area in case the address disappears from a later schedule
            if (found != area.AreaId)
                settingsFile.Write(settings with { Area = area with { AreaId = found } });
            return state with { AddressWarningShown = false };
        }

        if (state.AddressWarningShown)
            return state;
        var text = $"Nie można ustalić rejonu dla adresu {street} {area.Number}. Używany jest ostatni znany rejon. Sprawdź ustawienia.";
        return state with { AddressWarningShown = notifications.ShowInfo(InfoKind.AddressUnknown, "Sprawdź swój rejon", text) };
    }

    private AppState CheckAppVersion(AppState state)
    {
        if (!schedule.State.Read().NeedsAppUpdate)
            return state with { UpdateWarningShown = false };
        if (state.UpdateWarningShown)
            return state;
        const string text = "Nowy harmonogram wymaga nowszej wersji aplikacji. Do tego czasu używane są ostatnie dane.";
        return state with { UpdateWarningShown = notifications.ShowInfo(InfoKind.AppOutdated, "Zaktualizuj aplikację", text) };
    }

    private static IReadOnlyList<string> Colours(Reminder reminder, AppSettings settings) =>
        reminder.Collection.Types.Select(t => WasteColours.Of(settings.Colours, t)).ToList();

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(RedaTime.ToLocal(now));
}
