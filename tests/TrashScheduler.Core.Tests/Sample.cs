using TrashScheduler.Core;

namespace TrashScheduler.Core.Tests;

internal static class Sample
{
    /// <summary>The published format, with the city's real number rules for Pucka and Aleja Lipowa.</summary>
    public const string Json = """
        {
          "schemaVersion": 1,
          "generatedAt": "2026-12-20T12:00:00Z",
          "areas": [
            { "id": "1", "name": "Rejon 1", "housing": "single" },
            { "id": "2", "name": "Rejon 2", "housing": "single" },
            { "id": "3", "name": "Rejon 3", "housing": "single" },
            { "id": "4", "name": "Rejon 4", "housing": "single" },
            { "id": "5", "name": "Rejon 5", "housing": "single" },
            { "id": "6", "name": "Rejon 6", "housing": "single" },
            { "id": "multi", "name": "Zabudowa wielorodzinna", "housing": "multi" }
          ],
          "coverage": { "1": [{ "from": "2026-01-01", "to": "2026-03-31" }, { "from": "2026-04-01", "to": "2026-12-31" }] },
          "streets": [
            { "name": "Pucka", "assignments": [
              { "area": "2", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "odd", "from": "7", "to": "61" }] },
              { "area": "3", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "even", "from": "58d", "to": "98" }] },
              { "area": "5", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "even", "from": "10a", "to": "58" }] },
              { "area": "6", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "even", "from": "2", "to": "10" }, { "parity": "odd", "from": "1", "to": "5" }] }
            ] },
            { "name": "Aleja Lipowa", "assignments": [
              { "area": "3", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "odd", "exclude": [11, 13, 15, 17, 19] }] },
              { "area": "4", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "even", "from": "24B1", "to": "98" }, { "parity": "odd", "from": "11", "to": "19" }] },
              { "area": "5", "validFrom": "2026-01-01", "validTo": null, "numbers": [{ "parity": "even", "from": "2", "to": "24" }] }
            ] },
            { "name": "Potokowa", "assignments": [] },
            { "name": "Żwirowa", "assignments": [{ "area": "1", "validFrom": "2026-01-01", "validTo": null }] }
          ],
          "collections": { "1": { "2026-12-29": ["green", "ashes"] } }
        }
        """;

    public static ScheduleData Data => ScheduleJson.Read(Json);

    public static DateOnly Day(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd");

    /// <summary>Local time in Reda, "2026-12-20 05:59".</summary>
    public static DateTimeOffset At(string localTime) =>
        RedaTime.ToInstant(Day(localTime[..10]), TimeOnly.ParseExact(localTime[11..], "HH:mm"));

    public static ScheduleData DataWith(
        Dictionary<string, (string Date, WasteType[] Types)[]> collections,
        string from = "2026-01-01", string to = "2028-12-31", params Street[] streets) => new()
    {
        SchemaVersion = 1,
        GeneratedAt = DateTimeOffset.UnixEpoch,
        Areas = collections.Keys.Select(id => new Area(id, "Rejon " + id, Housing.Single)).ToList(),
        Coverage = collections.Keys.ToDictionary(id => id, _ => (IReadOnlyList<DateRange>)[new DateRange(Day(from), Day(to))]),
        Streets = streets,
        Collections = collections.ToDictionary(
            a => a.Key,
            a => (IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>>)a.Value.ToDictionary(c => Day(c.Date), c => (IReadOnlyList<WasteType>)c.Types)),
    };

    public static CollectionCalendar Calendar(params (string Date, WasteType[] Types)[] collections) =>
        new(DataWith(new() { ["1"] = collections }), new AreaSelection("1"));
}
