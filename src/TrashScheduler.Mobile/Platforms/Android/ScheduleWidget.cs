using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Content.Res;
using Android.Views;
using Android.Widget;
using TrashScheduler.Core.App;
using Color = Android.Graphics.Color;

namespace TrashScheduler.Mobile;

/// <summary>The home-screen widget with the next collection.</summary>
[BroadcastReceiver(Name = "pl.trashscheduler.mobile.ScheduleWidget", Exported = false, Label = "Najbliższy odbiór")]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/widget_info")]
public sealed class ScheduleWidget : AppWidgetProvider
{
    private const string ProblemColour = "#FFE082";

    private static readonly Lock Lock = new();

    /// <summary>Added to the home screen, restarted phone or updated app.</summary>
    public override void OnUpdate(Context? context, AppWidgetManager? manager, int[]? ids) => AppServices.Refresh("widget");

    /// <summary>The last one was removed.</summary>
    public override void OnDisabled(Context? context) => Update();

    /// <summary>Shows the current state and sets the alarm for the next one.</summary>
    public static void Update()
    {
        lock (Lock)
        {
            var context = Android.App.Application.Context;
            var manager = AppWidgetManager.GetInstance(context)!;
            var widget = new ComponentName(context, Java.Lang.Class.FromType(typeof(ScheduleWidget)));
            if (manager.GetAppWidgetIds(widget) is not { Length: > 0 })
            {
                AppServices.Alarms.Cancel(AndroidAlarms.WidgetNumber);
                return;
            }

            var now = DateTimeOffset.UtcNow;
            AppServices.Alarms.Set(AndroidAlarms.WidgetNumber, WidgetContent.NextChange(now));
            manager.UpdateAppWidget(widget, Draw(context, WidgetContent.Build(AppServices.Engine.Calendar(), AppServices.Settings.Read(), now)));
        }
    }

    private static RemoteViews Draw(Context context, WidgetContent content)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget);
        views.SetTextViewText(Resource.Id.widget_title, content.Title);
        views.SetOnClickPendingIntent(Android.Resource.Id.Background,
            PendingIntent.GetActivity(context, 0, new Intent(context, typeof(MainActivity)), PendingIntentFlags.Immutable));

        var fields = content.IsProblem ? [new WidgetField(content.Message, ProblemColour)] : content.Fields;
        views.RemoveAllViews(Resource.Id.widget_fields);
        foreach (var field in fields)
            views.AddView(Resource.Id.widget_fields, Field(context, field));

        views.SetViewVisibility(Resource.Id.widget_fields, fields.Count > 0 ? ViewStates.Visible : ViewStates.Gone);
        views.SetViewVisibility(Resource.Id.widget_message, fields.Count > 0 ? ViewStates.Gone : ViewStates.Visible);
        views.SetTextViewText(Resource.Id.widget_message, content.Message);
        return views;
    }

    private static RemoteViews Field(Context context, WidgetField field)
    {
        var view = new RemoteViews(context.PackageName, Resource.Layout.widget_field);
        view.SetTextViewText(Resource.Id.widget_field_text, field.Text);
        view.SetTextColor(Resource.Id.widget_field_text, Color.ParseColor(WasteColours.TextOn(field.Colour)));
        view.SetColorStateList(Resource.Id.widget_field_text, "setBackgroundTintList", ColorStateList.ValueOf(Color.ParseColor(field.Colour)));
        return view;
    }
}
