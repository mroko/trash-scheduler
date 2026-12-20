using System.Net;

namespace TrashScheduler.Core.App;

public enum DownloadResult { Updated, NotChanged, Failed, NeedsAppUpdate }

/// <summary>The schedule on the phone. The last good file stays in use whatever happens during a download.</summary>
public sealed class ScheduleStore(string folder, HttpClient http, Uri address, TimeProvider time)
{
    private readonly string _path = Path.Combine(folder, "schedule.json");
    private readonly SemaphoreSlim _oneAtATime = new(1);

    public JsonFile<DownloadState> State { get; } = new(Path.Combine(folder, "download.json"), AppJsonContext.Default.DownloadState);

    /// <summary>Null when nothing was downloaded yet.</summary>
    public ScheduleData? Load()
    {
        try
        {
            return File.Exists(_path) ? ScheduleJson.Read(File.ReadAllText(_path)) : null;
        }
        catch (Exception e) when (e is InvalidScheduleException or NewerSchemaException or IOException)
        {
            return null;
        }
    }

    public async Task<DownloadResult> UpdateAsync(CancellationToken cancellation = default)
    {
        await _oneAtATime.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            var state = State.Read() with { LastAttempt = time.GetUtcNow() };
            var (result, newState) = await DownloadAsync(state, cancellation).ConfigureAwait(false);
            State.Write(newState);
            return result;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    private async Task<(DownloadResult, DownloadState)> DownloadAsync(DownloadState state, CancellationToken cancellation)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            // Without a usable local file the answer "not changed" would be of no use
            if (state.ETag is not null && Load() is not null)
                request.Headers.TryAddWithoutValidation("If-None-Match", state.ETag);

            using var response = await http.SendAsync(request, cancellation).ConfigureAwait(false);
            var good = state with { LastSuccess = state.LastAttempt, LastError = null, NeedsAppUpdate = false };
            if (response.StatusCode == HttpStatusCode.NotModified)
                return (DownloadResult.NotChanged, good);

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
            ScheduleJson.Read(json);
            AtomicFile.Write(_path, json);
            return (DownloadResult.Updated, good with { ETag = response.Headers.ETag?.ToString() });
        }
        catch (NewerSchemaException e)
        {
            return (DownloadResult.NeedsAppUpdate, state with { LastError = e.Message, NeedsAppUpdate = true });
        }
        catch (Exception e) when (e is HttpRequestException or InvalidScheduleException or IOException or OperationCanceledException)
        {
            return (DownloadResult.Failed, state with { LastError = e.Message });
        }
    }
}

public static class TestSchedule
{
    /// <summary>The real areas and streets, but with a collection every day, of one to four types.</summary>
    public static ScheduleData Create(ScheduleData real, DateOnly today)
    {
        var (from, to) = (today.AddDays(-30), today.AddDays(60));
        return real with
        {
            Coverage = real.Areas.ToDictionary(a => a.Id, _ => (IReadOnlyList<DateRange>)[new DateRange(from, to)]),
            Collections = real.Areas.ToDictionary(a => a.Id, a => Days(a)),
        };

        IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>> Days(Area area)
        {
            var types = Enum.GetValues<WasteType>().Where(t => t != WasteType.Ashes || area.Housing == Housing.Single).ToArray();
            return Enumerable.Range(from.DayNumber, to.DayNumber - from.DayNumber + 1).ToDictionary(
                DateOnly.FromDayNumber,
                day => (IReadOnlyList<WasteType>)Enumerable.Range(0, 1 + day % 4).Select(i => types[(day + 2 * i) % types.Length]).Distinct().ToList());
        }
    }
}
