namespace TrashScheduler.Core;

public static class AddressLookup
{
    /// <summary>The single area for the address on that day, or null when there is none or more than one.</summary>
    public static string? FindArea(ScheduleData data, string street, HouseNumber? number, DateOnly date) =>
        data.Streets.FirstOrDefault(s => string.Equals(s.Name, street, StringComparison.OrdinalIgnoreCase)) is { } found
            ? FindArea(found, number, date)
            : null;

    internal static string? FindArea(Street street, HouseNumber? number, DateOnly date)
    {
        var areas = street.Assignments
            .Where(a => a.IsValidOn(date))
            .Where(a => a.Numbers is null || (number is { } n && a.Numbers.Any(r => r.Contains(n))))
            .Select(a => a.Area)
            .Distinct()
            .Take(2)
            .ToList();
        return areas.Count == 1 ? areas[0] : null;
    }
}

/// <summary>
/// The user's choice. Without a street the area was picked by hand. With a street the area is looked up
/// for every date, and <paramref name="AreaId"/> is the last known area, used when the lookup finds nothing.
/// </summary>
public sealed record AreaSelection(string AreaId, string? Street = null, HouseNumber? Number = null)
{
    /// <summary>True when the address no longer matches the data and the user should check the area.</summary>
    public bool NeedsAttention(ScheduleData data, DateOnly date) =>
        Street is not null && AddressLookup.FindArea(data, Street, Number, date) is null;
}
