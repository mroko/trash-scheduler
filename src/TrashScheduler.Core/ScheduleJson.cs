using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace TrashScheduler.Core;

/// <summary>The file is damaged or contradicts itself.</summary>
public sealed class InvalidScheduleException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The file was written for a newer app. Keep the old data and ask for an update.</summary>
public sealed class NewerSchemaException(int version)
    : Exception($"Schedule format {version} is newer than the supported {ScheduleData.SupportedSchemaVersion}.");

public static class ScheduleJson
{
    private static readonly JsonTypeInfo<ScheduleData> TypeInfo =
        (JsonTypeInfo<ScheduleData>)new JsonSerializerOptions(ScheduleJsonContext.Default.Options)
        {
            // Keeps Polish letters readable in the published file
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }.GetTypeInfo(typeof(ScheduleData));

    public static string Write(ScheduleData data)
    {
        Validate(data);
        return JsonSerializer.Serialize(data, TypeInfo);
    }

    public static ScheduleData Read(string json)
    {
        ScheduleData data;
        try
        {
            // Checked first, because the rest of a newer file may not be readable at all
            using (var document = JsonDocument.Parse(json))
            {
                var version = document.RootElement.GetProperty("schemaVersion").GetInt32();
                if (version > ScheduleData.SupportedSchemaVersion)
                    throw new NewerSchemaException(version);
            }

            data = JsonSerializer.Deserialize(json, TypeInfo) ?? throw new InvalidScheduleException("The schedule is empty.");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidScheduleException("The schedule can't be read: " + e.Message, e);
        }

        Validate(data);
        return data;
    }

    private static void Validate(ScheduleData data)
    {
        Require(data.SchemaVersion == ScheduleData.SupportedSchemaVersion, $"unsupported format {data.SchemaVersion}");
        Require(data.Areas.Count > 0, "no areas");

        var areas = data.Areas.Select(a => a.Id).ToHashSet();
        Require(areas.Count == data.Areas.Count, "an area is listed twice");

        foreach (var (area, ranges) in data.Coverage)
        {
            Require(areas.Contains(area), $"coverage for unknown area {area}");
            Require(ranges.All(r => r.From <= r.To), $"coverage of area {area} ends before it starts");
        }

        foreach (var (area, days) in data.Collections)
        {
            Require(areas.Contains(area), $"collections for unknown area {area}");
            var coverage = data.Coverage.GetValueOrDefault(area) ?? [];
            foreach (var (date, types) in days)
            {
                Require(coverage.Any(r => r.Contains(date)), $"area {area} has a collection on {date:yyyy-MM-dd}, outside its coverage");
                Require(types.Count > 0 && types.Distinct().Count() == types.Count, $"area {area} has an empty or repeated waste type on {date:yyyy-MM-dd}");
            }
        }

        Require(data.Streets.Select(s => s.Name).Distinct().Count() == data.Streets.Count, "a street is listed twice");
        foreach (var street in data.Streets)
        {
            foreach (var assignment in street.Assignments)
            {
                Require(areas.Contains(assignment.Area), $"{street.Name} is assigned to unknown area {assignment.Area}");
                Require(assignment.ValidTo is null || assignment.ValidFrom <= assignment.ValidTo, $"{street.Name} has an assignment that ends before it starts");
            }
        }

        static void Require(bool condition, string problem)
        {
            if (!condition)
                throw new InvalidScheduleException("Invalid schedule: " + problem + ".");
        }
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true)]
[JsonSerializable(typeof(ScheduleData))]
internal sealed partial class ScheduleJsonContext : JsonSerializerContext;
