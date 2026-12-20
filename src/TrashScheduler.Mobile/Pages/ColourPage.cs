using System.Text.RegularExpressions;
using Microsoft.Maui.Layouts;

namespace TrashScheduler.Mobile.Pages;

/// <summary>Palette plus any colour typed as #RRGGBB.</summary>
public sealed partial class ColourPage : ContentPage
{
    private static readonly string[] Palette =
    [
        "#000000", "#A6A6A6", "#FFFFFF", "#795548", "#C65911", "#FF9800", "#FFFF00", "#CDDC39",
        "#00B050", "#009688", "#00B0F0", "#1565C0", "#7030A0", "#FF00FF", "#F48FB1", "#D50000",
    ];

    private readonly Action<string> _chosen;

    public ColourPage(string name, string current, Action<string> chosen)
    {
        _chosen = chosen;
        Title = name;

        var palette = new FlexLayout { Wrap = FlexWrap.Wrap };
        foreach (var colour in Palette)
        {
            var button = new Button
            {
                BackgroundColor = Color.FromArgb(colour), BorderColor = Colors.Gray, BorderWidth = 1,
                WidthRequest = 60, HeightRequest = 60, Margin = 6,
            };
            SemanticProperties.SetDescription(button, colour);
            button.Clicked += async (_, _) => await Choose(colour);
            palette.Add(button);
        }

        var custom = new Entry { Text = current, MaxLength = 7, Placeholder = "#RRGGBB" };
        var accept = new Button { Text = "Użyj tego koloru" };
        accept.Clicked += async (_, _) => await Choose(custom.Text.Trim().ToUpperInvariant());
        custom.TextChanged += (_, e) => accept.IsEnabled = HexColour().IsMatch(e.NewTextValue.Trim());

        var cancel = new Button { Text = "Anuluj" };
        cancel.Clicked += async (_, _) => await Navigation.PopModalAsync();

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 10,
                Children = { new Label { Text = name, FontSize = 20 }, palette, new Label { Text = "Własny kolor" }, custom, accept, cancel },
            },
        };
    }

    private async Task Choose(string colour)
    {
        _chosen(colour);
        await Navigation.PopModalAsync();
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColour();
}
