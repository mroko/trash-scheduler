using TrashScheduler.Core.App;

namespace TrashScheduler.Core.Tests;

internal sealed class FakePhone : IAlarms, INotifications
{
    public Dictionary<int, DateTimeOffset> Alarms { get; } = [];
    public List<string> Shown { get; } = [];
    public List<string> Info { get; } = [];

    /// <summary>Information still on the screen, with its link.</summary>
    public Dictionary<InfoKind, string?> Visible { get; } = [];

    public bool Blocked { get; set; }

    public void Set(int number, DateTimeOffset at) => Alarms[number] = at;
    public void Cancel(int number) => Alarms.Remove(number);
    public IReadOnlyList<string> Colours { get; private set; } = [];

    public bool ShowReminder(string text, IReadOnlyList<string> colours)
    {
        Colours = colours;
        return Add(Shown, text);
    }

    public bool ShowInfo(InfoKind kind, string title, string text, string? link = null)
    {
        if (!Blocked)
            Visible[kind] = link;
        return Add(Info, text);
    }

    public void Hide(InfoKind kind) => Visible.Remove(kind);

    private bool Add(List<string> list, string text)
    {
        if (!Blocked)
            list.Add(text);
        return !Blocked;
    }
}

internal sealed class Clock : TimeProvider
{
    public DateTimeOffset Now { get; set; }
    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}
