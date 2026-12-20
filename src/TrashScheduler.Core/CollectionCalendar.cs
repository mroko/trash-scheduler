namespace TrashScheduler.Core;

public sealed record Collection(DateOnly Date, IReadOnlyList<WasteType> Types);

/// <summary>The schedule as seen by one user, following the address if it moves to another area.</summary>
public sealed class CollectionCalendar
{
    private readonly ScheduleData _data;
    private readonly AreaSelection _selection;
    private readonly Street? _street;
    private readonly List<Collection> _collections;
    private readonly Dictionary<DateOnly, Collection> _byDate;

    public CollectionCalendar(ScheduleData data, AreaSelection selection)
    {
        _data = data;
        _selection = selection;
        _street = selection.Street is null
            ? null
            : data.Streets.FirstOrDefault(s => string.Equals(s.Name, selection.Street, StringComparison.OrdinalIgnoreCase));
        _collections = data.Collections
            .SelectMany(area => area.Value.Where(day => AreaOn(day.Key) == area.Key))
            .Select(day => new Collection(day.Key, day.Value.Order().ToList()))
            .OrderBy(c => c.Date)
            .ToList();
        _byDate = _collections.ToDictionary(c => c.Date);
    }

    /// <summary>All collections, oldest first.</summary>
    public IReadOnlyList<Collection> Collections => _collections;

    public string AreaOn(DateOnly date) =>
        (_street is null ? null : AddressLookup.FindArea(_street, _selection.Number, date)) ?? _selection.AreaId;

    public Collection? On(DateOnly date) => _byDate.GetValueOrDefault(date);

    /// <summary>False means the schedule for that day is unknown, not that nothing is collected.</summary>
    public bool HasData(DateOnly date) =>
        _data.Coverage.TryGetValue(AreaOn(date), out var ranges) && ranges.Any(r => r.Contains(date));
}
