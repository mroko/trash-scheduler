using TrashScheduler.Core;
using TrashScheduler.Parser;

namespace TrashScheduler.Parser.Tests;

public class ScheduleBuilderTests
{
    private static readonly string[] Teryt =
        ["12-go Marca", "Aleja Jana Pawła II", "Fryderyka Chopina", "Leśna", "Polna", "Pucka", "Płk. Stanisława Dąbka", "Wojciecha Kilara", "ks. Albina Potrackiego", "Św. Wojciecha"];

    private static readonly StreetRules Rules = new(new Dictionary<string, string>(),
        [new NumberRule("Pucka (od 2, 4 do 10)", "Pucka", [new NumberRange { Parity = Parity.Even, To = HouseNumber.Parse("10") }])]);

    private readonly List<string> _warnings = [];

    private static DateOnly Day(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd");

    private static SourceMonth Month(string area, string firstDay, string streets = "", string source = "file", params (string Date, WasteType Type)[] days) =>
        new(area, Day(firstDay), days.ToDictionary(d => Day(d.Date), d => (IReadOnlyList<WasteType>)[d.Type]), streets, source);

    private ScheduleData Build(SourceMonth[] months, params Override[] overrides) =>
        new ScheduleBuilder(new StreetCatalog(Teryt, Rules.Aliases), Rules, overrides, _warnings.Add).Build(months, DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData("12 Marca", "12-go Marca")]
    [InlineData("Chopina", "Fryderyka Chopina")]
    [InlineData("ks. A. Potrackiego", "ks. Albina Potrackiego")]
    [InlineData("Płk. Dąbka", "Płk. Stanisława Dąbka")]
    [InlineData("Św.Wojciecha", "Św. Wojciecha")]
    [InlineData("Aleja Jana Pawła II", "Aleja Jana Pawła II")]
    [InlineData("Wojciecha", null)]
    [InlineData("Nieznana", null)]
    [InlineData("ks.", null)]
    public void City_spelling_is_matched_to_teryt(string city, string? official) =>
        Assert.Equal(official, new StreetCatalog(Teryt, Rules.Aliases).Match(city));

    [Fact]
    public void An_alias_wins_and_must_point_to_a_real_street()
    {
        Assert.Equal("Polna", new StreetCatalog(Teryt, new Dictionary<string, string> { ["Plna"] = "Polna" }).Match("Plna"));
        Assert.Throws<ParserException>(() => new StreetCatalog(Teryt, new Dictionary<string, string> { ["Plna"] = "Poolna" }));
    }

    [Fact]
    public void The_same_month_may_come_from_two_files_if_they_agree()
    {
        var a = Month("1", "2026-04-01", "Polna, Leśna", "a", ("2026-04-02", WasteType.Bio));

        var data = Build([a, a with { StreetText = "Leśna,  Polna", Source = "b" }]);

        Assert.Single(data.Collections["1"]);
    }

    [Fact]
    public void Contradicting_files_are_an_error_that_names_the_difference()
    {
        var a = Month("1", "2026-04-01", "Polna", "a.xlsx", ("2026-04-02", WasteType.Bio));
        var b = Month("1", "2026-04-01", "Polna, Leśna", "b.pdf", ("2026-04-03", WasteType.Bio));

        var message = Assert.Throws<ParserException>(() => Build([a, b])).Message;

        Assert.Contains("a.xlsx", message);
        Assert.Contains("2026-04-02: Bio z kuchni / nothing", message);
        Assert.Contains("2026-04-03: nothing / Bio z kuchni", message);
        Assert.Contains("street only in the second: Leśna", message);
    }

    [Fact]
    public void A_new_number_rule_stops_until_it_is_reviewed()
    {
        Assert.Contains("Pucka (od 2 do 12)", Assert.Throws<ParserException>(() => Build([Month("1", "2026-04-01", "Polna, Pucka (od 2 do 12)")])).Message);

        // A longer text must not match a rule that it merely begins with
        Assert.Throws<ParserException>(() => Build([Month("1", "2026-04-01", "Pucka (od 2, 4 do 10) i 12")]));
    }

    [Fact]
    public void Known_rules_and_street_names_with_digits_are_accepted()
    {
        var data = Build([Month("1", "2026-04-01", "12 Marca, Pucka (od 2, 4 do 10), Polna")]);

        Assert.Equal(["12-go Marca", "Polna", "Pucka"], data.Streets.Where(s => s.Assignments.Count > 0).Select(s => s.Name));
        Assert.Equal("1", AddressLookup.FindArea(data, "Pucka", HouseNumber.Parse("8"), Day("2026-04-01")));
        Assert.Null(AddressLookup.FindArea(data, "Pucka", HouseNumber.Parse("12"), Day("2026-04-01")));
        Assert.Empty(_warnings);
    }

    [Fact]
    public void A_street_moving_between_areas_gets_dates()
    {
        var data = Build(
        [
            Month("1", "2026-04-01", "Polna, Leśna"), Month("2", "2026-04-01"),
            Month("1", "2026-05-01", "Leśna"), Month("2", "2026-05-01", "Polna"),
            Month("1", "2026-06-01", "Leśna"), Month("2", "2026-06-01", "Polna"),
        ]);

        var polna = data.Streets.Single(s => s.Name == "Polna").Assignments;
        Assert.Equal([("1", Day("2026-04-01"), (DateOnly?)Day("2026-04-30")), ("2", Day("2026-05-01"), null)], polna.Select(a => (a.Area, a.ValidFrom, a.ValidTo)));
        Assert.Null(Assert.Single(data.Streets.Single(s => s.Name == "Leśna").Assignments).ValidTo);
    }

    [Fact]
    public void A_street_in_two_areas_is_skipped_only_while_the_conflict_lasts()
    {
        var data = Build(
        [
            Month("1", "2026-04-01", "Polna"), Month("2", "2026-04-01", "Leśna"),
            Month("1", "2026-05-01", "Polna"), Month("2", "2026-05-01", "Leśna, Polna"),
        ]);

        Assert.Equal("1", AddressLookup.FindArea(data, "Polna", null, Day("2026-04-30")));
        Assert.Null(AddressLookup.FindArea(data, "Polna", null, Day("2026-05-01")));
        Assert.Contains("Polna is listed in areas 1 and 2", Assert.Single(_warnings));
    }

    [Fact]
    public void A_gap_between_periods_stays_visible()
    {
        var data = Build([Month("1", "2026-04-01"), Month("1", "2026-06-01")]);

        Assert.Equal([new DateRange(Day("2026-04-01"), Day("2026-04-30")), new DateRange(Day("2026-06-01"), Day("2026-06-30"))], data.Coverage["1"]);
    }

    [Fact]
    public void Overrides_replace_remove_and_add_days()
    {
        var month = Month("1", "2026-04-01", "", "file", ("2026-04-02", WasteType.Bio), ("2026-04-03", WasteType.Bio));

        var data = Build([month],
            new Override("1", Day("2026-04-02"), [WasteType.Mixed, WasteType.Glass], "changed"),
            new Override("1", Day("2026-04-03"), [], "moved away"),
            new Override("1", Day("2026-04-04"), [WasteType.Bio], "moved here"));

        Assert.Equal(["2026-04-02 Glass Mixed", "2026-04-04 Bio"], data.Collections["1"].Select(d => $"{d.Key:yyyy-MM-dd} {string.Join(" ", d.Value)}"));
        Assert.Empty(_warnings);
    }

    [Fact]
    public void Mistakes_in_overrides_are_reported()
    {
        var month = Month("1", "2026-04-01", "", "file", ("2026-04-02", WasteType.Bio));
        string Error(params Override[] overrides) => Assert.Throws<ParserException>(() => Build([month], overrides)).Message;

        Assert.Contains("unknown area", Error(new Override("7", Day("2026-04-02"), [], "")));
        Assert.Contains("outside", Error(new Override("1", Day("2026-05-02"), [], "")));
        Assert.Contains("twice", Error(new Override("1", Day("2026-04-02"), [], ""), new Override("1", Day("2026-04-02"), [WasteType.Glass], "")));

        Build([month], new Override("1", Day("2026-04-02"), [WasteType.Bio], ""));
        Assert.Contains("changes nothing", Assert.Single(_warnings));
    }

    [Fact]
    public void The_overrides_file_accepts_comments_but_not_typos()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid()}.json");
        try
        {
            File.WriteAllText(path, """[ /* Wigilia */ { "area": "5", "date": "2025-12-24", "types": ["ashes"], "note": "x" }, ]""");
            Assert.Equal([WasteType.Ashes], Assert.Single(HandFiles.Read<IReadOnlyList<Override>>(path)).Types);

            File.WriteAllText(path, """[ { "area": "5", "date": "2025-12-24", "type": ["ashes"], "note": "x" } ]""");
            Assert.Throws<ParserException>(() => HandFiles.Read<IReadOnlyList<Override>>(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Differences_are_described_for_review()
    {
        var old = Build([Month("1", "2026-04-01", "Polna", "file", ("2026-04-02", WasteType.Bio))]);
        var current = Build([Month("1", "2026-04-01", "Leśna", "file", ("2026-04-03", WasteType.Bio))]);

        Assert.Equal(
            ["Rejon 1: 2 days change", "  2026-04-02: Bio z kuchni -> nothing", "  2026-04-03: nothing -> Bio z kuchni", "Streets: 2 change: Leśna, Polna"],
            ScheduleDiff.Describe(old, current));
        Assert.True(ScheduleDiff.SameContent(old, old with { GeneratedAt = DateTimeOffset.UtcNow }));
        Assert.False(ScheduleDiff.SameContent(old, current));
    }

    [Fact]
    public void Images_are_rejected_alone_and_skipped_in_a_folder()
    {
        var sources = Repository.Find(AppContext.BaseDirectory).Sources;

        Assert.Contains("overrides.json", Assert.Throws<ParserException>(() => SourceFiles.Read(Path.Combine(sources, "Rejon-1.jpg"), _warnings.Add)).Message);
        Assert.NotEmpty(SourceFiles.Read(sources, _warnings.Add));
        Assert.Contains(_warnings, w => w.StartsWith("Rejon-1.jpg"));
    }
}
