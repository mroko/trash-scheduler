namespace TrashScheduler.Core;

/// <summary>Free means a Sunday or a public holiday.</summary>
public enum DayKind { Working, Saturday, Free }

/// <param name="HasData">False means the schedule for that day is unknown.</param>
public sealed record CalendarDay(DateOnly Date, DayKind Kind, IReadOnlyList<WasteType> Types, bool HasData, bool IsToday);

/// <summary>One page of the calendar; weeks start on Monday.</summary>
/// <param name="Month">The first day of the month.</param>
public sealed record MonthCalendar(DateOnly Month, IReadOnlyList<CalendarDay> Days)
{
    public const int MaxWeeks = 6;

    /// <summary>Empty places before the first day.</summary>
    public int LeadingBlanks => ((int)Month.DayOfWeek + 6) % 7;

    public bool HasNoData => Days.All(d => !d.HasData);

    public bool HasGaps => !HasNoData && Days.Any(d => !d.HasData);

    /// <param name="month">Any day of the month.</param>
    public static MonthCalendar Build(CollectionCalendar calendar, DateOnly month, DateOnly today)
    {
        var first = FirstDay(month);
        var days = Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month))
            .Select(first.AddDays)
            .Select(d => new CalendarDay(d, Kind(d), calendar.On(d)?.Types ?? [], calendar.HasData(d), d == today))
            .ToList();
        return new MonthCalendar(first, days);
    }

    public static DateOnly FirstDay(DateOnly date) => new(date.Year, date.Month, 1);

    private static DayKind Kind(DateOnly date) =>
        date.DayOfWeek == DayOfWeek.Sunday || PolishHolidays.IsHoliday(date) ? DayKind.Free
        : date.DayOfWeek == DayOfWeek.Saturday ? DayKind.Saturday
        : DayKind.Working;
}
