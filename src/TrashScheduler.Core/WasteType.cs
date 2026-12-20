using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrashScheduler.Core;

/// <summary>Declared in alphabetical order of the Polish names, which is also the display order.</summary>
[JsonConverter(typeof(CamelCaseEnumConverter<WasteType>))]
public enum WasteType
{
    Bio,
    Large,
    Paper,
    Green,
    Plastic,
    Ashes,
    Glass,
    Mixed,
}

public sealed class CamelCaseEnumConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where T : struct, Enum;
