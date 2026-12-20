namespace TrashScheduler.Core;

public enum DataLevel { Ok, EndingSoon, EndingVerySoon, Ended }

/// <summary>
/// How long the schedule lasts. Notify when the level is not Ok and the value differs from the last one
/// notified; that gives one notification per level and starts over when new data arrives.
/// </summary>
/// <param name="LastDay">Last day of unbroken data; null when the level is Ok or Ended.</param>
public sealed record DataStatus(DataLevel Level, DateOnly? LastDay)
{
    public const int SoonDays = 14;
    public const int VerySoonDays = 3;

    public static DataStatus Check(CollectionCalendar calendar, DateOnly today)
    {
        if (!calendar.HasData(today))
            return new DataStatus(DataLevel.Ended, null);

        // Nothing beyond SoonDays changes the result, so there is no need to look further
        var last = today;
        while (last.DayNumber - today.DayNumber <= SoonDays && calendar.HasData(last.AddDays(1)))
            last = last.AddDays(1);

        return (last.DayNumber - today.DayNumber) switch
        {
            <= VerySoonDays => new DataStatus(DataLevel.EndingVerySoon, last),
            <= SoonDays => new DataStatus(DataLevel.EndingSoon, last),
            _ => new DataStatus(DataLevel.Ok, null),
        };
    }
}
