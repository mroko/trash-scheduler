using System.Text.Json.Serialization;

namespace TrashScheduler.Core.App;

/// <summary>The schedule posts by their number, and the files they link to by the address in the post.</summary>
public sealed record SiteSnapshot
{
    public IReadOnlyDictionary<int, SitePost> Posts { get; set; } = new Dictionary<int, SitePost>();
    public IReadOnlyDictionary<string, SiteFile> Files { get; set; } = new Dictionary<string, SiteFile>();
}

public sealed record WebsiteState
{
    /// <summary>What the user has confirmed. Null when the check is off.</summary>
    public SiteSnapshot? Reviewed { get; set; }

    /// <summary>What the last successful check found.</summary>
    public SiteSnapshot Seen { get; set; } = new();

    /// <summary>The changes the user was last notified about.</summary>
    public string? ShownChanges { get; set; }

    public DateTimeOffset? LastSuccess { get; set; }
    public string? LastError { get; set; }

    /// <summary>Days with a failed check since the last success.</summary>
    public int FailedDays { get; set; }

    public DateOnly? LastFailedDay { get; set; }
    public bool FailureShown { get; set; }

    [JsonIgnore]
    public bool IsOn => Reviewed is not null;
}

/// <param name="Version">Differs when the same post or file changes again.</param>
public sealed record SiteChange(string Text, string Link, string Version);

/// <summary>
/// Looks for changes of the city's schedule posts and files. A change is reported until the user marks it as
/// reviewed, but the notification appears only once.
/// </summary>
public sealed class WebsiteMonitor(JsonFile<WebsiteState> file, CityWebsite site, INotifications notifications, TimeProvider time)
{
    public const int FailedDaysBeforeWarning = 3;
    private const int MaxFiles = 10;

    private readonly Lock _lock = new();

    public WebsiteState State => file.Read();

    public static IReadOnlyList<SiteChange> Changes(WebsiteState state)
    {
        if (state.Reviewed is not { } reviewed)
            return [];

        var posts = state.Seen.Posts.Values
            .Where(p => reviewed.Posts.GetValueOrDefault(p.Id)?.Fingerprint != p.Fingerprint)
            .OrderByDescending(p => p.Modified)
            .Select(p => new SiteChange($"{(reviewed.Posts.ContainsKey(p.Id) ? "Zmieniony" : "Nowy")} wpis: „{p.Title}”", p.Link, p.Fingerprint));
        // A file that was not reviewed yet belongs to a new or changed post, which is already on the list
        var files = state.Seen.Files
            .Where(f => reviewed.Files.TryGetValue(f.Key, out var old) && old.Content != f.Value.Content)
            .Select(f => new SiteChange(
                $"{(f.Value.Content == SiteFile.Missing ? "Brak pliku" : "Zmieniony plik")}: {Uri.UnescapeDataString(new Uri(f.Value.Address).Segments[^1])}", f.Key, f.Value.Content));
        return posts.Concat(files).ToList();
    }

    /// <summary>Reads the whole category, so that old posts do not look new when the city edits them later.</summary>
    public Task<SiteSnapshot> ReadAllAsync(CancellationToken cancellation = default) => ReadAsync(new SiteSnapshot(), null, cancellation);

    /// <param name="confirmed">What the user has compared with the schedule in the app.</param>
    public void TurnOn(SiteSnapshot confirmed)
    {
        lock (_lock)
            file.Write(new WebsiteState { Reviewed = confirmed, Seen = confirmed, LastSuccess = time.GetUtcNow() });
    }

    public void TurnOff()
    {
        lock (_lock)
            file.Write(new WebsiteState());
        HideAll();
    }

    /// <summary>The user has seen all reported changes.</summary>
    public void MarkReviewed()
    {
        lock (_lock)
        {
            var state = file.Read();
            if (state.IsOn)
                file.Write(state with { Reviewed = state.Seen, ShownChanges = null });
        }

        notifications.Hide(InfoKind.WebsiteChanged);
    }

    /// <summary>True when the check is on and has not succeeded today.</summary>
    public bool IsDue()
    {
        var state = file.Read();
        return state.IsOn && !(state.LastSuccess is { } last && Day(last) == Day(time.GetUtcNow()));
    }

