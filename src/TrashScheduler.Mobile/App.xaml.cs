using TrashScheduler.Mobile.Pages;

namespace TrashScheduler.Mobile;

public partial class App : Application
{
    private static readonly TimeSpan DownloadAgainAfter = TimeSpan.FromHours(6);

    public App() => InitializeComponent();

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var tabs = new TabBar();
        tabs.Items.Add(new ShellContent { Title = "Odbiory", Route = "home", ContentTemplate = new DataTemplate(typeof(HomePage)) });
        tabs.Items.Add(new ShellContent { Title = "Ustawienia", Route = "setup", ContentTemplate = new DataTemplate(typeof(SetupPage)) });
        tabs.Items.Add(new ShellContent { Title = "Telefon", Route = "phone", ContentTemplate = new DataTemplate(typeof(PhonePage)) });

        var window = new Window(new Shell { Items = { tabs } });
        // Unlike Resumed, also raised after a system dialog that did not hide the app completely
        window.Activated += (_, _) => Opened();
        return window;
    }

    private static void Opened() => Task.Run(async () =>
    {
        AppServices.Refresh("app");
        if (!(DateTimeOffset.UtcNow - AppServices.Schedule.State.Read().LastSuccess < DownloadAgainAfter))
            await AppServices.UpdateAsync("app");
    });
}
