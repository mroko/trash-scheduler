using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile.Pages;

/// <summary>The optional daily check of the city's website.</summary>
public sealed class WebsitePage() : LivePage("Strona miasta")
{
    private const int MaxPosts = 5;

    /// <summary>What was found when turning the check on, until the user confirms it.</summary>
    private SiteSnapshot? _found;

    private string? _error;

    protected override void Show()
    {
        Body.Clear();
        var state = AppServices.Website.State;
        if (_found is not null)
            ShowConfirmation(_found);
        else if (state.IsOn)
            ShowState(state);
        else
            ShowOff();
    }

    private void ShowOff()
    {
        Body.Add(Text("Aplikacja może raz dziennie sprawdzać, czy miasto zmieniło harmonogram na swojej stronie."));
        Body.Add(Text("To pomoc dla osoby, która wprowadza zmiany do danych aplikacji. Przypomnienia działają też bez tego."));
        if (_error is not null)
            Body.Add(Text($"Nie udało się odczytać strony: {_error}", bold: true));
        Body.Add(Button("Włącz sprawdzanie", Read));
    }

    private async Task Read()
    {
        try
        {
            _error = null;
            _found = await AppServices.ReadWebsiteAsync();
        }
        catch (Exception e) when (e is UnexpectedSiteException or HttpRequestException or IOException or OperationCanceledException)
        {
            _error = e.Message;
        }

        Show();
    }

    private void ShowConfirmation(SiteSnapshot found)
    {
        Body.Add(Text("Czy dane w aplikacji są aktualne?", 20, bold: true));
        if (AppServices.Schedule.Load() is { } data)
        {
            var last = data.Coverage.Values.SelectMany(r => r).Max(r => r.To);
            Body.Add(Text($"Dane w aplikacji: wersja z {RedaTime.ToLocal(data.GeneratedAt):dd.MM.yyyy}, terminy do {last:dd.MM.yyyy}."));
        }

        Body.Add(Text("Porównaj je z ostatnimi wpisami o harmonogramie. Później aplikacja powiadomi tylko o nowych zmianach."));
        foreach (var post in found.Posts.Values.OrderByDescending(p => p.Modified).Take(MaxPosts))
            Body.Add(Link($"{post.Title} (zmiana: {RedaTime.ToLocal(post.Modified):dd.MM.yyyy})", post.Link));

        Body.Add(Button("Tak, włącz sprawdzanie", () =>
        {
            _found = null;
            return Change(w => w.TurnOn(found));
        }));
        Body.Add(Button("Anuluj", () =>
        {
            _found = null;
            Show();
            return Task.CompletedTask;
        }));
    }

    private void ShowState(WebsiteState state)
    {
        var changes = WebsiteMonitor.Changes(state);
        Body.Add(Text(changes.Count == 0 ? "Bez zmian" : "Wykryte zmiany", 20, bold: true));
        foreach (var change in changes)
            Body.Add(Link(change.Text, change.Link));
        if (changes.Count > 0)
        {
            Body.Add(Text("Jeśli zmienił się harmonogram, zaktualizuj dane aplikacji. Potem potwierdź, że zmiany są sprawdzone."));
            Body.Add(Button("Sprawdzone", () => Change(w => w.MarkReviewed())));
        }

        Body.Add(Text($"Ostatnie udane sprawdzenie: {Time(state.LastSuccess)}"));
        Body.Add(Text($"Obserwowane: wpisy {state.Seen.Posts.Count}, pliki {state.Seen.Files.Values.Count(f => f.Content is not (SiteFile.Page or SiteFile.Missing))}"));
        if (state.LastError is not null)
            Body.Add(Text($"Ostatnia próba nieudana: {state.LastError}", bold: true));
        Body.Add(Button("Sprawdź teraz", () => AppServices.CheckWebsiteAsync()));
        Body.Add(Button("Wyłącz sprawdzanie", () => Change(w => w.TurnOff())));
    }

    private static Task Change(Action<WebsiteMonitor> change)
    {
        AppServices.ChangeWebsite(change);
        return Task.CompletedTask;
    }

    private static Label Link(string text, string address)
    {
        var label = Text(text);
        label.TextDecorations = TextDecorations.Underline;
        label.Padding = new Thickness(0, 8);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Launcher.OpenAsync(address);
        label.GestureRecognizers.Add(tap);
        return label;
    }
}
