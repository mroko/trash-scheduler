using System.Text.Json.Serialization;

namespace TrashScheduler.Core;

/// <summary>Contents of schedule.json, written by the parser and downloaded by the phone.</summary>
public sealed record ScheduleData
{
    public const int SupportedSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public required IReadOnlyList<Area> Areas { get; init; }

    /// <summary>Periods with known data per area. Tells "no collection that day" from "no data for that day".</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<DateRange>> Coverage { get; init; }

    public required IReadOnlyList<Street> Streets { get; init; }
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>>> Collections { get; init; }
}

[JsonConverter(typeof(CamelCaseEnumConverter<Housing>))]
public enum Housing { Single, Multi }

public sealed record Area(string Id, string Name, Housing Housing);

public sealed record DateRange(DateOnly From, DateOnly To)
{
    public bool Contains(DateOnly date) => From <= date && date <= To;
}

/// <summary>A street without assignments is known, but its area is not (missing or contradictory in the schedule).</summary>
public sealed record Street(string Name, IReadOnlyList<StreetAssignment> Assignments);

public sealed record StreetAssignment
{
    public required string Area { get; init; }
    public required DateOnly ValidFrom { get; init; }

    /// <summary>Last valid day; null means until further notice.</summary>
    public DateOnly? ValidTo { get; init; }

    /// <summary>Null means the whole street.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<NumberRange>? Numbers { get; init; }

    public bool IsValidOn(DateOnly date) => ValidFrom <= date && (ValidTo is null || date <= ValidTo);
}

[JsonConverter(typeof(CamelCaseEnumConverter<Parity>))]
public enum Parity { Any, Odd, Even }

public sealed record NumberRange
{
    public Parity Parity { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HouseNumber? From { get; init; }

    /// <summary>Inclusive and exact: a range up to 58 does not contain 58a.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HouseNumber? To { get; init; }

    /// <summary>Numbers left out together with all their letters: 19 also leaves out 19a.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Exclude { get; init; }

    public bool Contains(HouseNumber number) =>
        (Parity == Parity.Any || number.Number % 2 == (Parity == Parity.Odd ? 1 : 0))
        && (From is not { } from || from.CompareTo(number) <= 0)
        && (To is not { } to || number.CompareTo(to) <= 0)
        && Exclude?.Contains(number.Number) != true;
}
