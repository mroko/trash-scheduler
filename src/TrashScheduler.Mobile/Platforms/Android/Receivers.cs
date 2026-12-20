using Android.App;
using Android.Content;

namespace TrashScheduler.Mobile;

// The Java names are fixed, because Android remembers them between versions of the app.

[BroadcastReceiver(Name = "pl.trashscheduler.mobile.AlarmReceiver", Exported = false)]
public sealed class AlarmReceiver : BroadcastReceiver
{
    public const string ReminderAction = "pl.trashscheduler.mobile.REMINDER";
    public const string TestAction = "pl.trashscheduler.mobile.TEST";
    public const string PlannedExtra = "planned";

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.Action != TestAction)
        {
            AppServices.Refresh("alarm");
            return;
        }

        var planned = DateTimeOffset.FromUnixTimeMilliseconds(intent.GetLongExtra(PlannedExtra, 0)).ToLocalTime();
        AppServices.Notifications.ShowTest($"Zaplanowane na {planned:HH:mm:ss}, pokazane o {DateTimeOffset.Now:HH:mm:ss}.", AppServices.Engine.Next()?.Colours ?? []);
    }
}

/// <summary>The button under the notification about a change of the city's website.</summary>
[BroadcastReceiver(Name = "pl.trashscheduler.mobile.ReviewedReceiver", Exported = false)]
public sealed class ReviewedReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => AppServices.ChangeWebsite(w => w.MarkReviewed());
}

/// <summary>Android forgets alarms after these events, or they would fire at the wrong time.</summary>
[BroadcastReceiver(Name = "pl.trashscheduler.mobile.SystemReceiver", Exported = false)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced, Intent.ActionTimeChanged, Intent.ActionTimezoneChanged])]
public sealed class SystemReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) =>
        AppServices.Refresh(intent?.Action?.Split('.')[^1] ?? "system");
}
