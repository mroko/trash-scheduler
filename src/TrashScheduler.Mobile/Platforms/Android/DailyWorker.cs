using Android.Content;
using Android.Runtime;
using AndroidX.Work;
using TrashScheduler.Core.App;

namespace TrashScheduler.Mobile;

/// <summary>Downloads the schedule, checks the city's website and repairs everything else once a day, also when the app is never opened.</summary>
[Register("pl.trashscheduler.mobile.DailyWorker")]
public sealed class DailyWorker(Context context, WorkerParameters parameters) : Worker(context, parameters)
{
    private const int MaxAttempts = 5;

    public static void Schedule(Context context)
    {
        var request = (PeriodicWorkRequest)PeriodicWorkRequest.Builder.From<DailyWorker>(TimeSpan.FromDays(1)).Build();
        WorkManager.GetInstance(context).EnqueueUniquePeriodicWork("daily", ExistingPeriodicWorkPolicy.Keep!, request);
    }

    public override Result DoWork()
    {
        var result = AppServices.UpdateAsync("daily job").GetAwaiter().GetResult();
        var websiteDone = AppServices.CheckWebsiteIfDueAsync().GetAwaiter().GetResult();
        return (result == DownloadResult.Failed || !websiteDone) && RunAttemptCount < MaxAttempts ? Result.InvokeRetry()! : Result.InvokeSuccess()!;
    }
}
