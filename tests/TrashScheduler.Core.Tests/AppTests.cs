using System.Net;
using System.Net.Http.Headers;
using TrashScheduler.Core;
using TrashScheduler.Core.App;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public sealed class AppTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("trash-scheduler-").FullName;
    private readonly FakeServer _server = new();
    private readonly FakePhone _phone = new();
    private readonly Clock _clock = new() { Now = At("2026-12-20 12:00") };
    private readonly JsonFile<AppSettings> _settings;
    private readonly JsonFile<AppState> _state;
    private readonly ScheduleStore _store;
    private readonly ReminderEngine _engine;

    public AppTests()
    {
        _settings = new(Path.Combine(_folder, "settings.json"), AppJsonContext.Default.AppSettings);
        _state = new(Path.Combine(_folder, "state.json"), AppJsonContext.Default.AppState);
        _store = new ScheduleStore(_folder, new HttpClient(_server), new Uri("https://example.test/schedule.json"), _clock);
        _engine = new ReminderEngine(_settings, _state, _store, _phone, _phone, _clock);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task Publish(ScheduleData data)
    {
        _server.Body = ScheduleJson.Write(data);
        _server.ETag = $"\"{_server.Body.GetHashCode()}\"";
        Assert.Equal(DownloadResult.Updated, await _store.UpdateAsync(CancellationToken.None));
    }

    private static ScheduleData Days(params string[] dates) =>
        DataWith(new() { ["1"] = dates.Select(d => (d, new[] { WasteType.Glass })).ToArray(), ["2"] = [] }, to: "2027-12-31");

    private static AppSettings Settings(string area = "1") => new() { Area = new AreaSelection(area) };

    [Fact]
    public async Task Download_keeps_the_last_good_file_and_asks_only_for_changes()
    {
        Assert.Null(_store.Load());
        await Publish(Days("2026-12-21"));

        Assert.Equal(DownloadResult.NotChanged, await _store.UpdateAsync(CancellationToken.None));

        foreach (var (status, body, expected) in new[]
        {
            (HttpStatusCode.InternalServerError, "", DownloadResult.Failed),
            (HttpStatusCode.OK, "<html>login</html>", DownloadResult.Failed),
            (HttpStatusCode.OK, """{ "schemaVersion": 2 }""", DownloadResult.NeedsAppUpdate),
        })
        {
            (_server.Status, _server.Body, _server.ETag) = (status, body, "\"other\"");
            Assert.Equal(expected, await _store.UpdateAsync(CancellationToken.None));
            Assert.NotNull(_store.State.Read().LastError);
            Assert.Single(_store.Load()!.Collections["1"]);
        }

        _server.Offline = true;
        Assert.Equal(DownloadResult.Failed, await _store.UpdateAsync(CancellationToken.None));
        Assert.NotNull(_store.Load());
    }

    [Fact]
    public async Task A_damaged_local_file_is_downloaded_again_in_full()
    {
        await Publish(Days("2026-12-21"));
        File.WriteAllText(Path.Combine(_folder, "schedule.json"), "{");

        Assert.Equal(DownloadResult.Updated, await _store.UpdateAsync(CancellationToken.None));
        Assert.NotNull(_store.Load());
    }

    [Fact]
    public async Task Nothing_happens_until_setup_is_completed()
    {
        await Publish(Days("2026-12-21"));

        _engine.Refresh("test");

        Assert.Empty(_phone.Alarms);
        Assert.Empty(_phone.Shown);
    }

    [Fact]
    public async Task Alarms_are_set_for_the_next_fourteen_collections()
    {
        await Publish(Days(Enumerable.Range(0, 20).Select(i => Day("2026-12-21").AddDays(i).ToString("yyyy-MM-dd")).ToArray()));

        _engine.Save(Settings());

        Assert.Equal(14, _phone.Alarms.Count);
        Assert.Equal(At("2026-12-20 19:00"), _phone.Alarms[0]);
        Assert.Equal(At("2027-01-02 19:00"), _phone.Alarms[13]);

        _engine.Save(Settings() with { Reminders = ReminderSettings.Default with { Enabled = false } });
        Assert.Empty(_phone.Alarms);
    }

    [Fact]
    public async Task A_reminder_is_shown_once_however_often_the_app_refreshes()
    {
        await Publish(Days("2026-12-21", "2026-12-28"));
        _engine.Save(Settings());
        Assert.Empty(_phone.Shown);

        _clock.Now = At("2026-12-20 19:00").AddSeconds(2);
        _engine.Refresh("alarm");
        _engine.Refresh("restart");

        Assert.Equal("Wystaw dziś: Szkło (odbiór jutro, poniedziałek, 21 grudnia)", Assert.Single(_phone.Shown));
        Assert.Equal([At("2026-12-27 19:00")], _phone.Alarms.Values);
        var entry = Assert.Single(_state.Read().Log);
        Assert.Equal((At("2026-12-20 19:00"), _clock.Now, "alarm"), (entry.Planned, entry.Shown, entry.Trigger));
    }

    [Fact]
    public async Task A_reminder_missed_while_the_phone_was_off_comes_after_restart_but_not_after_six()
    {
        await Publish(Days("2026-12-21"));
        _engine.Save(Settings());

        _clock.Now = At("2026-12-21 06:00");
        _engine.Refresh("restart");
        Assert.Empty(_phone.Shown);

        _clock.Now = At("2026-12-21 05:30");
        _engine.Refresh("restart");
        Assert.Equal("Odbiór dziś (poniedziałek, 21 grudnia): Szkło", Assert.Single(_phone.Shown));
    }

    [Fact]
    public async Task A_blocked_reminder_is_shown_once_notifications_are_allowed()
    {
        await Publish(Days("2026-12-21"));
        _engine.Save(Settings());
        _clock.Now = At("2026-12-20 19:00");
        _phone.Blocked = true;
        _engine.Refresh("alarm");
        Assert.Empty(_state.Read().Log);

        _phone.Blocked = false;
        _engine.Refresh("app");

        Assert.Single(_phone.Shown);
    }

    [Fact]
    public async Task The_text_uses_data_downloaded_after_the_alarm_was_set()
    {
        await Publish(Days("2026-12-21"));
        _engine.Save(Settings());
        await Publish(DataWith(new() { ["1"] = [("2026-12-21", [WasteType.Paper])], ["2"] = [] }, to: "2027-12-31"));

        _clock.Now = At("2026-12-20 19:00");
        _engine.Refresh("alarm");

        Assert.StartsWith("Wystaw dziś: Makulatura", Assert.Single(_phone.Shown));
    }

    [Fact]
    public async Task A_reminder_has_the_users_colours_of_the_chosen_types_only()
    {
        await Publish(DataWith(new() { ["1"] = [("2026-12-21", [WasteType.Mixed, WasteType.Paper, WasteType.Bio])] }, to: "2027-12-31"));
        _engine.Save(Settings() with
        {
            Reminders = ReminderSettings.Default with { Types = new HashSet<WasteType> { WasteType.Mixed, WasteType.Bio } },
            Colours = new Dictionary<WasteType, string>(WasteColours.Default) { [WasteType.Bio] = "#123456" },
        });
        Assert.Equal(["#123456", "#000000"], _engine.Next()!.Value.Colours);

        _clock.Now = At("2026-12-20 19:00");
        _engine.Refresh("alarm");

        Assert.Equal(["#123456", "#000000"], _phone.Colours);
        Assert.Null(_engine.Next());
    }

    [Fact]
    public async Task Running_out_of_data_is_announced_once_per_level()
    {
        await Publish(DataWith(new() { ["1"] = [] }, to: "2026-12-31"));
        _engine.Save(Settings());
        foreach (var now in new[] { "2026-12-21 08:00", "2026-12-28 08:00", "2026-12-29 08:00", "2027-01-01 08:00", "2027-01-02 08:00" })
        {
            _clock.Now = At(now);
            _engine.Refresh("job");
        }

        Assert.Equal(
            [
                "Dane kończą się za 11 dni (czwartek, 31 grudnia). Sprawdź, czy jest nowy harmonogram.",
                "Dane kończą się za 3 dni (czwartek, 31 grudnia). Sprawdź, czy jest nowy harmonogram.",
                "Brak danych na dziś i kolejne dni. Przypomnienia nie będą działać.",
            ],
            _phone.Info);

        await Publish(Days());
        _engine.Refresh("job");
        Assert.Equal(3, _phone.Info.Count);
    }

    [Fact]
    public async Task An_address_follows_the_data_and_warns_once_when_it_disappears()
    {
        var polna = new Street("Polna", [new StreetAssignment { Area = "2", ValidFrom = Day("2026-01-01") }]);
        var data = Days("2026-12-21");
        await Publish(data with { Streets = [polna] });
        _engine.Save(new AppSettings { Area = new AreaSelection("1", "Polna", HouseNumber.Parse("4")) });
        Assert.Equal("2", _settings.Read().Area!.AreaId);

        await Publish(data);
        _engine.Refresh("job");
        _engine.Refresh("job");

        Assert.Equal("2", _settings.Read().Area!.AreaId);
        Assert.Contains("Polna 4", Assert.Single(_phone.Info));
    }

    [Fact]
    public async Task An_outdated_app_warns_once_and_keeps_reminding()
    {
        await Publish(Days("2026-12-21"));
        _engine.Save(Settings());
        (_server.Body, _server.ETag) = ("""{ "schemaVersion": 2 }""", "\"v2\"");
        await _store.UpdateAsync(CancellationToken.None);

        _engine.Refresh("job");
        _engine.Refresh("job");

        Assert.Contains("nowszej wersji", Assert.Single(_phone.Info));
        Assert.Single(_phone.Alarms);
    }

    [Fact]
    public async Task Test_data_has_a_collection_every_day()
    {
        await Publish(Days());
        _engine.Save(Settings() with { UseTestData = true });

        Assert.Equal(14, _phone.Alarms.Count);
        Assert.Equal(Enumerable.Range(0, 14).Select(i => At("2026-12-20 19:00").AddDays(i)), _phone.Alarms.OrderBy(a => a.Key).Select(a => a.Value));
        Assert.Empty(_phone.Info);
        Assert.Equal([1, 2, 3, 4], _engine.Calendar()!.Collections.Select(c => c.Types.Count).Distinct().Order());
    }

    [Fact]
    public void Settings_survive_saving_and_older_files_get_defaults()
    {
        var settings = new AppSettings
        {
            Area = new AreaSelection("5", "Pucka", HouseNumber.Parse("58")),
            Reminders = new ReminderSettings(true, ReminderDay.SameDay, new TimeOnly(5, 30), new HashSet<WasteType> { WasteType.Bio }),
            Colours = new Dictionary<WasteType, string> { [WasteType.Bio] = "#123456" },
            UseTestData = true,
        };
        _settings.Write(settings);
        var read = _settings.Read();

        Assert.Equal(settings.Area, read.Area);
        Assert.Equal(settings.Reminders.Time, read.Reminders.Time);
        Assert.Equal(settings.Reminders.Types, read.Reminders.Types);
        Assert.Equal("#123456", read.Colours[WasteType.Bio]);
        Assert.True(read.UseTestData);

        File.WriteAllText(Path.Combine(_folder, "settings.json"), """{ "area": { "areaId": "1" } }""");
        Assert.Equal("1", _settings.Read().Area!.AreaId);
        Assert.Equal(8, _settings.Read().Colours.Count);
        Assert.True(_settings.Read().Reminders.Enabled);

        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{ damaged");
        Assert.Null(_settings.Read().Area);
    }

    [Theory]
    [InlineData("konopnickiej", "Marii Konopnickiej")]
    [InlineData("ZWIR", "Żwirowa")]
    [InlineData("lak", "Łąkowa")]
    [InlineData("  ", null)]
    [InlineData("xyz", null)]
    public void Streets_are_found_without_polish_letters(string typed, string? first)
    {
        var data = Data with { Streets = [new Street("Łąkowa", []), new Street("Marii Konopnickiej", []), new Street("Żwirowa", [])] };

        Assert.Equal(first, Setup.FindStreets(data, typed, 5).FirstOrDefault());
    }

    [Fact]
    public void The_street_hint_marks_partial_streets()
    {
        Assert.Equal("Pucka (część), Aleja Lipowa (część)", Setup.StreetHint(Data, "5", Day("2026-12-20")));
        Assert.Equal("Żwirowa", Setup.StreetHint(Data, "1", Day("2026-12-20")));
    }

    [Fact]
    public void Setup_explains_what_is_missing()
    {
        var (area, ok) = (new AreaSelection("1"), ReminderSettings.Default);

        Assert.Null(Setup.Problem(area, ok));
        Assert.Contains("rejon", Setup.Problem(null, ok));
        Assert.Contains("06:00", Setup.Problem(area, ok with { Time = new TimeOnly(5, 0) }));
        Assert.Contains("05:59", Setup.Problem(area, ok with { Day = ReminderDay.SameDay }));
        Assert.Contains("rodzaj", Setup.Problem(area, ok with { Types = new HashSet<WasteType>() }));
        Assert.Null(Setup.Problem(area, ok with { Types = new HashSet<WasteType>(), Enabled = false }));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    private sealed class FakePhone : IAlarms, INotifications
    {
        public Dictionary<int, DateTimeOffset> Alarms { get; } = [];
        public List<string> Shown { get; } = [];
        public List<string> Info { get; } = [];
        public bool Blocked { get; set; }

        public void Set(int number, DateTimeOffset at) => Alarms[number] = at;
        public void Cancel(int number) => Alarms.Remove(number);
        public IReadOnlyList<string> Colours { get; private set; } = [];

        public bool ShowReminder(string text, IReadOnlyList<string> colours)
        {
            Colours = colours;
            return Add(Shown, text);
        }

        public bool ShowInfo(InfoKind kind, string title, string text) => Add(Info, text);

        private bool Add(List<string> list, string text)
        {
            if (!Blocked)
                list.Add(text);
            return !Blocked;
        }
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Body { get; set; } = "";
        public string ETag { get; set; } = "\"1\"";
        public bool Offline { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Offline)
                throw new HttpRequestException("No network");
            var known = request.Headers.IfNoneMatch.Any(t => t.Tag == ETag);
            var response = new HttpResponseMessage(known ? HttpStatusCode.NotModified : Status) { Content = new StringContent(known ? "" : Body) };
            response.Headers.ETag = EntityTagHeaderValue.Parse(ETag);
            return Task.FromResult(response);
        }
    }
}
