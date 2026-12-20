namespace TrashScheduler.Core;

public static class PolishHolidays
{
    public static bool IsHoliday(DateOnly date)
    {
        var fixedHoliday = (date.Month, date.Day) switch
        {
            (1, 1) or (1, 6) or (5, 1) or (5, 3) or (8, 15) or (11, 1) or (11, 11) or (12, 25) or (12, 26) => true,
            (12, 24) => date.Year >= 2025,
            _ => false,
        };
        // Easter Sunday and Monday, Pentecost, Corpus Christi
        return fixedHoliday || (date.DayNumber - EasterSunday(date.Year).DayNumber) is 0 or 1 or 49 or 60;
    }

    /// <summary>Anonymous Gregorian algorithm.</summary>
    public static DateOnly EasterSunday(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100;
        int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int n = h + l - 7 * m + 114;
        return new DateOnly(year, n / 31, n % 31 + 1);
    }
}
