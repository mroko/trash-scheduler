using TrashScheduler.Core;

namespace TrashScheduler.Parser;

/// <param name="Numbers">Null means the whole street.</param>
public sealed record StreetEntry(string Street, IReadOnlyList<NumberRange>? Numbers)
{
    /// <summary>Identifies entries with the same meaning; records don't compare list contents.</summary>
    public string Key => Street + (Numbers is null ? "" : " " + string.Join(" + ", Numbers.Select(n =>
        $"{n.Parity} {n.From}-{n.To}{(n.Exclude is null ? "" : " without " + string.Join(",", n.Exclude))}")));
}

/// <summary>Splits the published street list. Entries with house numbers must match a reviewed rule exactly.</summary>
public sealed class StreetListParser(StreetCatalog catalog, IReadOnlyList<NumberRule> rules, Action<string> warn)
{
    private readonly List<NumberRule> _rules =
        rules.Select(r => r with { Text = Normalize(r.Text) }).OrderByDescending(r => r.Text.Length).ToList();

    private readonly HashSet<string> _reported = [];

    public IReadOnlyList<StreetEntry> Parse(string text, string source)
    {
        // Rules go first, because their texts contain commas themselves
        var rest = $",{Normalize(text)},";
        var entries = new List<StreetEntry>();
        foreach (var rule in _rules)
        {
            var published = $",{rule.Text},";
            if (!rest.Contains(published, StringComparison.Ordinal))
                continue;
            rest = rest.Replace(published, ",", StringComparison.Ordinal);
            entries.Add(new StreetEntry(OfficialName(rule.Street, source), rule.Numbers));
        }

        foreach (var name in rest.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var looksNumbered = name.Any(c => char.IsAsciiDigit(c) || c is '(' or ')') || name.Contains("numer", StringComparison.OrdinalIgnoreCase);
            if (looksNumbered && catalog.Match(name) is null)
                throw new ParserException($"{source}: \"{name}\" looks like a rule with house numbers that street-rules.json does not know. Add or update the rule.");
            entries.Add(new StreetEntry(OfficialName(name, source), null));
        }

        return entries.DistinctBy(e => e.Key).ToList();
    }

    private string OfficialName(string name, string source)
    {
        if (catalog.Match(name) is { } official)
            return official;
        if (_reported.Add(name))
            warn($"{source}: \"{name}\" has no single match in TERYT, the city's spelling is kept");
        return name;
    }

    private static string Normalize(string text) => CityText.Clean(text).Replace(" ,", ",").Replace(", ", ",");
}
