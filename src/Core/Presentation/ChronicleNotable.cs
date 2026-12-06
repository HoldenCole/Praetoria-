using System.Text.RegularExpressions;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The chronicle's Notable filter (the persona loop, round 2, B-15: "'Bulwark Squadron will fight in skirmish order.' twice, and lines about
/// a squadron taking on a corvette, under Notable, the filter meant for what matters"): a line of what changed the Reach (a war, a death, a
/// birth, a wedding, a succession, a throne, a world taken), matched by whole words, so "Bulwark" is not a war; and never a fleet's stance or
/// a squadron taking on a hull, which are the small business of a navy. Read only.
/// </summary>
public static class ChronicleNotable
{
    private static readonly Regex Matters = new(@"\b([Ww]ars?|dies|died|born|wed|weds|wedded|marries|married|destroyed|Crisis|[Tt]hrones?|succeeds|deserts?|deserted|declares|takes [A-Z])", RegexOptions.Compiled);
    private static readonly Regex Small = new(@" will fight in | takes on (a|an|one|\d+|two|three|four|five|six) | takes on a supply ship | is refitted at ", RegexOptions.Compiled);

    /// <summary>Whether a line of the chronicle is of what changed the Reach, not the navy's small business.</summary>
    public static bool Is(string text) => !Small.IsMatch(text) && Matters.IsMatch(text);
}
