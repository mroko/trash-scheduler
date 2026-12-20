using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using TrashScheduler.Core;

namespace TrashScheduler.Parser;

/// <summary>Replaces one day of one area completely. No types means nothing is collected that day.</summary>
public sealed record Override(string Area, DateOnly Date, IReadOnlyList<WasteType> Types, string Note, string? Source = null);

/// <param name="Text">The entry exactly as published. Any change by the city must be reviewed here first.</param>
public sealed record NumberRule(string Text, string Street, IReadOnlyList<NumberRange> Numbers);

/// <param name="Aliases">City spelling to TERYT name, for names that can't be matched automatically.</param>
public sealed record StreetRules(IReadOnlyDictionary<string, string> Aliases, IReadOnlyList<NumberRule> Numbers);

/// <summary>Reads and writes the small files edited by hand. Unknown property names are errors, to catch typos.</summary>
public static class HandFiles
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static T Read<T>(string path)
    {
        if (!File.Exists(path))
            throw new ParserException($"Missing file: {path}");
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? throw new ParserException($"{path} is empty.");
        }
        catch (JsonException e)
        {
            throw new ParserException($"{path}: {e.Message}");
        }
    }

    public static void Write<T>(string path, T value) => File.WriteAllText(path, JsonSerializer.Serialize(value, Options) + "\n");
}
