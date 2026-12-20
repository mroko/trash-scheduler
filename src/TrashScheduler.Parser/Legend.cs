using TrashScheduler.Core;

namespace TrashScheduler.Parser;

public readonly record struct Rgb(int R, int G, int B)
{
    public static readonly Rgb White = new(255, 255, 255);

    /// <summary>The files use two nearly identical oranges for green waste.</summary>
    public bool IsCloseTo(Rgb other) =>
        Math.Abs(R - other.R) <= 8 && Math.Abs(G - other.G) <= 8 && Math.Abs(B - other.B) <= 8;

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>Colours as explained in the legend of the file itself, so a colour change by the city can't go unnoticed.</summary>
public sealed class Legend
{
    private readonly IReadOnlyDictionary<WasteType, Rgb> _colours;

    public Legend(IReadOnlyDictionary<WasteType, Rgb> colours, string source)
    {
        // Ashes are missing for multi-family housing
        var missing = Enum.GetValues<WasteType>().Where(t => t != WasteType.Ashes && !colours.ContainsKey(t)).ToList();
        if (missing.Count > 0)
            throw new ParserException($"{source}: the legend has no colour for {string.Join(", ", missing.Select(PolishText.Name))}.");

        foreach (var (type, colour) in colours)
        {
            if (colour.IsCloseTo(Rgb.White) || colours.Any(c => c.Key != type && c.Value.IsCloseTo(colour)))
                throw new ParserException($"{source}: the legend colour {colour} of {PolishText.Name(type)} is not unique.");
        }

        _colours = colours;
    }

    /// <summary>Null for white. An unknown colour is an error, never a guess.</summary>
    public WasteType? Resolve(Rgb colour, string where)
    {
        if (colour.IsCloseTo(Rgb.White))
            return null;
        foreach (var (type, known) in _colours)
        {
            if (known.IsCloseTo(colour))
                return type;
        }

        throw new ParserException($"{where}: the colour {colour} is not in the legend.");
    }
}