    /// <returns>False after a temporary error, when it makes sense to try again soon.</returns>
    public async Task<bool> CheckAsync(CancellationToken cancellation = default)
    {
        var before = file.Read();
        if (!before.IsOn)
            return true;

        try
        {
            // One day more, in case the clocks of the phone and the server differ
            var seen = await ReadAsync(before.Seen, before.LastSuccess?.AddDays(-1), cancellation).ConfigureAwait(false);
            Update(state => Report(state with { Seen = seen, LastSuccess = time.GetUtcNow(), LastError = null, FailedDays = 0, LastFailedDay = null, FailureShown = false }));
            notifications.Hide(InfoKind.WebsiteUnavailable);
            notifications.Hide(InfoKind.WebsiteFormat);
            return true;
        }
        catch (UnexpectedSiteException e)
        {
            Update(state => Failed(state, e, isFormat: true));
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException)
        {
            Update(state => Failed(state, e, isFormat: false));
            return false;
        }
    }

    private async Task<SiteSnapshot> ReadAsync(SiteSnapshot known, DateTimeOffset? since, CancellationToken cancellation)
    {
        var posts = new Dictionary<int, SitePost>(known.Posts);
        foreach (var post in await site.PostsAsync(since, cancellation).ConfigureAwait(false))
        {
            // A known post stays, also when it no longer mentions the schedule: that is a change too
            if (post.IsSchedule || posts.ContainsKey(post.Id))
                posts[post.Id] = post;
        }

        var files = new Dictionary<string, SiteFile>();
        foreach (var url in posts.Values.OrderByDescending(p => p.Id).SelectMany(p => p.Files).Distinct().Take(MaxFiles))
            files[url] = await site.FileAsync(url, known.Files.GetValueOrDefault(url), cancellation).ConfigureAwait(false);
        return new SiteSnapshot { Posts = posts, Files = files };
    }

    /// <summary>Does nothing if the check was turned off in the meantime.</summary>
    private void Update(Func<WebsiteState, WebsiteState> change)
    {
        lock (_lock)
        {
            var state = file.Read();
            if (state.IsOn)
                file.Write(change(state));
        }
    }

    private WebsiteState Report(WebsiteState state)
    {
        var changes = Changes(state);
        if (changes.Count == 0)
        {
            notifications.Hide(InfoKind.WebsiteChanged);
            return state with { ShownChanges = null };
        }

        var key = string.Join(' ', changes.Select(c => c.Version));
        if (key == state.ShownChanges)
            return state;
        var shown = notifications.ShowInfo(InfoKind.WebsiteChanged, "Zmiana na stronie miasta", string.Join("\n", changes.Select(c => c.Text)), changes[0].Link);
        return shown ? state with { ShownChanges = key } : state;
    }

    private WebsiteState Failed(WebsiteState state, Exception error, bool isFormat)
    {
        var today = Day(time.GetUtcNow());
        if (state.LastFailedDay != today)
            state = state with { FailedDays = state.FailedDays + 1, LastFailedDay = today };
        state = state with { LastError = error.Message };
        if (state.FailureShown)
            return state;

        if (isFormat)
        {
            const string text = "Strona wygląda inaczej niż dotąd i aplikacja nie umie jej odczytać. Prawdopodobnie potrzebna jest nowa wersja aplikacji. Przypomnienia działają dalej.";
            return state with { FailureShown = notifications.ShowInfo(InfoKind.WebsiteFormat, "Nie można sprawdzić strony miasta", text) };
        }

        if (state.FailedDays < FailedDaysBeforeWarning)
            return state;
        var days = $"Strona nie odpowiada od {state.FailedDays} dni. Przypomnienia działają dalej.";
        return state with { FailureShown = notifications.ShowInfo(InfoKind.WebsiteUnavailable, "Nie można sprawdzić strony miasta", days) };
    }

    private void HideAll()
    {
        foreach (var kind in new[] { InfoKind.WebsiteChanged, InfoKind.WebsiteUnavailable, InfoKind.WebsiteFormat })
            notifications.Hide(kind);
    }

    private static DateOnly Day(DateTimeOffset instant) => DateOnly.FromDateTime(RedaTime.ToLocal(instant));
}
