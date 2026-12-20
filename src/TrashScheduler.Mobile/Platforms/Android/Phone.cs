using Android.Content;
using Android.OS;
using Android.Provider;
using AndroidX.Core.App;
using AndroidUri = Android.Net.Uri;

namespace TrashScheduler.Mobile;

/// <param name="Ok">Null when the app has no way to find out.</param>
public sealed record PhoneCheck(string Title, bool? Ok, string Explanation, Func<Task> Fix);

/// <summary>Phone settings that could stop the reminders.</summary>
public static class Phone
{
    private static Context Context => Android.App.Application.Context;

    private static AndroidUri Package => AndroidUri.Parse("package:" + Context.PackageName)!;

    public static IReadOnlyList<PhoneCheck> Checks()
    {
        var power = (PowerManager)Context.GetSystemService(Context.PowerService)!;
        var checks = new List<PhoneCheck>
        {
            new("Powiadomienia", AppServices.Notifications.RemindersAllowed,
                "Bez zgody telefon nie pokaże przypomnień.", AllowNotifications),
            new("Bateria bez ograniczeń", power.IsIgnoringBatteryOptimizations(Context.PackageName),
                "Telefon nie będzie usypiać aplikacji.",
                () => Open(new Intent(Settings.ActionRequestIgnoreBatteryOptimizations, Package))),
            new("Bez wstrzymywania nieużywanej aplikacji", Context.PackageManager!.IsAutoRevokeWhitelisted,
                "Android wyłącza aplikacje nieotwierane przez kilka miesięcy. W informacjach o aplikacji wyłącz „Zarządzaj aplikacją, gdy nieużywana” (nazwa może się różnić).",
                () => Open(AppDetails())),
        };

        if (!AppServices.Alarms.CanBeExact)
        {
            checks.Add(new PhoneCheck("Dokładne alarmy", false, "Bez zgody przypomnienia mogą się spóźniać.",
                () => Open(new Intent(Settings.ActionRequestScheduleExactAlarm, Package))));
        }

        if (string.Equals(Build.Manufacturer, "samsung", StringComparison.OrdinalIgnoreCase))
        {
            checks.Add(new PhoneCheck("Samsung: aplikacje nigdy nieusypiane", null,
                "W ustawieniach baterii, w limitach użycia w tle, dodaj „Odpady Reda” do aplikacji nigdy nieusypianych. Aplikacja nie może tego sprawdzić.",
                () => Open(new Intent("com.samsung.android.sm.ACTION_OPEN_CHECKABLE_LISTACTIVITY").SetPackage("com.samsung.android.lool").PutExtra("activity_type", 2))));
        }

        return checks;
    }

    private static Intent AppDetails() => new(Settings.ActionApplicationDetailsSettings, Package);

    private static async Task AllowNotifications()
    {
        var status = await Permissions.RequestAsync<Permissions.PostNotifications>();
        var activity = Platform.CurrentActivity;
        if (status == PermissionStatus.Granted && AppServices.Notifications.RemindersAllowed || activity is null)
            return;

        // Android stops asking after a second refusal; then only the settings screen helps
        if (status == PermissionStatus.Granted || !ActivityCompat.ShouldShowRequestPermissionRationale(activity, Android.Manifest.Permission.PostNotifications))
            await Open(new Intent(Settings.ActionAppNotificationSettings).PutExtra(Settings.ExtraAppPackage, Context.PackageName));
    }

    private static Task Open(Intent intent)
    {
        try
        {
            Platform.CurrentActivity?.StartActivity(intent);
        }
        catch (Exception e) when (e is ActivityNotFoundException or Java.Lang.SecurityException)
        {
            Platform.CurrentActivity?.StartActivity(AppDetails());
        }

        return Task.CompletedTask;
    }
}
