using TrashScheduler.Mobile.Pages;

namespace TrashScheduler.Mobile;

public partial class App : Application
{
    private static readonly TimeSpan DownloadAgainAfter = TimeSpan.FromHours(6);

    public App()
    {
        InitializeComponent();
        Routing.RegisterRoute("setup", typeof(SetupPage));
        Routing.RegisterRoute("phone", typeof(PhonePage));
        Routing.RegisterRoute("website", typeof(WebsitePage));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var home = new ShellContent { Title = "Odbiory", Route = "home", ContentTemplate = new DataTemplate(typeof(HomePage)) };
        var window = new Window(new Shell { FlyoutBehavior = FlyoutBehavior.Disabled, Items = { home } });
        // Unlike Resumed, also raised after a system dialog that did not hide the app completely
        window.Activated += (_, _) => Opened();
        return window;
    }

    private static void Opened() => Task.Run(async () =>
    {
        AppServices.Refresh("app");
        if (!(DateTimeOffset.UtcNow - AppServices.Schedule.State.Read().LastSuccess < DownloadAgainAfter))
            await AppServices.UpdateAsync("app");
        await AppServices.CheckWebsiteIfDueAsync();
    });
}
