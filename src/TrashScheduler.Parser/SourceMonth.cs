using TrashScheduler.Core;

namespace TrashScheduler.Parser;

/// <summary>A problem the user has to solve. The message is shown without a stack trace.</summary>
public sealed class ParserException(string message) : Exception(message);

/// <summary>One month of one area, as published in one file.</summary>
/// <param name="StreetText">The area's street list exactly as published; empty for multi-family housing.</param>
public sealed record SourceMonth(
    string Area,
    DateOnly FirstDay,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<WasteType>> Days,
    string StreetText,
    string Source)
{
    public DateOnly LastDay => FirstDay.AddMonths(1).AddDays(-1);
}
