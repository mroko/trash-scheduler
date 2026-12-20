using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using TrashScheduler.Core;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile.Pages;

/// <summary>One month in the style of the official calendar, with arrows and a legend.</summary>
public sealed class CalendarView : ContentView
{
    private const int CellHeight = 46;

    private static readonly (Color Light, Color Dark) Page = (Colors.White, Color.FromArgb("#1F1F1F"));
    private static readonly (Color Light, Color Dark) Ink = (Colors.Black, Colors.White);
    private static readonly (Color Light, Color Dark) Red = (Color.FromArgb("#D50000"), Color.FromArgb("#FF8A80"));
    private static readonly (Color Light, Color Dark) Unknown = (Color.FromArgb("#9E9E9E"), Color.FromArgb("#757575"));

    private readonly IReadOnlyDictionary<WasteType, string> _colours;

    /// <param name="legend">The types that this user can expect.</param>
    /// <param name="show">Asks for another month, given by its first day.</param>
    public CalendarView(MonthCalendar month, IReadOnlyDictionary<WasteType, string> colours, IReadOnlySet<WasteType> legend, Action<DateOnly> show)
    {
        _colours = colours;
        var body = new VerticalStackLayout { Spacing = 8, Children = { Header(month, show), Days(month) } };
        if (month.HasGaps)
            body.Add(new Label { Text = "Szare dni: brak danych.", FontSize = 13 });
        body.Add(Legend(legend));
        Content = body;
    }

    private static Grid Header(MonthCalendar month, Action<DateOnly> show)
    {
        var header = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        var title = new Label
        {
            Text = PolishText.Month(month.Month), FontSize = 20, FontAttributes = FontAttributes.Bold,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
        };
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        header.Add(Arrow("‹", "Poprzedni miesiąc", -1), 0);
        header.Add(title, 1);
        header.Add(Arrow("›", "Następny miesiąc", 1), 2);
        return header;

        Button Arrow(string text, string description, int months)
        {
            var button = new Button { Text = text, FontSize = 22, WidthRequest = 56, HeightRequest = 48, Padding = 0 };
            SemanticProperties.SetDescription(button, description);
            button.Clicked += (_, _) => show(month.Month.AddMonths(months));
            return button;
        }
    }

    private Grid Days(MonthCalendar month)
    {
        // The background shows through the gaps between the cells as grid lines. The number of rows is
        // always the same, so that the page does not jump when the month changes.
        var grid = new Grid { RowSpacing = 1, ColumnSpacing = 1, Padding = 1, BackgroundColor = Colors.Gray };
        for (var i = 0; i < 7; i++)
            grid.ColumnDefinitions.Add(new(GridLength.Star));
        grid.RowDefinitions.Add(new(GridLength.Auto));
        for (var i = 0; i < MonthCalendar.MaxWeeks; i++)
            grid.RowDefinitions.Add(new(CellHeight));

        for (var i = 0; i < 7; i++)
        {
            var name = Number(PolishText.ShortWeekdays[i], i == 6 ? Red : Ink, bold: i == 5);
            (name.FontSize, name.Padding) = (13, new Thickness(0, 4));
            Colour(name, BackgroundColorProperty, Page);
            grid.Add(name, i);
        }

        if (month.HasNoData)
        {
            var text = Number("Brak danych", Ink, bold: true);
            text.FontSize = 20;
            Colour(text, BackgroundColorProperty, Page);
            grid.Add(text, 0, 1);
            Grid.SetColumnSpan(text, 7);
            Grid.SetRowSpan(text, MonthCalendar.MaxWeeks);
            return grid;
        }

        for (var place = 0; place < 7 * MonthCalendar.MaxWeeks; place++)
        {
            var index = place - month.LeadingBlanks;
            var cell = index >= 0 && index < month.Days.Count ? Cell(month.Days[index]) : Colour(new Grid(), BackgroundColorProperty, Page);
            grid.Add(cell, place % 7, 1 + place / 7);
        }

        return grid;
    }

    private Grid Cell(CalendarDay day)
    {
        var cell = Colour(new Grid(), BackgroundColorProperty, Page);
        for (var i = 0; i < day.Types.Count; i++)
        {
            cell.ColumnDefinitions.Add(new(GridLength.Star));
            cell.Add(new BoxView { BackgroundColor = Color.FromArgb(WasteColours.Of(_colours, day.Types[i])) }, i);
        }

        // On a plain background the number is readable whatever the colours of the day
        var number = Number($"{day.Date.Day}", !day.HasData ? Unknown : day.Kind == DayKind.Free ? Red : Ink, bold: day.Kind != DayKind.Working || day.IsToday);
        var badge = new Border
        {
            StrokeThickness = day.IsToday ? 2 : 0, StrokeShape = new RoundRectangle { CornerRadius = 9 },
            MinimumWidthRequest = 30, MinimumHeightRequest = 24, Padding = new Thickness(3, 0), Content = number,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
        };
        Colour(badge, BackgroundColorProperty, Page);
        if (day.IsToday)
            badge.SetAppTheme<Brush>(Border.StrokeProperty, Ink.Light, Ink.Dark);
        cell.Add(badge);
        Grid.SetColumnSpan(badge, Math.Max(1, day.Types.Count));

        var content = !day.HasData ? "brak danych" : day.Types.Count == 0 ? "brak odbioru" : PolishText.Names(day.Types);
        SemanticProperties.SetDescription(cell, $"{(day.IsToday ? "Dziś, " : "")}{PolishText.LongDate(day.Date)}: {content}");
        return cell;
    }

    private FlexLayout Legend(IReadOnlySet<WasteType> types)
    {
        var legend = new FlexLayout { Wrap = FlexWrap.Wrap };
        foreach (var type in types.Order())
        {
            legend.Add(new HorizontalStackLayout
            {
                Spacing = 6, Margin = new Thickness(0, 3, 14, 3),
                Children =
                {
                    new Border
                    {
                        BackgroundColor = Color.FromArgb(WasteColours.Of(_colours, type)), Stroke = Colors.Gray, StrokeThickness = 1,
                        WidthRequest = 18, HeightRequest = 18, VerticalOptions = LayoutOptions.Center,
                    },
                    new Label { Text = PolishText.Name(type), FontSize = 13, VerticalOptions = LayoutOptions.Center },
                },
            });
        }

        return legend;
    }

    private static Label Number(string text, (Color Light, Color Dark) colour, bool bold) =>
        Colour(new Label
        {
            Text = text, FontSize = 15, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center,
        }, Label.TextColorProperty, colour);

    private static T Colour<T>(T view, BindableProperty property, (Color Light, Color Dark) colour) where T : VisualElement
    {
        view.SetAppThemeColor(property, colour.Light, colour.Dark);
        return view;
    }
}
