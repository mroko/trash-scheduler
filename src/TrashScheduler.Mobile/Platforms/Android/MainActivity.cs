using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;

namespace TrashScheduler.Mobile;

// FontScale: without it Android rebuilds the window, and MAUI crashes if dark mode changes at the same moment.
// The main screen uses the new text size as soon as it is shown again.
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.FontScale)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnResume()
    {
        base.OnResume();
        UseLightStatusIcons();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        UseLightStatusIcons();
    }

    /// <summary>The bar behind the clock is dark in both themes, but MAUI gives it dark icons in the light one.</summary>
    private void UseLightStatusIcons()
    {
        if (Window is { } window)
            WindowCompat.GetInsetsController(window, window.DecorView)!.AppearanceLightStatusBars = false;
    }
}
