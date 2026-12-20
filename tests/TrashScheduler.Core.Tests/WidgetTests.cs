using TrashScheduler.Core;
using TrashScheduler.Core.App;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public class WidgetTests
{
    private static readonly AppSettings Settings = new() { Area = new AreaSelection("1") };

    private static readonly CollectionCalendar Data = new(
        DataWith(new() { ["1"] = [("2026-12-20", [WasteType.Glass]), ("2026-12-21", [WasteType.Mixed, WasteType.Bio])] }, to: "2026-12-31"),
        new AreaSelection("1"));

    private static string Show(CollectionCalendar? calendar, AppSettings settings, string now)
    {
        var content = WidgetContent.Build(calendar, settings, At(now));
        return $"{content.Title} | {string.Join(", ", content.Fields.Select(f => f.Text))}{content.Message}{(content.IsProblem ? "!" : "")}";
    }

    [Theory]
    [InlineData("2026-12-20 00:00", "niedz., 20 grudnia | Szkło")]
    [InlineData("2026-12-20 05:59", "niedz., 20 grudnia | Szkło")]
    [InlineData("2026-12-20 06:00", "pon., 21 grudnia | Bio z kuchni, Zmieszane")]
    [InlineData("2026-12-21 00:00", "pon., 21 grudnia | Bio z kuchni, Zmieszane")] // midnight changes nothing
    [InlineData("2026-12-21 05:59", "pon., 21 grudnia | Bio z kuchni, Zmieszane")]
    [InlineData("2026-12-21 06:00", "wt., 22 grudnia | Brak odbioru")]
    [InlineData("2026-12-31 05:59", "czw., 31 grudnia | Brak odbioru")]
    [InlineData("2026-12-31 06:00", "pt., 1 stycznia | Brak danych!")]
    public void Shows_the_next_collection_day_from_six(string now, string expected) => Assert.Equal(expected, Show(Data, Settings, now));

    [Fact]
    public void Missing_setup_and_missing_data_are_visible()
    {
        Assert.Equal("Odpady Reda | Wybierz rejon w aplikacji!", Show(null, new AppSettings(), "2026-12-20 12:00"));
        Assert.Equal("pon., 21 grudnia | Brak danych!", Show(null, Settings, "2026-12-20 12:00"));
    }

    [Fact]
    public void Test_data_is_marked() =>
        Assert.StartsWith("TEST: pon., 21 grudnia |", Show(Data, Settings with { UseTestData = true }, "2026-12-20 12:00"));

    [Fact]
    public void Uses_the_colours_chosen_by_the_user()
    {
        var settings = Settings with { Colours = new Dictionary<WasteType, string> { [WasteType.Bio] = "#123456" } };

        Assert.Equal(["#123456", "#000000"], WidgetContent.Build(Data, settings, At("2026-12-20 12:00")).Fields.Select(f => f.Colour));
    }

    [Theory]
    [InlineData("2026-12-20 05:59", "2026-12-20 06:00")]
    [InlineData("2026-12-20 06:00", "2026-12-21 06:00")]
    [InlineData("2026-12-31 23:59", "2027-01-01 06:00")]
    [InlineData("2026-03-28 12:00", "2026-03-29 06:00")] // 23-hour day
    [InlineData("2026-10-24 12:00", "2026-10-25 06:00")] // 25-hour day
    public void Changes_at_six(string now, string expected) => Assert.Equal(At(expected), WidgetContent.NextChange(At(now)));
}
