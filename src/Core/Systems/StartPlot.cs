using Praetoria.Core.Events;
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
    /// and the Old Lion's first years are the tutorial's. The rest begin in the second year (the third and fourth until 2026-12-24): a player
    /// decides about a game in its first hours, and the story is what the price trend's buyers went on for.</summary>
    private static readonly Dictionary<string, int> From = new(StringComparer.Ordinal) { ["the_fallen_house"] = 6, ["the_old_lion"] = 4, ["the_circling_heir"] = 2, ["the_new_man"] = 2, ["the_risen_officer"] = 2,
        ["the_academy"] = 3, ["the_institute"] = 3, ["the_imperial_court"] = 2 };

    /// <summary>What each plot is called, over its scenes.</summary>
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["the_fallen_house"] = "The hull from Anvil's Rest", ["the_old_lion"] = "The other will", ["the_circling_heir"] = "The cup",
        ["the_new_man"] = "The board over the door", ["the_risen_officer"] = "The third hull",
        ["the_academy"] = "The Tessaly problem", ["the_institute"] = "The second book", ["the_imperial_court"] = "The washing",
    };
    /// <summary>The name of the plot a report is a scene of, or null.</summary>
    public static string? NameOf(EventDef def) => def.Conditions.OfType<WorldFlagCondition>().FirstOrDefault(c => c.Value && c.Flag.StartsWith(Prefix, StringComparison.Ordinal)) is { } on
        && Names.TryGetValue(on.Flag[Prefix.Length..], out var name) ? name : null;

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
    private static readonly Dictionary<string, string[]> People = new(StringComparer.Ordinal)
    {
        ["the_old_lion"] = new[] { "the_lions_brother" }, ["the_circling_heir"] = new[] { "the_passed_over_cousin", "the_regent_aunt", "the_sworn_boy", "who_wants_highmarch" },
        ["the_new_man"] = new[] { "the_reading_sister", "who_lent_the_money" }, ["the_risen_officer"] = new[] { "the_deckhands_son", "the_admirals_niece", "who_held_his_line" },
        ["the_academy"] = new[] { "the_legates_son", "sat_beside_you", "the_archive_friend" }, ["the_institute"] = new[] { "who_had_the_book_begun", "who_bought_the_book", "my_father_kept_quiet_for" },
        ["the_imperial_court"] = new[] { "carried_out_in_a_basket", "whose_father_signed_it", "who_holds_what_was_theirs" },
    };
    public const int SparedFor = 9;
    /// <summary>People of a plot who are written in the Reach's own houses, not in the start: marked as the saga opens, so that the mark is on nobody
    /// in any other start.</summary>
    private static readonly Dictionary<string, (string Id, string Flag)[]> Cast = new(StringComparer.Ordinal) { ["the_new_man"] = new[] { ("lucent_head", "who_lent_the_money") } };
    public static void Open(World w)
    {
        if (!w.InAcademy && Cast.TryGetValue(w.Start, out var cast)) foreach (var (id, flag) in cast) w.Char(id)?.Flags.Add(flag);
    }
    public static bool Spared(World w, Character c) => !w.InAcademy && w.Turn >= 1 && From.TryGetValue(w.Start, out int from) && w.Turn < from + SparedFor && People.TryGetValue(w.Start, out var needed) && needed.Any(c.Flags.Contains);
    /// <summary>Whether someone has a part in the plot of the start being played.</summary>
    public static bool InPlot(World w, Character c) => People.TryGetValue(w.Start, out var needed) && needed.Any(c.Flags.Contains);
    public static void Dealt(World w) => w.WorldCounters[DealtKey] = w.Turn;
}
