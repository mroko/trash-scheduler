using System.Globalization;
using System.Text;

namespace TrashScheduler.Core.App;

public static class Setup
{
    /// <summary>Streets containing the typed text. Polish letters may be typed without their marks.</summary>
    public static IReadOnlyList<string> FindStreets(ScheduleData data, string typed, int count)
    {
        var text = Simplify(typed);
        return text.Length == 0
            ? []
            : data.Streets.Select(s => s.Name)
                .Select(name => (Name: name, Position: (" " + Simplify(name)).IndexOf(" " + text, StringComparison.Ordinal), Simple: Simplify(name)))
                .Where(s => s.Position >= 0 || s.Simple.Contains(text, StringComparison.Ordinal))
                .OrderBy(s => s.Simple == text ? 0 : s.Position >= 0 ? 1 : 2)
                .Select(s => s.Name)
                .Take(count)
                .ToList();
    }

    /// <summary>Names of the streets in an area today, as a hint when picking it by hand.</summary>
    public static string StreetHint(ScheduleData data, string area, DateOnly today) =>
        string.Join(", ", data.Streets
            .Select(s => (s.Name, Current: s.Assignments.Where(a => a.Area == area && a.IsValidOn(today)).ToList()))
            .Where(s => s.Current.Count > 0)
            .Select(s => s.Current.Any(a => a.Numbers is not null) ? s.Name + " (część)" : s.Name));

    /// <summary>What has to be corrected before saving, or null.</summary>
    public static string? Problem(AreaSelection? area, ReminderSettings reminders)
    {
        if (area is null)
            return "Wybierz rejon albo znajdź go po adresie.";
        if (!reminders.Enabled)
            return null;
        if (!ReminderSettings.IsTimeAllowed(reminders.Day, reminders.Time))
        {
            return reminders.Day == ReminderDay.DayBefore
                ? "Dzień przed odbiorem wybierz godzinę od 06:00 do 23:59."
                : "W dniu odbioru wybierz godzinę od 00:00 do 05:59.";
        }

        return reminders.Types.Count == 0 ? "Wybierz co najmniej jeden rodzaj odpadów." : null;
    }

    private static string Simplify(string text)
    {
        var letters = text.Trim().ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letters);
    }
}
