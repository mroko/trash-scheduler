using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile.Pages;

/// <summary>Phone settings needed for reliable reminders, and proof that the reminders work.</summary>
public sealed class PhonePage() : LivePage("Telefon")
{
    protected override void Show()
    {
        Body.Clear();
        Body.Add(Text("Ustawienia telefonu", 20, bold: true));
        foreach (var check in Phone.Checks())
        {
            var mark = check.Ok switch { true => "✔", false => "✘", null => "?" };
            Body.Add(Text($"{mark} {check.Title}", 17, bold: true));
            if (check.Ok == true)
                continue;
            Body.Add(Text(check.Explanation));
            Body.Add(Button("Otwórz ustawienie", async () =>
            {
                await check.Fix();
                Show();
            }));
        }

        ShowDiagnostics();
    }

    private void ShowDiagnostics()
    {
        var settings = AppServices.Settings.Read();
        var download = AppServices.Schedule.State.Read();
        var log = AppServices.State.Read().Log;

        Body.Add(Text("Diagnostyka", 20, bold: true));
        Body.Add(Text("Następne przypomnienie: " + NextReminder(settings)));
        Body.Add(Text($"Harmonogram pobrany: {Time(download.LastSuccess)}"));
        if (download.LastError is not null)
            Body.Add(Text($"Ostatnia próba {Time(download.LastAttempt)} nieudana: {download.LastError}"));
        Body.Add(Button("Pobierz teraz", () => AppServices.UpdateAsync("button")));
        Body.Add(Button("Testowe przypomnienie za minutę", TestReminder));

        var test = new Switch { IsToggled = settings.UseTestData };
        test.Toggled += (_, e) => Task.Run(() => AppServices.Save(AppServices.Settings.Read() with { UseTestData = e.Value }));
        Body.Add(new HorizontalStackLayout { Spacing = 10, Children = { test, Text("Dane testowe: odbiór codziennie") } });

        Body.Add(Text("Pokazane przypomnienia", 17, bold: true));
        if (log.Count == 0)
            Body.Add(Text("Jeszcze żadnego."));
        foreach (var entry in log)
            Body.Add(Text($"{Time(entry.Shown)}, opóźnienie {Delay(entry)} ({entry.Trigger})", 13));
        Body.Add(Text($"Wersja {AppInfo.VersionString}", 13));
    }

    private static string NextReminder(AppSettings settings) =>
        AppServices.Engine.Calendar() is { } calendar
        && ReminderPlanner.Upcoming(calendar, settings.Reminders, DateTimeOffset.UtcNow, 1) is [var next]
            ? $"{Time(next.FireAt)}, {PolishText.Names(next.Collection.Types)}"
            : "brak";

    private async Task TestReminder()
    {
        AppServices.Alarms.SetTest(DateTimeOffset.UtcNow.AddMinutes(1));
        await DisplayAlertAsync("Test", "Zgaś ekran i poczekaj minutę na powiadomienie.", "OK");
    }

    private static string Time(DateTimeOffset? time) => time is { } t ? $"{RedaTime.ToLocal(t):dd.MM.yyyy HH:mm:ss}" : "nigdy";

    private static string Delay(ReminderLogEntry entry)
    {
        var delay = entry.Shown - entry.Planned;
        return delay < TimeSpan.FromMinutes(1) ? $"{delay.TotalSeconds:0} s" : $"{(int)delay.TotalHours} h {delay.Minutes} min";
    }
}
