using System.Text.RegularExpressions;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The chronicle's Notable filter (the persona loop, round 2, B-15: "'Bulwark Squadron will fight in skirmish order.' twice, and lines about
/// a squadron taking on a corvette, under Notable, the filter meant for what matters"): a line of what changed the Reach (a war, a death, a
/// birth, a wedding, a succession, a throne, a world taken), matched by whole words, so "Bulwark" is not a war; and never a fleet's stance or
/// a squadron taking on a hull, which are the small business of a navy. The year's headline (round 3: "Year 18, of your house: Marcus Vega
/// finds for House Orlov." chosen over the best sentence of the year) is the year's weightiest line, not its last: a death, then a war or a
/// peace, then a conviction, a birth or a wedding, an office or a succession, then a line a report wrote, and a routine verdict or a
/// receipt last of all (<see cref="Weight"/>, <see cref="Headline"/>). Read only.
/// </summary>
public static class ChronicleNotable
{
    private static readonly Regex Matters = new(@"\b([Ww]ars?|dies|died|born|wed|weds|wedded|marries|married|destroyed|Crisis|[Tt]hrones?|succeeds|succeeded|deserts?|deserted|declares|declared|takes [A-Z]|took [A-Z])", RegexOptions.Compiled);
    private static readonly Regex Small = new(@" (?:will|would) fight in | (?:takes|took) on (a|an|one|\d+|two|three|four|five|six) | (?:takes|took) on a supply ship | (?:is|was) refitted at ", RegexOptions.Compiled);

    /// <summary>Whether a line of the chronicle is of what changed the Reach, not the navy's small business.</summary>
    public static bool Is(string text) => !Small.IsMatch(text) && Matters.IsMatch(text);

    private static readonly Regex Death = new(@"\b(dies|died|is dead|was dead|killed|falls in battle|fell in battle|struck down)\b", RegexOptions.Compiled);
    private static readonly Regex War = new(@"\b([Ww]ars?|peace|destroyed|takes [A-Z]\w*|took [A-Z]\w*|takes up arms|took up arms|crosses the line|crossed the line|CROSSE[SD] THE LINE|EMERGENCY POWERS)\b", RegexOptions.Compiled);
    private static readonly Regex Judged = new(@"\b(convicted|condemned|acquitted|exiled?|guilty|admits the charge|admitted the charge|stands? trial|stood trial)\b", RegexOptions.Compiled);
    private static readonly Regex Family = new(@"\b(born|wed|weds|wedded|marries|married|adopts|adopted|comes of age|came of age)\b", RegexOptions.Compiled);
    private static readonly Regex Office = new(@"\b(elects|elected|consuls?|censor|is named|was named|is made|was made|succeeds|succeeded|[Tt]hrones?|head of the house|Crisis|deserts?|deserted|declares|declared)\b", RegexOptions.Compiled);
    private static readonly Regex Routine = new(@" (?:finds|found) for | (?:rules|ruled) for | (?:pays|paid) | (?:buys|bought) | (?:sells|sold) | (?:opens|opened) | (?:will|would) stand for | (?:pledges|pledged) its seats | (?:is|was) refitted | (?:renews|renewed) ", RegexOptions.Compiled);

    /// <summary>The weights of a line, heaviest first: a death, a war or a peace, a conviction, a birth or a wedding, an office or a
    /// succession, a line a report wrote, an ordinary line, a routine verdict or a receipt, and the navy's small business.</summary>
    public const int DeathWeight = 10, WarWeight = 9, JudgedWeight = 8, FamilyWeight = 8, OfficeWeight = 7, ReportWeight = 6, PlainWeight = 3, RoutineWeight = 1, SmallWeight = 0;

    /// <summary>How much a line of the chronicle weighs for the year's headline. <paramref name="fromReport"/>: a report of the year wrote
    /// it (the line of an answer, the best sentences of a life).</summary>
    public static int Weight(string text, bool fromReport = false) =>
        Small.IsMatch(text) ? SmallWeight
        : Death.IsMatch(text) ? DeathWeight
        : War.IsMatch(text) ? WarWeight
        : Judged.IsMatch(text) ? JudgedWeight
        : Family.IsMatch(text) ? FamilyWeight
        : Office.IsMatch(text) ? OfficeWeight
        : fromReport ? ReportWeight
        : Routine.IsMatch(text) ? RoutineWeight
        : PlainWeight;

    /// <summary>The year's headline among these lines: the weightiest, and of lines that weigh the same, the latest. Null for none.</summary>
    public static HistoryEntry? Headline(IReadOnlyList<HistoryEntry> lines)
    {
        HistoryEntry? best = null; int top = -1;
        foreach (var h in lines) { int wgt = Weight(h.Text, h.EventId != null); if (wgt >= top) { top = wgt; best = h; } }
        return best;
    }
}
