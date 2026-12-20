namespace TrashScheduler.Core.App;

/// <summary>One coloured field with the name of a waste type.</summary>
public sealed record WidgetField(string Text, string Colour);

/// <summary>
/// What the home-screen widget shows. It changes only at 6:00, so it never says "today" or "tomorrow",
/// which would be wrong after midnight.
/// </summary>
/// <param name="Message">Shown instead of the fields when there are none.</param>
/// <param name="IsProblem">The message needs the user's attention.</param>
public sealed record WidgetContent(string Title, IReadOnlyList<WidgetField> Fields, string Message, bool IsProblem)
{
    /// <param name="calendar">Null before setup or the first download.</param>
    public static WidgetContent Build(CollectionCalendar? calendar, AppSettings settings, DateTimeOffset now)
    {
        if (settings.Area is null)
            return new WidgetContent("Odpady Reda", [], "Wybierz rejon w aplikacji", true);

        var day = NextDay(now);
        var title = (settings.UseTestData ? "TEST: " : "") + PolishText.ShortDate(day);
        if (calendar is null || !calendar.HasData(day))
            return new WidgetContent(title, [], "Brak danych", true);
        if (calendar.On(day) is not { } collection)
            return new WidgetContent(title, [], "Brak odbioru", false);
        return new WidgetContent(title, collection.Types.Select(t => new WidgetField(PolishText.Name(t), WasteColours.Of(settings.Colours, t))).ToList(), "", false);
    }

    /// <summary>The next 6:00.</summary>
    public static DateTimeOffset NextChange(DateTimeOffset now) => RedaTime.ToInstant(NextDay(now), RedaTime.CollectionStart);

    /// <summary>The first day whose collection has not started yet.</summary>
    private static DateOnly NextDay(DateTimeOffset now)
    {
        var local = RedaTime.ToLocal(now);
        var today = DateOnly.FromDateTime(local);
        return TimeOnly.FromDateTime(local) < RedaTime.CollectionStart ? today : today.AddDays(1);
    }
}
