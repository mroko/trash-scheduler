namespace TrashScheduler.Parser;

/// <summary>Proves that the calendar grid was understood: all days are there and under the right weekday.</summary>
public static class MonthCheck
{
    /// <param name="days">Day numbers with their weekday column, Monday = 0, in reading order.</param>
    public static void Verify(DateOnly firstDay, IReadOnlyList<(int Day, int Column)> days, string where)
    {
        var expected = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        if (!days.Select(d => d.Day).SequenceEqual(Enumerable.Range(1, expected)))
            throw new ParserException($"{where}: expected days 1-{expected}, found {string.Join(" ", days.Select(d => d.Day))}.");

        foreach (var (day, column) in days)
        {
            var actual = ((int)firstDay.AddDays(day - 1).DayOfWeek + 6) % 7;
            if (column != actual)
                throw new ParserException($"{where}: day {day} is under {CityText.Weekdays[column]}, but it is {CityText.Weekdays[actual]}.");
        }
    }
}
