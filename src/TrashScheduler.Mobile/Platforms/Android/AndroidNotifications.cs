using Android.App;
using Android.Content;
using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile;

public sealed class AndroidNotifications : INotifications
{
    // Android keeps the user's choices per channel id, so the ids must not change
    private const string Reminders = "reminders";
    private const string Info = "info";
    private const int ReminderId = 1;
    private const int TestId = 2;
    private const int FirstInfoId = 10;

    private readonly Context _context;
    private readonly NotificationManager _manager;

    public AndroidNotifications(Context context)
    {
        _context = context;
        _manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        _manager.CreateNotificationChannel(new NotificationChannel(Reminders, "Przypomnienia o odbiorze", NotificationImportance.High));
        _manager.CreateNotificationChannel(new NotificationChannel(Info, "Informacje o harmonogramie", NotificationImportance.Default));
    }

    public bool RemindersAllowed => Allowed(Reminders);

    public bool ShowReminder(Collection collection, string text) => Show(ReminderId, Reminders, "Odbiór odpadów", text);

    public bool ShowInfo(InfoKind kind, string title, string text) => Show(FirstInfoId + (int)kind, Info, title, text);

    public void ShowTest(string text) => Show(TestId, Reminders, "Testowe przypomnienie", text);

    private bool Show(int id, string channel, string title, string text)
    {
        if (!Allowed(channel))
            return false;

        var open = PendingIntent.GetActivity(_context, 0, new Intent(_context, typeof(MainActivity)), PendingIntentFlags.Immutable);
        _manager.Notify(id, new Notification.Builder(_context, channel)
            .SetSmallIcon(Resource.Drawable.ic_bin)
            .SetContentTitle(title)
            .SetContentText(text)
            .SetStyle(new Notification.BigTextStyle().BigText(text))
            .SetCategory(Notification.CategoryReminder)
            .SetContentIntent(open)
            .SetAutoCancel(true)
            .Build());
        return true;
    }

    private bool Allowed(string channel) =>
        _manager.AreNotificationsEnabled() && _manager.GetNotificationChannel(channel)?.Importance != NotificationImportance.None;
}
