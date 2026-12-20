using TrashScheduler.Core;

namespace TrashScheduler.Mobile.Pages;

/// <summary>A scrolling page that is filled again whenever it opens or the data behind it changes.</summary>
public abstract class LivePage : ContentPage
{
    protected LivePage(string title)
    {
        Title = title;
        Content = new ScrollView { Content = Body };
    }

    protected VerticalStackLayout Body { get; } = new() { Padding = 16, Spacing = 10 };

    protected abstract void Show();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        AppServices.Changed += OnChanged;
        Show();
    }

    protected override void OnDisappearing()
    {
        AppServices.Changed -= OnChanged;
        base.OnDisappearing();
    }

    protected static Label Text(string text, double size = 15, bool bold = false) =>
        new() { Text = text, FontSize = size, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None };

    protected static Button Button(string text, Func<Task> action)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await action();
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }

    protected static string Time(DateTimeOffset? time) => time is { } t ? $"{RedaTime.ToLocal(t):dd.MM.yyyy HH:mm:ss}" : "nigdy";

    private void OnChanged() => Dispatcher.Dispatch(Show);
}
