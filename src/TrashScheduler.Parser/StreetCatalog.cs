using System.Globalization;
using System.Text.RegularExpressions;

namespace TrashScheduler.Parser;

/// <summary>Official street names from TERYT, and matching of the city's shorter spellings to them.</summary>
public sealed partial class StreetCatalog
{
    private const string RedaCode = "22;15;01;1;";

    private static readonly string[] IgnoredWords = ["ks.", "księdza", "płk.", "gen.", "aleja", "al.", "ul."];

    private readonly List<(string Name, HashSet<string> Words)> _streets;
    private readonly IReadOnlyDictionary<string, string> _aliases;

    public StreetCatalog(IReadOnlyList<string> names, IReadOnlyDictionary<string, string> aliases)
    {
        if (aliases.Values.FirstOrDefault(a => !names.Contains(a)) is { } unknown)
            throw new ParserException($"street-rules.json: the alias target \"{unknown}\" is not a TERYT name.");

        Names = names;
        _streets = names.Select(n => (n, Words(n))).ToList();
        _aliases = aliases;
    }

    public IReadOnlyList<string> Names { get; }

    /// <summary>The official name, or null when there is none or the spelling fits several.</summary>
    public string? Match(string cityName)
    {
        if (_aliases.TryGetValue(cityName, out var alias))
            return alias;

        var words = Words(cityName);
        if (words.Count == 0)
            return null;

        var candidates = _streets.Where(s => s.Words.SetEquals(words)).ToList();
        if (candidates.Count == 0)
            candidates = _streets.Where(s => words.IsSubsetOf(s.Words)).ToList();
        return candidates.Count == 1 ? candidates[0].Name : null;
    }

    /// <summary>Takes Reda's streets and squares out of the national ULIC file.</summary>
    public static IReadOnlyList<string> ReadUlic(string path)
    {
        // WOJ;POW;GMI;RODZ_GMI;SYM;SYM_UL;CECHA;NAZWA_1;NAZWA_2;STAN_NA, where NAZWA_2 comes first when spoken
        var names = File.ReadLines(path)
            .Where(l => l.StartsWith(RedaCode, StringComparison.Ordinal))
            .Select(l => l.Split(';'))
            .Where(f => f[6] is "ul." or "al." or "pl." or "os.")
            .Select(f => CityText.Clean($"{(f[6] == "al." ? "Aleja " : "")}{f[8]} {f[7]}"))
            .Distinct()
            .Order(StringComparer.Create(CultureInfo.GetCultureInfo("pl-PL"), ignoreCase: false))
            .ToList();
        return names.Count > 0 ? names : throw new ParserException($"{path}: no streets of Reda found. Is it the ULIC csv file?");
    }

    /// <summary>Words that identify the street, without titles and initials. "12-go Marca" equals "12 Marca".</summary>
    private static HashSet<string> Words(string name) =>
        WordPattern().Matches(OrdinalEnding().Replace(name.ToLowerInvariant(), "$1"))
            .Select(m => m.Value)
            .Where(w => !IgnoredWords.Contains(w) && !(w.Length == 2 && w[1] == '.'))
            .Select(w => w is "świętego" or "świętej" ? "św." : w)
            .ToHashSet();

    [GeneratedRegex(@"(\d+)-go\b")]
    private static partial Regex OrdinalEnding();

    [GeneratedRegex(@"[\p{L}\d]+\.?")]
    private static partial Regex WordPattern();
}
