using TrashScheduler.Core;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public class HomeScreenTests
{
    private static readonly CollectionCalendar Busy = Calendar(
        ("2026-12-10", [WasteType.Bio]), ("2026-12-17", [WasteType.Large]),
        ("2026-12-20", [WasteType.Mixed, WasteType.Plastic]), ("2026-12-21", [WasteType.Glass]),
        ("2026-12-22", [WasteType.Paper]), ("2026-12-25", [WasteType.Bio]), ("2026-12-26", [WasteType.Bio]),
        ("2026-12-27", [WasteType.Bio]), ("2026-12-28", [WasteType.Bio]), ("2026-12-29", [WasteType.Bio]));

    private static string Show(CollectionCalendar calendar, string now) =>
        string.Join(" ", HomeScreen.Build(calendar, At(now)).Select(i => $"{i.Collection.Date.Day}{i.Priority.ToString()[0]}"));

    [Theory]
    [InlineData("2026-12-20 00:00", "17T 20P 21S 22T 25T 26T 27T 28T")]
    [InlineData("2026-12-20 05:59", "17T 20P 21S 22T 25T 26T 27T 28T")]
    [InlineData("2026-12-20 06:00", "17T 20S 21P 22S 25T 26T 27T 28T")]
    [InlineData("2026-12-20 23:59", "17T 20S 21P 22S 25T 26T 27T 28T")]
    [InlineData("2026-12-21 00:00", "20T 21P 22S 25T 26T 27T 28T 29T")]
    public void Priorities_change_at_six_and_days_at_midnight(string now, string expected) => Assert.Equal(expected, Show(Busy, now));

    [Fact]
    public void Missing_collections_are_not_shown()
    {
        Assert.Equal("25S", Show(Calendar(("2026-12-25", [WasteType.Bio])), "2026-12-20 12:00"));
        Assert.Equal("17T", Show(Calendar(("2026-12-17", [WasteType.Bio])), "2026-12-20 12:00"));
        Assert.Equal("", Show(Calendar(), "2026-12-20 12:00"));
    }

    [Theory]
    [InlineData("2026-12-20 05:59", "2026-12-20 06:00")]
    [InlineData("2026-12-20 06:00", "2026-12-21 00:00")]
    [InlineData("2026-12-31 23:59", "2027-01-01 00:00")]
    [InlineData("2026-03-29 00:30", "2026-03-29 06:00")]
    public void The_screen_refreshes_at_six_and_midnight(string now, string expected) =>
        Assert.Equal(At(expected), HomeScreen.NextRefresh(At(now)));

    [Fact]
    public void Lines_read_as_agreed()
    {
        var today = Day("2026-12-20");
        string Line(string date) => PolishText.HomeLine(Busy.On(Day(date))!, today);

        Assert.Equal("3 dni temu (czwartek, 17 grudnia): Gabaryty", Line("2026-12-17"));
        Assert.Equal("Dziś (niedziela, 20 grudnia): Plastik i Zmieszane", Line("2026-12-20"));
        Assert.Equal("Jutro (poniedziałek, 21 grudnia): Szkło", Line("2026-12-21"));
        Assert.Equal("Pojutrze (wtorek, 22 grudnia): Makulatura", Line("2026-12-22"));
        Assert.Equal("Za 5 dni (piątek, 25 grudnia): Bio z kuchni", Line("2026-12-25"));
    }

    [Fact]
    public void Notifications_read_as_agreed()
    {
        var collection = Calendar(("2026-12-21", [WasteType.Mixed, WasteType.Plastic])).On(Day("2026-12-21"))!;

        Assert.Equal("Wystaw dziś: Plastik i Zmieszane (odbiór jutro, poniedziałek, 21 grudnia)", PolishText.Notification(collection, Day("2026-12-20")));
        Assert.Equal("Odbiór dziś (poniedziałek, 21 grudnia): Plastik i Zmieszane", PolishText.Notification(collection, Day("2026-12-21")));
    }

    [Fact]
    public void Four_types_are_listed_with_commas() =>
        Assert.Equal("Bio z kuchni, Makulatura, Szkło i Zmieszane", PolishText.Names([WasteType.Bio, WasteType.Paper, WasteType.Glass, WasteType.Mixed]));

    [Fact]
    public void Yesterday_and_the_day_before_have_their_own_words()
    {
        Assert.Equal("Wczoraj", PolishText.RelativeDay(Day("2026-12-31"), Day("2027-01-01")));
        Assert.Equal("Przedwczoraj", PolishText.RelativeDay(Day("2026-12-30"), Day("2027-01-01")));
    }

    [Fact]
    public void Holidays_match_the_red_days_in_the_official_2026_calendar()
    {
        var redWeekdays = Enumerable.Range(0, 365)
            .Select(Day("2026-01-01").AddDays)
            .Where(d => d.DayOfWeek != DayOfWeek.Sunday && PolishHolidays.IsHoliday(d))
            .Select(d => d.ToString("MM-dd"));

        Assert.Equal(["01-01", "01-06", "04-06", "05-01", "06-04", "08-15", "11-11", "12-24", "12-25", "12-26"], redWeekdays);
    }

    [Theory]
    [InlineData("2024-12-24", false)]
    [InlineData("2025-12-24", true)]
    [InlineData("2027-03-29", true)]
    [InlineData("2027-05-27", true)]
    public void Holidays_in_other_years(string date, bool holiday) => Assert.Equal(holiday, PolishHolidays.IsHoliday(Day(date)));

    [Theory]
    [InlineData(2024, "2024-03-31")]
    [InlineData(2025, "2025-04-20")]
    [InlineData(2026, "2026-04-05")]
    [InlineData(2027, "2027-03-28")]
    [InlineData(2038, "2038-04-25")]
    public void Easter(int year, string expected) => Assert.Equal(Day(expected), PolishHolidays.EasterSunday(year));
}
