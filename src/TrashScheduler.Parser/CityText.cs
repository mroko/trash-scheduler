using System.Text;
using System.Text.RegularExpressions;
using TrashScheduler.Core;

namespace TrashScheduler.Parser;

/// <summary>Texts the city uses in the files.</summary>
public static partial class CityText
{
    public const string StreetsLabel = "ULICE";
    public const string MultiFamilyArea = "multi";

    public static readonly string[] Weekdays = ["PN", "WT", "ŚR", "CZ", "PT", "SO", "ND"];

    private static readonly string[] Months =
        ["STYCZEŃ", "LUTY", "MARZEC", "KWIECIEŃ", "MAJ", "CZERWIEC", "LIPIEC", "SIERPIEŃ", "WRZESIEŃ", "PAŹDZIERNIK", "LISTOPAD", "GRUDZIEŃ"];

    public static string Clean(string text) => Spaces().Replace(text.Normalize(NormalizationForm.FormC), " ").Trim();

    /// <summary>"KWIECIEŃ 2026" as the first day of that month.</summary>
    public static DateOnly? ParseMonth(string text)
    {
        var parts = Clean(text).ToUpperInvariant().Split(' ');
        var month = parts.Length == 2 ? Array.IndexOf(Months, parts[0]) : -1;
        return month >= 0 && parts[1].Length == 4 && int.TryParse(parts[1], out var year) ? new DateOnly(year, month + 1, 1) : null;
    }

    public static WasteType? ParseLegendName(string text) => Clean(text).ToUpperInvariant() switch
    {
        "ZMIESZANE" => WasteType.Mixed,
        "ODPADY ZIELONE" => WasteType.Green,
        "ODPADY BIO Z KUCHNI" => WasteType.Bio,
        "MAKULATURA" => WasteType.Paper,
        "SZKŁO" => WasteType.Glass,
        "PLASTIK" => WasteType.Plastic,
        "POPIOŁY" => WasteType.Ashes,
        "GABARYTY" => WasteType.Large,
        _ => null,
    };

    /// <summary>"REJON 1 - zabudowa jednorodzinna" or "ZABUDOWA WIELORODZINNA"</summary>
    public static string? ParseArea(string text)
    {
        text = Clean(text).ToUpperInvariant();
        return AreaTitle().Match(text) is { Success: true } match ? match.Groups[1].Value
            : text == "ZABUDOWA WIELORODZINNA" ? MultiFamilyArea
            : null;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^REJON (\d+)\b")]
    private static partial Regex AreaTitle();
}
