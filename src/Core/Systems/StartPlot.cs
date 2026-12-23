using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The plot a start tells of itself (docs/EVENTS.md, "A plot for each start"; the price trend, 2026-12-23: "give every start its own authored
/// plot of 8 to 12 linked scenes", "carry the told story on after year five"). The scenes are reports like any other, gated on the start's
/// flag and on the steps before them; this only keeps their appointments: from the plot's first year, the next step that can be told is
/// dealt as the year opens, at most one in <see cref="Every"/> years, whatever else the year holds. Unlike a campaign (docs/CAMPAIGNS.md)
/// it scripts nothing: the saga stays open, and a plot whose people are gone tells another end or falls silent.
/// </summary>
public static class StartPlot
{
    public const string Prefix = "plot:", DealtKey = "plot_step_turn";
    public const int Every = 2;
    /// <summary>The starts with a plot, and the year it begins: the Fallen House's fall has a first act of its own (content/events/fallen.json),
    /// and the Old Lion's first years are the tutorial's.</summary>
    private static readonly Dictionary<string, int> From = new(StringComparer.Ordinal) { ["the_fallen_house"] = 6, ["the_old_lion"] = 6, ["the_circling_heir"] = 3 };

    public static string FlagOf(string start) => Prefix + start;
    /// <summary>The flag of the plot whose next step may be dealt this year, or null.</summary>
    public static string? Due(World w)
    {
        if (w.InAcademy || !From.TryGetValue(w.Start, out int from) || w.Turn < from) return null;
        string flag = FlagOf(w.Start); w.WorldFlags.Add(flag);
        return w.Counter(DealtKey) is var last && last > 0 && w.Turn - last < Every ? null : flag;
    }
    /// <summary>The people a plot cannot begin without: no illness and no old age takes them until it has had <see cref="SparedFor"/> years to
    /// be told in. A deed, a battle or an assassin still may, and the plot has an end for that (docs/LIFE.md spares the start's head the same way).</summary>
    private static readonly HashSet<string> People = new(StringComparer.Ordinal) { "the_lions_brother", "the_passed_over_cousin", "the_regent_aunt", "the_sworn_boy", "who_wants_highmarch" };
    public const int SparedFor = 9;
    public static bool Spared(World w, Character c) => !w.InAcademy && w.Turn >= 1 && From.TryGetValue(w.Start, out int from) && w.Turn < from + SparedFor && c.Flags.Any(People.Contains);
    public static void Dealt(World w) => w.WorldCounters[DealtKey] = w.Turn;
}
