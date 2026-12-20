namespace TrashScheduler.Core;

/// <summary>All schedule times are local times in Reda, wherever the phone is.</summary>
public static class RedaTime
{
    /// <summary>Bins must be out by this time on the collection day.</summary>
    public static readonly TimeOnly CollectionStart = new(6, 0);

    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static DateTime ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).DateTime;

    /// <summary>
    /// A time skipped by the spring clock change becomes the first moment after the change.
    /// A time repeated in autumn means the first of the two.
    /// </summary>
    public static DateTimeOffset ToInstant(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        while (Zone.IsInvalidTime(local))
            local = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0).AddMinutes(1);

        var offset = Zone.IsAmbiguousTime(local) ? Zone.GetAmbiguousTimeOffsets(local).Max() : Zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}
