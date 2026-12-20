using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TrashScheduler.Core;

/// <summary>
/// A house number such as 24, 24a, 24/C or 24B1. Ordered by number, then letter, then the digits
/// after the letter: 58 &lt; 58a &lt; 58d &lt; 59. A flat number ("24/3") is accepted and dropped.
/// </summary>
[JsonConverter(typeof(HouseNumberConverter))]
public readonly partial record struct HouseNumber(int Number, char? Letter = null, int? LetterNumber = null)
    : IComparable<HouseNumber>
{
    public static bool TryParse(string? text, out HouseNumber result)
    {
        result = default;
        var match = Pattern().Match((text ?? "").Trim().ToUpperInvariant());
        if (!match.Success)
            return false;

        var letter = match.Groups["letter"];
        var letterNumber = match.Groups["letterNumber"];
        result = new HouseNumber(
            int.Parse(match.Groups["number"].ValueSpan, CultureInfo.InvariantCulture),
            letter.Success ? letter.Value[0] : null,
            letterNumber.Success ? int.Parse(letterNumber.ValueSpan, CultureInfo.InvariantCulture) : null);
        return result.Number > 0;
    }

    public static HouseNumber Parse(string text) =>
        TryParse(text, out var result) ? result : throw new FormatException($"'{text}' is not a house number.");

    public int CompareTo(HouseNumber other) =>
        (Number, Letter ?? '\0', LetterNumber ?? 0).CompareTo((other.Number, other.Letter ?? '\0', other.LetterNumber ?? 0));

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Number}{Letter}{LetterNumber}");

    [GeneratedRegex(@"^(?<number>[0-9]{1,4})(?:[\s/\-]*(?<letter>[A-Z])(?<letterNumber>[0-9]{1,3})?)?(?:\s*/\s*[0-9]{1,4})?$")]
    private static partial Regex Pattern();
}

public sealed class HouseNumberConverter : JsonConverter<HouseNumber>
{
    public override HouseNumber Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return HouseNumber.TryParse(text, out var result) ? result : throw new JsonException($"'{text}' is not a house number.");
    }

    public override void Write(Utf8JsonWriter writer, HouseNumber value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
