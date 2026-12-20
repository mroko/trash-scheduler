using TrashScheduler.Core;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public class ReminderTests
{
    private static ReminderSettings DayBefore(int hour, int minute = 0) =>
        ReminderSettings.Default with { Time = new TimeOnly(hour, minute) };

    private static ReminderSettings SameDay(int hour, int minute = 0) =>
        ReminderSettings.Default with { Day = ReminderDay.SameDay, Time = new TimeOnly(hour, minute) };

    [Theory]
    [InlineData(ReminderDay.DayBefore, "05:59", false)]
    [InlineData(ReminderDay.DayBefore, "06:00", true)]
    [InlineData(ReminderDay.DayBefore, "23:59", true)]
    [InlineData(ReminderDay.SameDay, "00:00", true)]
    [InlineData(ReminderDay.SameDay, "05:59", true)]
    [InlineData(ReminderDay.SameDay, "06:00", false)]
    public void Only_the_agreed_times_are_allowed(ReminderDay day, string time, bool allowed) =>
        Assert.Equal(allowed, ReminderSettings.IsTimeAllowed(day, TimeOnly.ParseExact(time, "HH:mm")));

    [Fact]
    public void Upcoming_reminders_cross_the_year_end_and_skip_the_past()
    {
        var calendar = Calendar(
            ("2026-12-31", [WasteType.Bio]), ("2027-01-01", [WasteType.Glass]), ("2027-01-05", [WasteType.Mixed]));

        var reminders = ReminderPlanner.Upcoming(calendar, DayBefore(19), At("2026-12-30 19:00"), 14);

        Assert.Equal([At("2026-12-31 19:00"), At("2027-01-04 19:00")], reminders.Select(r => r.FireAt));
        Assert.Single(ReminderPlanner.Upcoming(calendar, DayBefore(19), At("2026-12-30 19:00"), 1));
    }

    [Fact]
    public void Only_selected_waste_types_are_reminded()
    {
        var calendar = Calendar(("2026-12-21", [WasteType.Glass]), ("2026-12-22", [WasteType.Mixed, WasteType.Plastic]));
        var settings = DayBefore(19) with { Types = new HashSet<WasteType> { WasteType.Mixed } };

        var reminder = Assert.Single(ReminderPlanner.Upcoming(calendar, settings, At("2026-12-20 12:00"), 14));

        Assert.Equal([WasteType.Mixed], reminder.Collection.Types);
        Assert.Empty(ReminderPlanner.Upcoming(calendar, settings with { Enabled = false }, At("2026-12-20 12:00"), 14));
    }

    [Theory]
    [InlineData("2026-12-20 18:59", false)]
    [InlineData("2026-12-20 19:00", true)]
    [InlineData("2026-12-21 00:30", true)]
    [InlineData("2026-12-21 05:59", true)]
    [InlineData("2026-12-21 06:00", false)]
    public void A_missed_reminder_is_due_until_collection_starts(string now, bool due) =>
        Assert.Equal(due, ReminderPlanner.Due(Calendar(("2026-12-21", [WasteType.Glass])), DayBefore(19), At(now)) is not null);

    [Fact]
    public void There_is_never_more_than_one_due_reminder()
    {
        var calendar = Calendar(("2026-12-21", [WasteType.Glass]), ("2026-12-22", [WasteType.Mixed]));

        // At 6:00 sharp the first collection has started and the earliest allowed reminder for the next one fires
        Assert.Equal(Day("2026-12-21"), ReminderPlanner.Due(calendar, DayBefore(6), At("2026-12-21 05:59"))!.Collection.Date);
        Assert.Equal(Day("2026-12-22"), ReminderPlanner.Due(calendar, DayBefore(6), At("2026-12-21 06:00"))!.Collection.Date);
    }

    [Fact]
    public void The_local_time_stays_the_same_across_clock_changes()
    {
        var calendar = Calendar(("2026-03-29", [WasteType.Bio]), ("2026-03-30", [WasteType.Bio]), ("2026-10-25", [WasteType.Bio]), ("2026-10-26", [WasteType.Bio]));

        var utc = ReminderPlanner.Upcoming(calendar, DayBefore(19), At("2026-03-01 00:00"), 14).Select(r => r.FireAt.UtcDateTime.Hour);

        Assert.Equal([18, 17, 17, 18], utc);
    }

    [Fact]
    public void A_time_skipped_in_spring_fires_right_after_the_change()
    {
        // 29 March 2026: 02:00 becomes 03:00
        var reminder = Assert.Single(ReminderPlanner.Upcoming(Calendar(("2026-03-29", [WasteType.Bio])), SameDay(2, 30), At("2026-03-28 12:00"), 14));

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 0, 0, TimeSpan.Zero), reminder.FireAt);
    }

    [Fact]
    public void A_time_repeated_in_autumn_fires_once_at_the_first_occurrence()
    {
        // 25 October 2026: 03:00 becomes 02:00
        var reminder = Assert.Single(ReminderPlanner.Upcoming(Calendar(("2026-10-25", [WasteType.Bio])), SameDay(2, 30), At("2026-10-24 12:00"), 14));

        Assert.Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), reminder.FireAt);
    }

    [Theory]
    [InlineData("2026-01-01", DataLevel.Ended)]
    [InlineData("2026-04-01", DataLevel.Ok)]
    [InlineData("2026-12-16", DataLevel.Ok)]
    [InlineData("2026-12-17", DataLevel.EndingSoon)]
    [InlineData("2026-12-27", DataLevel.EndingSoon)]
    [InlineData("2026-12-28", DataLevel.EndingVerySoon)]
    [InlineData("2026-12-31", DataLevel.EndingVerySoon)]
    [InlineData("2027-01-01", DataLevel.Ended)]
    public void Data_running_out_is_noticed_at_14_and_3_days(string today, DataLevel level)
    {
        var data = DataWith(new() { ["1"] = [] }, from: "2026-04-01", to: "2026-12-31");

        Assert.Equal(level, DataStatus.Check(new CollectionCalendar(data, new AreaSelection("1")), Day(today)).Level);
    }

    [Fact]
    public void Neighbouring_periods_count_as_unbroken_data()
    {
        var calendar = new CollectionCalendar(Data, new AreaSelection("1"));

        Assert.Equal(DataLevel.Ok, DataStatus.Check(calendar, Day("2026-03-30")).Level);
        Assert.Equal(new DataStatus(DataLevel.EndingSoon, Day("2026-12-31")), DataStatus.Check(calendar, Day("2026-12-20")));
    }
}
