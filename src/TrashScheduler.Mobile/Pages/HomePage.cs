using TrashScheduler.Core;

namespace TrashScheduler.Mobile.Pages;

/// <summary>A plain list for now; phase 4 replaces it with cards and a calendar.</summary>
public sealed class HomePage() : LivePage("Odbiory")
{
    protected override void Show()
    {
        Body.Clear();
        var settings = AppServices.Settings.Read();
        if (settings.Area is null)
        {
            Body.Add(Text("Najpierw wybierz swój rejon.", 18));
            Body.Add(Button("Ustawienia", () => Shell.Current.GoToAsync("//setup")));
            return;
        }

        if (AppServices.Engine.Calendar() is not { } calendar)
        {
            Body.Add(Text("Harmonogram nie został jeszcze pobrany.", 18));
            Body.Add(Button("Pobierz teraz", () => AppServices.UpdateAsync("button")));
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(RedaTime.ToLocal(now));
        if (settings.UseTestData)
            Body.Add(Text("UWAGA: włączone dane testowe, to nie są prawdziwe terminy.", bold: true));
        if (DataStatus.Check(calendar, today) is { Level: not DataLevel.Ok } status)
            Body.Add(Text(PolishText.DataWarning(status, today), bold: true));
        if (Phone.Checks().Any(c => c.Ok == false))
            Body.Add(Button("Przypomnienia mogą nie działać. Sprawdź telefon", () => Shell.Current.GoToAsync("//phone")));

        foreach (var item in HomeScreen.Build(calendar, now))
        {
            var size = item.Priority switch { Priority.Primary => 22, Priority.Secondary => 17, _ => 13 };
            Body.Add(Text(PolishText.HomeLine(item.Collection, today), size, item.Priority == Priority.Primary));
        }
    }
}
