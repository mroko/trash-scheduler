using TrashScheduler.Core;
using TrashScheduler.Core.App;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public class MonthCalendarTests
{
    private static readonly DateOnly Today = Day("2026-12-20");

    private static CollectionCalendar DataUntil(string lastDay) =>
        new(DataWith(new() { ["1"] = [("2026-12-29", [WasteType.Mixed, WasteType.Bio])] }, to: lastDay), new AreaSelection("1"));

    private static string Numbers(MonthCalendar month, Func<CalendarDay, bool> which) =>
        string.Join(" ", month.Days.Where(which).Select(d => d.Date.Day));

    [Theory]
    [InlineData("2026-12-20", 1, 31)] // starts on Tuesday
    [InlineData("2026-03-31", 6, 31)] // starts on Sunday, needs six weeks
    [InlineData("2027-02-10", 0, 28)] // starts on Monday
    [InlineData("2028-02-29", 1, 29)]
    public void Weeks_start_on_Monday(string date, int blanks, int days)
    {
        var month = MonthCalendar.Build(DataUntil("2028-12-31"), Day(date), Today);

        Assert.Equal(blanks, month.LeadingBlanks);
        Assert.Equal(days, month.Days.Count);
        Assert.True(blanks + days <= 7 * MonthCalendar.MaxWeeks);
    }

    [Fact]
    public void Saturdays_holidays_and_today_are_marked()
    {
        var month = MonthCalendar.Build(DataUntil("2026-12-31"), Today, Today);

        // 26 December is a Saturday, but the holiday wins
        Assert.Equal("5 12 19", Numbers(month, d => d.Kind == DayKind.Saturday));
        Assert.Equal("6 13 20 24 25 26 27", Numbers(month, d => d.Kind == DayKind.Free));
        Assert.Equal("20", Numbers(month, d => d.IsToday));
        Assert.Equal("", Numbers(MonthCalendar.Build(DataUntil("2026-12-31"), Day("2026-11-20"), Today), d => d.IsToday));
    }

    [Fact]
    public void Collections_are_in_display_order()
    {
        var month = MonthCalendar.Build(DataUntil("2026-12-31"), Today, Today);

        Assert.Equal("29", Numbers(month, d => d.Types.Count > 0));
        Assert.Equal([WasteType.Bio, WasteType.Mixed], month.Days[28].Types);
    }

    [Fact]
    public void Unknown_days_differ_from_days_without_a_collection()
    {
        var full = MonthCalendar.Build(DataUntil("2026-12-31"), Today, Today);
        var partial = MonthCalendar.Build(DataUntil("2026-12-29"), Today, Today);
        var empty = MonthCalendar.Build(DataUntil("2026-12-31"), Day("2027-01-01"), Today);

        Assert.Equal((false, false), (full.HasNoData, full.HasGaps));
        Assert.Equal((false, true), (partial.HasNoData, partial.HasGaps));
        Assert.Equal("30 31", Numbers(partial, d => !d.HasData));
        Assert.Equal((true, false), (empty.HasNoData, empty.HasGaps));
    }

    [Fact]
    public void Months_are_named_in_Polish()
    {
        Assert.Equal("Grudzień 2026", PolishText.Month(Today));
        Assert.Equal("Styczeń 2027", PolishText.Month(Day("2027-01-01")));
    }

    [Theory]
    [InlineData(WasteType.Mixed, "#FFFFFF")]
    [InlineData(WasteType.Large, "#FFFFFF")]
    [InlineData(WasteType.Bio, "#000000")]
    [InlineData(WasteType.Paper, "#000000")]
    [InlineData(WasteType.Green, "#000000")]
    [InlineData(WasteType.Plastic, "#000000")]
    [InlineData(WasteType.Ashes, "#000000")]
    [InlineData(WasteType.Glass, "#000000")]
    public void Text_colour_is_the_one_used_in_the_official_calendar(WasteType type, string expected) =>
        Assert.Equal(expected, WasteColours.TextOn(WasteColours.Default[type]));

    [Fact]
    public void Text_is_always_readable()
    {
        // 4.5 is the usual accessibility limit for normal text
        for (var rgb = 0; rgb <= 0xFFFFFF; rgb += 0x010307)
        {
            var colour = $"#{rgb:X6}";
            Assert.True(WasteColours.Contrast(colour, WasteColours.TextOn(colour)) >= 4.5, colour);
        }
    }

    [Fact]
    public void A_colour_missing_from_the_settings_is_the_default_one()
    {
        var colours = new Dictionary<WasteType, string> { [WasteType.Bio] = "#123456" };

        Assert.Equal("#123456", WasteColours.Of(colours, WasteType.Bio));
        Assert.Equal("#000000", WasteColours.Of(colours, WasteType.Mixed));
    }
}
