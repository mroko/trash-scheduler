using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile.Pages;

/// <summary>Warnings, collection cards and the calendar.</summary>
public sealed class HomePage : LivePage
{
    private readonly IDispatcherTimer _timer;
    private bool _setupOffered;

    private DateOnly _today;

    /// <summary>The month chosen with the arrows; null means the current one.</summary>
    private DateOnly? _month;

    public HomePage() : base("Odbiory")
    {
        var gear = new ToolbarItem { Text = "Ustawienia" };
        gear.SetAppTheme<ImageSource>(MenuItem.IconImageSourceProperty, "gear.png", "gear_light.png");
        gear.Clicked += (_, _) => Open("setup");
        ToolbarItems.Add(gear);
        _timer = Dispatcher.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Show();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_setupOffered || AppServices.Settings.Read().Area is not null)
            return;
        _setupOffered = true;
        Dispatcher.Dispatch(() => Open("setup"));
    }

    protected override void OnDisappearing()
    {
        _timer.Stop();
        base.OnDisappearing();
    }

    protected override void Show()
    {
        var now = DateTimeOffset.UtcNow;
        RefreshOnTime(now);

        Body.Clear();
        var settings = AppServices.Settings.Read();
        if (settings.Area is null)
        {
            Body.Add(Text("Najpierw wybierz swój rejon.", 18));
            Body.Add(Button("Ustawienia", () => Shell.Current.GoToAsync("setup")));
            return;
        }

        if (AppServices.Engine.Calendar() is not { } calendar)
        {
            Body.Add(Text("Harmonogram nie został jeszcze pobrany.", 18));
            Body.Add(Button("Pobierz teraz", () => AppServices.UpdateAsync("button")));
            return;
        }

        var today = DateOnly.FromDateTime(RedaTime.ToLocal(now));
        if (today != _today)
            (_today, _month) = (today, null);
        if (settings.UseTestData)
            Body.Add(Banner("UWAGA: włączone dane testowe, to nie są prawdziwe terminy."));
        if (DataStatus.Check(calendar, today) is { Level: not DataLevel.Ok } status)
            Body.Add(Banner(PolishText.DataWarning(status, today)));
        if (WebsiteMonitor.Changes(AppServices.Website.State).Count > 0)
            Body.Add(Banner("Zmiana na stronie miasta. Dotknij, aby zobaczyć.", "website"));
        if (Phone.Checks().Any(c => !c.Ok))
            Body.Add(Banner("Przypomnienia mogą nie działać. Dotknij, aby sprawdzić ustawienia telefonu.", "phone"));

        foreach (var item in HomeScreen.Build(calendar, now))
            Body.Add(Card(item, today, settings.Colours));

        var month = new ContentView { Margin = new Thickness(0, 12, 0, 0) };
        ShowMonth();
        Body.Add(month);

        void ShowMonth() => month.Content = new CalendarView(
            MonthCalendar.Build(calendar, _month ?? today, today), settings.Colours, calendar.Collections.SelectMany(c => c.Types).ToHashSet(), chosen =>
            {
                _month = chosen == MonthCalendar.FirstDay(today) ? null : chosen;
                ShowMonth();
            });
    }

    /// <summary>The timer stands still while the phone sleeps, but waking the app up refreshes the page anyway.</summary>
    private void RefreshOnTime(DateTimeOffset now)
    {
        _timer.Stop();
        // A moment later, so that a slightly early timer does not show the old state again
        _timer.Interval = HomeScreen.NextRefresh(now) - now + TimeSpan.FromMilliseconds(200);
        _timer.Start();
    }

    private static Border Card(HomeItem item, DateOnly today, IReadOnlyDictionary<WasteType, string> colours)
    {
        var (dayText, nameText, padding, outline) = item.Priority switch
        {
            Priority.Primary => (26, 22, 16, 2),
            Priority.Secondary => (17, 16, 12, 1),
            _ => (13, 13, 4, 0),
        };
        var collection = item.Collection;
        var bold = item.Priority != Priority.Tertiary;

        var heading = new Label { FormattedText = new FormattedString() };
        heading.FormattedText.Spans.Add(new Span
        {
            Text = PolishText.RelativeDay(collection.Date, today), FontSize = dayText, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
        });
        heading.FormattedText.Spans.Add(new Span { Text = "   " + PolishText.LongDate(collection.Date), FontSize = Math.Min(dayText, 15) });

        // The most important card has one full-width row per type, the others fit the names next to each other
        Layout names = item.Priority == Priority.Primary
            ? new VerticalStackLayout { Spacing = 6 }
            : new FlexLayout { Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Start };
        foreach (var type in collection.Types)
            names.Add(Chip(type, WasteColours.Of(colours, type), nameText, item.Priority));

        var card = new Border
        {
            Padding = padding, StrokeThickness = outline, StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Opacity = collection.Date < today ? 0.8 : 1,
            Content = new VerticalStackLayout { Spacing = item.Priority == Priority.Primary ? 10 : 4, Children = { heading, names } },
        };
        SemanticProperties.SetDescription(card, PolishText.HomeLine(collection, today));
        return card;
    }

    private static Border Chip(WasteType type, string colour, double size, Priority priority)
    {
        var primary = priority == Priority.Primary;
        return new Border
        {
            BackgroundColor = Color.FromArgb(colour), Stroke = Colors.Gray, StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = primary ? 10 : 7 },
            Padding = primary ? new Thickness(14, 12) : new Thickness(size * 0.6, size * 0.25),
            Margin = primary ? Thickness.Zero : new Thickness(0, 2, 6, 2),
            Content = new Label
            {
                Text = PolishText.Name(type), FontSize = size, TextColor = Color.FromArgb(WasteColours.TextOn(colour)),
                FontAttributes = primary ? FontAttributes.Bold : FontAttributes.None,
            },
        };
    }

    private static Border Banner(string text, string? route = null)
    {
        var banner = new Border
        {
            BackgroundColor = Color.FromArgb("#FFE082"), StrokeThickness = 0, Padding = 12, StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = new Label { Text = text, TextColor = Colors.Black, FontAttributes = FontAttributes.Bold },
        };
        if (route is not null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => Open(route);
            banner.GestureRecognizers.Add(tap);
        }

        return banner;
    }

    private static async void Open(string route) => await Shell.Current.GoToAsync(route);
}
