using System.Globalization;
using System.Text.RegularExpressions;

namespace Outback.Api.Features.Assistant;

/// <summary>
/// Checks that every figure in an answer was given to the model. An invented production rate, gas reading or
/// tonnage is the costliest mistake an assistant can make here.
/// </summary>
public static partial class Figures
{
    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?")]
    private static partial Regex Figure();

    [GeneratedRegex(@"(?m)^\s*\d{1,2}[.)]\s")]
    private static partial Regex ListNumber();

    public static IReadOnlyList<string> MissingFrom(string evidence, string answer)
    {
        var known = Find(evidence);
        return Find(ListNumber().Replace(answer, "")).Where(f => !known.Contains(f))
            .Select(f => f.ToString(CultureInfo.InvariantCulture)).Distinct().ToList();
    }

    /// <summary>"1,200.0" and "1200" are the same figure: decimals compare by value.</summary>
    private static HashSet<decimal> Find(string text) =>
        Figure().Matches(text).Select(m => decimal.Parse(m.Value.Replace(",", ""), CultureInfo.InvariantCulture)).ToHashSet();
}
