namespace TrashScheduler.Core;

/// <summary>Names are written out here, so they don't depend on the phone's language data.</summary>
public static class PolishText
{
    private static readonly string[] Weekdays =
        ["niedziela", "poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota"];

    private static readonly string[] WeekdayAbbreviations = ["niedz.", "pon.", "wt.", "śr.", "czw.", "pt.", "sob."];

    private static readonly string[] Months =
        ["Styczeń", "Luty", "Marzec", "Kwiecień", "Maj", "Czerwiec", "Lipiec", "Sierpień", "Wrzesień", "Październik", "Listopad", "Grudzień"];

    private static readonly string[] MonthsGenitive =
        ["stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca", "lipca", "sierpnia", "września", "października", "listopada", "grudnia"];

    /// <summary>Monday first, as in the official calendar.</summary>
    public static IReadOnlyList<string> ShortWeekdays { get; } = ["pn", "wt", "śr", "cz", "pt", "so", "nd"];

    public static string Name(WasteType type) => type switch
    {
        WasteType.Bio => "Bio z kuchni",
        WasteType.Large => "Gabaryty",
        WasteType.Paper => "Makulatura",
        WasteType.Green => "Odpady zielone",
        WasteType.Plastic => "Plastik",
        WasteType.Ashes => "Popioły",
        WasteType.Glass => "Szkło",
        WasteType.Mixed => "Zmieszane",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>"Bio z kuchni, Plastik i Zmieszane"</summary>
    public static string Names(IReadOnlyList<WasteType> types) => types.Count switch
    {
        0 => "",
        1 => Name(types[0]),
        _ => string.Join(", ", types.SkipLast(1).Select(Name)) + " i " + Name(types[^1]),
    };

    /// <summary>"niedziela, 20 grudnia"</summary>
    public static string LongDate(DateOnly date) =>
        $"{Weekdays[(int)date.DayOfWeek]}, {date.Day} {MonthsGenitive[date.Month - 1]}";

    /// <summary>"niedz., 20 grudnia"</summary>
    public static string ShortDate(DateOnly date) =>
        $"{WeekdayAbbreviations[(int)date.DayOfWeek]}, {date.Day} {MonthsGenitive[date.Month - 1]}";

    /// <summary>"Grudzień 2026"</summary>
    public static string Month(DateOnly month) => $"{Months[month.Month - 1]} {month.Year}";

    /// <summary>"Dziś", "Pojutrze", "Za 5 dni", "3 dni temu"</summary>
    public static string RelativeDay(DateOnly date, DateOnly today) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "Dziś",
        1 => "Jutro",
        2 => "Pojutrze",
        -1 => "Wczoraj",
        -2 => "Przedwczoraj",
        > 0 and var days => $"Za {days} dni",
        var days => $"{-days} dni temu",
    };

    /// <summary>"Jutro (poniedziałek, 21 grudnia): Szkło"</summary>
    public static string HomeLine(Collection collection, DateOnly today) =>
        $"{RelativeDay(collection.Date, today)} ({LongDate(collection.Date)}): {Names(collection.Types)}";

    /// <summary>Depends on the day it is shown: an evening reminder delayed past midnight must say "today".</summary>
    public static string Notification(Collection collection, DateOnly today) =>
        (collection.Date.DayNumber - today.DayNumber) switch
        {
            0 => $"Odbiór dziś ({LongDate(collection.Date)}): {Names(collection.Types)}",
            1 => $"Wystaw dziś: {Names(collection.Types)} (odbiór jutro, {LongDate(collection.Date)})",
            _ => throw new ArgumentException("Reminders are only for today's or tomorrow's collection.", nameof(collection)),
        };

    public static string DataWarning(DataStatus status, DateOnly today) => status.LastDay is not { } last
        ? "Brak danych na dziś i kolejne dni. Przypomnienia nie będą działać."
        : (last.DayNumber - today.DayNumber) switch
        {
            0 => "Dane kończą się dziś. Sprawdź, czy jest nowy harmonogram.",
            1 => $"Dane kończą się jutro ({LongDate(last)}). Sprawdź, czy jest nowy harmonogram.",
            var days => $"Dane kończą się za {days} dni ({LongDate(last)}). Sprawdź, czy jest nowy harmonogram.",
        };
}
