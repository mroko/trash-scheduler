using Android.App;
using Android.Content;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile;

/// <summary>Exact alarms that also fire while the phone sleeps.</summary>
public sealed class AndroidAlarms(Context context) : IAlarms
{
    public const int WidgetNumber = 101;
    private const int TestNumber = 100;

    private readonly AlarmManager _manager = (AlarmManager)context.GetSystemService(Context.AlarmService)!;

    public bool CanBeExact => _manager.CanScheduleExactAlarms();

    public void Set(int number, DateTimeOffset at) => Set(at, Pending(number, AlarmReceiver.ReminderAction, at, PendingIntentFlags.UpdateCurrent)!);

    public void SetTest(DateTimeOffset at) => Set(at, Pending(TestNumber, AlarmReceiver.TestAction, at, PendingIntentFlags.UpdateCurrent)!);

    public void Cancel(int number)
    {
        if (Pending(number, AlarmReceiver.ReminderAction, default, PendingIntentFlags.NoCreate) is not { } existing)
            return;
        _manager.Cancel(existing);
        existing.Cancel();
    }

    private void Set(DateTimeOffset at, PendingIntent intent)
    {
        // A late reminder is better than none
        if (CanBeExact)
            _manager.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, at.ToUnixTimeMilliseconds(), intent);
        else
            _manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, at.ToUnixTimeMilliseconds(), intent);
    }

    private PendingIntent? Pending(int number, string action, DateTimeOffset at, PendingIntentFlags flags)
    {
        var intent = new Intent(context, typeof(AlarmReceiver)).SetAction(action).PutExtra(AlarmReceiver.PlannedExtra, at.ToUnixTimeMilliseconds());
        return PendingIntent.GetBroadcast(context, number, intent, flags | PendingIntentFlags.Immutable);
    }
}
