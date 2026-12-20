using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using TrashScheduler.Core.App;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

/// <summary>Uses real posts of the city's website, changed the way the city changes them.</summary>
public sealed class WebsiteTests : IDisposable
{
    private const int Schedule2026 = 100012, ChristmasTrees = 98914, DecemberChange = 97560, Schedule2024 = 58379;
    private const string Uploads = "https://miasto.reda.pl/wp-content/uploads/";
    private const string Excel = Uploads + "2026/03/HARMONOGRAM-2026-od-dnia-01.04.2026.xlsx";
    private const string PdfLink = "https://miasto.reda.pl/harmonogram-odpadow/?v=3";
    private const string Pdf = Uploads + "2026/03/Harmonogram-Reda-2026.pdf";

    private readonly string _folder = Directory.CreateTempSubdirectory("trash-scheduler-").FullName;
    private readonly FakeSite _site = new();
    private readonly FakePhone _phone = new();
    private readonly Clock _clock = new() { Now = At("2026-12-20 12:00") };
    private readonly JsonFile<WebsiteState> _file;
    private readonly WebsiteMonitor _monitor;

    public WebsiteTests()
    {
        _file = new(Path.Combine(_folder, "website.json"), AppJsonContext.Default.WebsiteState);
        _monitor = new WebsiteMonitor(_file, new CityWebsite(new HttpClient(_site)), _phone, _clock);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task TurnOn() => _monitor.TurnOn(await _monitor.ReadAllAsync());

    private async Task<string[]> NextDay()
    {
        _clock.Now = _clock.Now.AddDays(1);
        Assert.True(await _monitor.CheckAsync());
        return WebsiteMonitor.Changes(_monitor.State).Select(c => c.Text).ToArray();
    }

    [Fact]
    public async Task Reads_schedule_posts_and_their_files()
    {
        var all = await _monitor.ReadAllAsync();

        Assert.Equal([Schedule2024, DecemberChange, Schedule2026], all.Posts.Keys.Order());
        Assert.Equal("Harmonogram odbioru odpadów od 1.04.2026 do 31.12.2026", all.Posts[Schedule2026].Title);
        Assert.Equal([Excel, PdfLink], all.Posts[Schedule2026].Files);
        Assert.Equal([Excel, PdfLink, Uploads + "2023/12/Harmonogram-2024.pdf", Uploads + "2022/12/Harmonogram-2023.pdf"], all.Files.Keys);
        Assert.Equal(Pdf, all.Files[PdfLink].Address);
        Assert.Equal(SiteFile.Missing, all.Files[Uploads + "2022/12/Harmonogram-2023.pdf"].Content);
    }

    [Fact]
    public async Task Nothing_is_read_until_the_check_is_turned_on()
    {
        Assert.False(_monitor.IsDue());
        Assert.True(await _monitor.CheckAsync());
        Assert.Empty(_site.Requests);

        await TurnOn();
        _monitor.TurnOff();
        _site.Requests.Clear();
        Assert.True(await _monitor.CheckAsync());
        Assert.Empty(_site.Requests);
    }

    [Fact]
    public async Task Is_due_once_a_day()
    {
        await TurnOn();
        Assert.False(_monitor.IsDue());

        _clock.Now = At("2026-12-21 00:00");
        Assert.True(_monitor.IsDue());
        await _monitor.CheckAsync();
        Assert.False(_monitor.IsDue());
    }

    [Fact]
    public async Task No_change_is_silent_and_downloads_no_file()
    {
        await TurnOn();
        _site.Requests.Clear();

        Assert.Empty(await NextDay());

        Assert.Empty(_phone.Info);
        Assert.Equal(1, _site.Requests.Count(r => r.StartsWith("GET")));
        Assert.Equal(4, _site.Requests.Count(r => r.StartsWith("HEAD")));
    }

    [Fact]
    public async Task A_new_post_is_reported_once_until_reviewed()
    {
        await TurnOn();
        _site.Add(110000, "Harmonogram odbioru odpadów na rok 2027", $"<a href='{Uploads}2026/12/Harmonogram-2027.pdf'>PLIK</a>", "2026-12-21T09:00:00");
        _site.Files[Uploads + "2026/12/Harmonogram-2027.pdf"] = new("2027", "\"a\"");

        string[] expected = ["Nowy wpis: „Harmonogram odbioru odpadów na rok 2027”"];
        Assert.Equal(expected, await NextDay());
        Assert.Equal(expected, await NextDay());
        Assert.Equal(expected, _phone.Info);
        Assert.Equal("https://miasto.reda.pl/110000/", _phone.Visible[InfoKind.WebsiteChanged]);

        _monitor.MarkReviewed();
        Assert.Empty(_phone.Visible);
        Assert.Empty(await NextDay());
        Assert.Single(_phone.Info);

        // Files of the new post are watched from now on
        _site.Files[Uploads + "2026/12/Harmonogram-2027.pdf"] = new("2027 corrected", "\"b\"");
        Assert.Equal(["Zmieniony plik: Harmonogram-2027.pdf"], await NextDay());
    }

    [Fact]
    public async Task A_new_post_about_something_else_is_ignored()
    {
        await TurnOn();
        _site.Add(110000, "Zbiórka tekstyliów", "<p>W sobotę.</p>", "2026-12-21T09:00:00");

        Assert.Empty(await NextDay());
    }

    [Fact]
    public async Task An_old_post_with_a_new_schedule_is_reported()
    {
        // In December 2023 the city added the 2024 schedule to its post from 2022
        var content = _site.Content(Schedule2024);
        _site.Edit(Schedule2024, content[(content.IndexOf("</p>") + 4)..], "2022-12-28T09:00:00");
        await TurnOn();

        _site.Edit(Schedule2024, content, "2026-12-21T09:00:00");

        Assert.Equal(["Zmieniony wpis: „HARMONOGRAM WYWOZU ODPADÓW NA ROK 2024”"], await NextDay());
    }

    [Fact]
    public async Task A_replaced_picture_is_reported_but_its_displayed_size_is_not()
    {
        await TurnOn();
        var content = _site.Content(DecemberChange);

        _site.Edit(DecemberChange, content.Replace("Rejon5.jpg", "Rejon5-1024x400.jpg"), "2026-12-21T09:00:00");
        Assert.Empty(await NextDay());

        _site.Edit(DecemberChange, content.Replace("Rejon5.jpg", "Rejon5-poprawiony.jpg"), "2026-12-22T09:00:00");
        Assert.Equal(["Zmieniony wpis: „Zmiana harmonogramu w grudniu (święta) dla sektora 5 i 6”"], await NextDay());
    }

    [Fact]
    public async Task A_post_that_stops_mentioning_the_schedule_is_reported()
    {
        await TurnOn();
        _site.Edit(Schedule2024, "<p>Nieaktualne</p>", "2026-12-21T09:00:00", title: "Archiwum");

        Assert.Equal(["Zmieniony wpis: „Archiwum”"], await NextDay());
    }

    [Fact]
    public async Task New_dates_and_layout_alone_are_ignored_also_for_posts_on_further_pages()
    {
        for (var i = 0; i < 2 * CityWebsite.PageSize; i++)
            _site.Add(200000 + i, "Komunikat", "<p>Inne</p>", "2026-06-01T09:00:00");
        await TurnOn();
        Assert.Equal(3, _monitor.State.Seen.Posts.Count);

        foreach (var id in new[] { Schedule2024, DecemberChange, Schedule2026 })
            _site.Edit(id, _site.Content(id).Replace("<p>", "<p class='new'>\n  ").Replace("</style>", "#x{}</style>"), "2026-12-21T09:00:00");

        Assert.Empty(await NextDay());
        Assert.Empty(_phone.Info);
    }

    [Fact]
    public async Task A_change_below_many_newer_edits_is_found()
    {
        await TurnOn();
        _site.Edit(Schedule2026, "<p>Nowy termin</p>", "2026-12-21T01:00:00");
        for (var i = 0; i < 2 * CityWebsite.PageSize; i++)
            _site.Add(200000 + i, "Komunikat", "<p>Inne</p>", "2026-12-21T09:00:00");

        Assert.Single(await NextDay());
    }

    [Fact]
    public async Task A_replaced_PDF_is_reported_and_taking_it_back_clears_the_report()
    {
        await TurnOn();
        var original = _site.Files[Pdf];

        _site.Files[Pdf] = new("corrected", "\"new\"");
        Assert.Equal(["Zmieniony plik: Harmonogram-Reda-2026.pdf"], await NextDay());
        Assert.Equal(PdfLink, _phone.Visible[InfoKind.WebsiteChanged]);

        _site.Files[Pdf] = original;
        Assert.Empty(await NextDay());
        Assert.Empty(_phone.Visible);
    }

    [Fact]
    public async Task A_moved_link_counts_only_if_the_file_is_different()
    {
        await TurnOn();
        var moved = Uploads + "2026/12/Harmonogram-Reda-2026-1.pdf";
        _site.Files[moved] = _site.Files[Pdf] with { ETag = "\"moved\"" };
        _site.Redirects[PdfLink] = moved;
        Assert.Empty(await NextDay());

        _site.Files[moved] = new("2027", "\"2027\"");
        Assert.Equal(["Zmieniony plik: Harmonogram-Reda-2026-1.pdf"], await NextDay());
    }

    [Fact]
    public async Task A_deleted_file_is_reported()
    {
        await TurnOn();
        _site.Files.Remove(Excel);

        Assert.Equal(["Brak pliku: HARMONOGRAM-2026-od-dnia-01.04.2026.xlsx"], await NextDay());
    }

    [Fact]
    public async Task Site_down_is_reported_after_three_failed_days()
    {
        await TurnOn();
        _site.Status = HttpStatusCode.ServiceUnavailable;

        foreach (var (day, messages) in new[] { (1, 0), (2, 0), (3, 1), (4, 1) })
        {
            _clock.Now = _clock.Now.AddDays(1);
            Assert.False(await _monitor.CheckAsync());
            Assert.False(await _monitor.CheckAsync()); // further attempts on the same day do not count
            Assert.Equal((day, messages), (_monitor.State.FailedDays, _phone.Info.Count));
        }

        _site.Status = HttpStatusCode.OK;
        Assert.Empty(await NextDay());
        Assert.Equal((0, null), (_monitor.State.FailedDays, _monitor.State.LastError));
        Assert.Empty(_phone.Visible);

        // A single good day starts the count again
        _site.Offline = true;
        Assert.False(await _monitor.CheckAsync());
        Assert.Single(_phone.Info);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "<html>Przerwa</html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, """{ "code": "rest_disabled" }""")]
    [InlineData(HttpStatusCode.OK, """[{ "id": 1, "title": "Harmonogram" }]""")]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.Forbidden, "")]
    public async Task An_unexpected_format_is_reported_at_once_and_keeps_what_was_known(HttpStatusCode status, string body)
    {
        await TurnOn();
        var known = _monitor.State.Seen.Posts.Count;
        (_site.Status, _site.Body) = (status, body);

        Assert.Empty(await NextDay());
        Assert.Empty(await NextDay());

        Assert.Contains("nowa wersja aplikacji", Assert.Single(_phone.Info));
        Assert.Equal(known, _monitor.State.Seen.Posts.Count);
        Assert.True(_monitor.IsDue());
        await Assert.ThrowsAsync<UnexpectedSiteException>(() => _monitor.ReadAllAsync());
    }

    [Fact]
    public async Task A_blocked_notification_is_shown_later()
    {
        await TurnOn();
        _site.Files.Remove(Excel);
        _phone.Blocked = true;
        Assert.Single(await NextDay());
        Assert.Empty(_phone.Info);

        _phone.Blocked = false;
        await NextDay();
        Assert.Single(_phone.Info);
    }

    private sealed record FakeFile(string Body, string ETag);

    private sealed class FakeSite : HttpMessageHandler
    {
        private readonly List<JsonObject> _posts =
            JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Website", "posts.json")))!.AsArray().Select(p => p!.AsObject()).ToList();

        public Dictionary<string, FakeFile> Files { get; } = new()
        {
            [Pdf] = new("2026", "\"b0fcb-64e3965020ec0\""),
            [Excel] = new("2026 Excel", "\"1ec16-64e0223d00380\""),
            [Uploads + "2023/12/Harmonogram-2024.pdf"] = new("2024", "\"2024\""),
        };

        public Dictionary<string, string> Redirects { get; } = new() { [PdfLink] = Pdf };
        public List<string> Requests { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string? Body { get; set; }
        public bool Offline { get; set; }

        public string Content(int id) => Find(id)["content"]!["rendered"]!.GetValue<string>();

        public void Edit(int id, string content, string modified, string? title = null)
        {
            var post = Find(id);
            post["content"]!["rendered"] = content;
            post["modified_gmt"] = modified;
            if (title is not null)
                post["title"]!["rendered"] = title;
        }

        public void Add(int id, string title, string content, string modified) => _posts.Add(new JsonObject
        {
            ["id"] = id, ["modified_gmt"] = modified, ["link"] = $"https://miasto.reda.pl/{id}/",
            ["title"] = new JsonObject { ["rendered"] = title }, ["content"] = new JsonObject { ["rendered"] = content },
        });

        private JsonObject Find(int id) => _posts.Single(p => p["id"]!.GetValue<int>() == id);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Add($"{request.Method} {url}");
            if (Offline)
                throw new HttpRequestException("No network");
            return Task.FromResult(url.Contains("/wp-json/") ? Posts(request.RequestUri) : FileAnswer(request, url));
        }

        private HttpResponseMessage Posts(Uri address)
        {
            var query = address.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[1]);
            var (size, page) = (int.Parse(query["per_page"]), int.Parse(query["page"]));
            var pages = (_posts.Count + size - 1) / size;
            if (page > pages)
                return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("") };

            var shown = _posts.OrderByDescending(p => p["modified_gmt"]!.GetValue<string>()).Skip((page - 1) * size).Take(size);
            var body = Body ?? new JsonArray(shown.Select(p => p.DeepClone()).ToArray()).ToJsonString();
            var response = new HttpResponseMessage(Status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            response.Headers.Add("X-WP-TotalPages", pages.ToString());
            return response;
        }

        private HttpResponseMessage FileAnswer(HttpRequestMessage request, string url)
        {
            var address = Redirects.GetValueOrDefault(url, url);
            request.RequestUri = new Uri(address);
            if (!Files.TryGetValue(address, out var file))
                return new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request, Content = new StringContent("", Encoding.UTF8, "text/html") };
            var content = new StringContent(request.Method == HttpMethod.Head ? "" : file.Body);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = content, Headers = { ETag = EntityTagHeaderValue.Parse(file.ETag) } };
        }
    }
}
