using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace TrashScheduler.Core.App;

// The properties below use "set" instead of "init", so that a file written by an older version
// keeps the default values of properties it does not contain.

/// <summary>Everything the user chooses.</summary>
public sealed record AppSettings
{
    /// <summary>Null until the first setup is completed.</summary>
    public AreaSelection? Area { get; set; }

    public ReminderSettings Reminders { get; set; } = ReminderSettings.Default;
    public IReadOnlyDictionary<WasteType, string> Colours { get; set; } = WasteColours.Default;

    /// <summary>Replaces the real schedule by one with a collection every day.</summary>
    public bool UseTestData { get; set; }
}

/// <summary>All colours are written as #RRGGBB.</summary>
public static class WasteColours
{
    private const string Black = "#000000";
    private const string White = "#FFFFFF";

    /// <summary>The colours of the official calendar.</summary>
    public static IReadOnlyDictionary<WasteType, string> Default { get; } = new Dictionary<WasteType, string>
    {
        [WasteType.Bio] = "#FF00FF",
        [WasteType.Large] = "#7030A0",
        [WasteType.Paper] = "#00B0F0",
        [WasteType.Green] = "#C65911",
        [WasteType.Plastic] = "#FFFF00",
        [WasteType.Ashes] = "#A6A6A6",
        [WasteType.Glass] = "#00B050",
        [WasteType.Mixed] = "#000000",
    };

    public static string Of(IReadOnlyDictionary<WasteType, string> colours, WasteType type) =>
        colours.GetValueOrDefault(type, Default[type]);

    /// <summary>Black or white, whichever is easier to read on this background.</summary>
    public static string TextOn(string background) =>
        Contrast(background, Black) >= Contrast(background, White) ? Black : White;

    /// <summary>Contrast ratio as defined by WCAG, from 1 to 21.</summary>
    public static double Contrast(string first, string second)
    {
        var (a, b) = (Luminance(first), Luminance(second));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string colour)
    {
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);

        double Channel(int start)
        {
            var value = Convert.ToInt32(colour.Substring(start, 2), 16) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}

/// <summary>What the app has already told the user.</summary>
public sealed record AppState
{
    public const int LogLength = 40;

    public DateOnly? LastReminderFor { get; set; }
    public DataStatus? LastDataStatus { get; set; }
    public bool AddressWarningShown { get; set; }
    public bool UpdateWarningShown { get; set; }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<ReminderLogEntry> Log { get; set; } = [];
}

public sealed record ReminderLogEntry(DateOnly Collection, DateTimeOffset Planned, DateTimeOffset Shown, string Trigger);

public sealed record DownloadState
{
    public string? ETag { get; set; }
    public DateTimeOffset? LastSuccess { get; set; }
    public DateTimeOffset? LastAttempt { get; set; }
    public string? LastError { get; set; }

    /// <summary>The published file needs a newer version of this app.</summary>
    public bool NeedsAppUpdate { get; set; }
}

/// <summary>A small file that is either completely written or not at all.</summary>
public sealed class JsonFile<T>(string path, JsonTypeInfo<T> type) where T : class, new()
{
    /// <summary>A missing or damaged file gives the default values.</summary>
    public T Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), type) ?? new T() : new T();
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return new T();
        }
    }

    public void Write(T value) => AtomicFile.Write(path, JsonSerializer.Serialize(value, type));
}

public static class AtomicFile
{
    public static void Write(string path, string text)
    {
        var temporary = path + ".new";
        File.WriteAllText(temporary, text);
        File.Move(temporary, path, overwrite: true);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(AppState))]
[JsonSerializable(typeof(DownloadState))]
[JsonSerializable(typeof(WebsiteState))]
public sealed partial class AppJsonContext : JsonSerializerContext;
