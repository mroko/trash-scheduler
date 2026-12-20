using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile;

/// <summary>Shared by the screens and by the background code, which runs without any screen.</summary>
public static class AppServices
{
    private static readonly Uri ScheduleAddress =
        new("https://raw.githubusercontent.com/mroko/trash-scheduler/main/data/published/schedule.json");

    private static readonly Android.Content.Context Context = Android.App.Application.Context;
    private static readonly string Folder = Context.FilesDir!.AbsolutePath;
    private static readonly TimeSpan WebsiteLimit = TimeSpan.FromMinutes(2);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static JsonFile<AppSettings> Settings { get; } = new(Path.Combine(Folder, "settings.json"), AppJsonContext.Default.AppSettings);
    public static JsonFile<AppState> State { get; } = new(Path.Combine(Folder, "state.json"), AppJsonContext.Default.AppState);
    public static ScheduleStore Schedule { get; } = new(Folder, Http, ScheduleAddress, TimeProvider.System);
    public static AndroidAlarms Alarms { get; } = new(Context);
    public static AndroidNotifications Notifications { get; } = new(Context);
    public static ReminderEngine Engine { get; } = new(Settings, State, Schedule, Alarms, Notifications, TimeProvider.System);

    public static WebsiteMonitor Website { get; } = new(
        new(Path.Combine(Folder, "website.json"), AppJsonContext.Default.WebsiteState), new CityWebsite(Http), Notifications, TimeProvider.System);

    /// <summary>Something shown on the screens may have changed. Raised on any thread.</summary>
    public static event Action? Changed;

    public static void Refresh(string trigger)
    {
        Engine.Refresh(trigger);
        ShowChanges();
    }

    public static async Task<DownloadResult> UpdateAsync(string trigger)
    {
        var result = await Schedule.UpdateAsync().ConfigureAwait(false);
        Refresh(trigger);
        return result;
    }

    public static void Save(AppSettings settings)
    {
        Engine.Save(settings);
        ShowChanges();
    }

    public static async Task<SiteSnapshot> ReadWebsiteAsync()
    {
        using var limit = new CancellationTokenSource(WebsiteLimit);
        return await Website.ReadAllAsync(limit.Token).ConfigureAwait(false);
    }

    /// <returns>False after a temporary error.</returns>
    public static async Task<bool> CheckWebsiteAsync()
    {
        using var limit = new CancellationTokenSource(WebsiteLimit);
        var result = await Website.CheckAsync(limit.Token).ConfigureAwait(false);
        Changed?.Invoke();
        return result;
    }

    public static async Task<bool> CheckWebsiteIfDueAsync() => !Website.IsDue() || await CheckWebsiteAsync().ConfigureAwait(false);

    public static void ChangeWebsite(Action<WebsiteMonitor> change)
    {
        change(Website);
        Changed?.Invoke();
    }

    private static void ShowChanges()
    {
        ScheduleWidget.Update();
        Changed?.Invoke();
    }
}
