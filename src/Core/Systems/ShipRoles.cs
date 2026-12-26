using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What each class of ship is for in a battle (docs/MILITARY.md, "What each ship is for"): the cards it strikes harder or softer with, the order a wing of it is made for, and the
/// screen that small ships put up against torpedoes. A line of one class is good at one thing and poor at another; a mixed line is neither. A hull of no known class counts for nothing here,
/// so the staff's table, which is of plain hulls, stands.</summary>
public static class ShipRoles
{
    private static readonly Dictionary<string, (string Card, double Add)[]> Cards = new(StringComparer.Ordinal)
    {
        ["corvette"] = new[] { (BattleTactics.Skirmish, .30), (BattleTactics.Press, -.15), (BattleTactics.Line, -.10) },
        ["frigate"] = new[] { (BattleTactics.Line, .15), (BattleTactics.Boarding, .25), (BattleTactics.Press, -.05) },
        ["cruiser"] = new[] { (BattleTactics.Press, .20), (BattleTactics.Boarding, .10), (BattleTactics.Skirmish, -.15) },
        ["carrier"] = new[] { (BattleTactics.Torpedoes, .35), (BattleTactics.Skirmish, .20), (BattleTactics.Press, -.20) },
        ["battleship"] = new[] { (BattleTactics.Line, .30), (BattleTactics.Press, .05), (BattleTactics.Skirmish, -.35) },
    };
    /// <summary>What the ships still in a line make of a card: one, more or less by each class's share of the line's weight.</summary>
    public static double Of(BattleSide s, string card)
    {
        double all = 0, x = 0;
        for (int i = s.Lost; i < s.Worth.Count; i++)
        {
            all += s.Worth[i];
            if (Cards.TryGetValue(s.ClassAt(i), out var k)) foreach (var (c, add) in k) if (c == card) x += s.Worth[i] * add;
        }
        return all <= 0 ? 1 : 1 + x / all;
    }
    /// <summary>What a line's corvettes and frigates leave of a spread of torpedoes: down to three fifths, with one of them to each heavier ship or more.</summary>
    public static double Screen(BattleSide s)
    {
        int small = 0, big = 0; for (int i = s.Lost; i < s.Classes.Count; i++) if (s.Classes[i] is "corvette" or "frigate") small++; else if (s.Classes[i].Length > 0) big++;
        return small == 0 ? 1 : 1 - 0.4 * Math.Min(1, small / (double)Math.Max(1, big));
    }
    /// <summary>The order a wing of these ships is made for.</summary>
    public static string Order(string cls) => cls switch { "corvette" or "carrier" => Lanes.Across, "cruiser" => Lanes.On, "frigate" or "battleship" => Lanes.Back, _ => "" };
    /// <summary>The class that most of a wing's weight is in, or "".</summary>
    public static string Most(BattleSide s, int lane) => Enumerable.Range(s.Lost, Math.Max(0, s.Worth.Count - s.Lost)).Where(i => Lanes.Of(s, i) == lane && s.ClassAt(i).Length > 0).GroupBy(s.ClassAt)
        .OrderByDescending(g => g.Sum(i => s.Worth[i])).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault() ?? "";
    /// <summary>What a class is for, in a sentence, for its card in the yard and its hull on the field.</summary>
    public static string Says(string cls) => cls switch
    {
        "corvette" => "Made to skirmish and to cut across. It screens the line from torpedoes, and has no business in the press.",
        "frigate" => "Made to hold the line, to draw an enemy on, and to carry boarders. It screens the line from torpedoes.",
        "cruiser" => "Made for the press: it closes and hits hard. It is too heavy to skirmish well.",
        "carrier" => "Made to fight from far off: its torpedoes are the best there are, and it skirmishes well. Keep it out of the press.",
        "battleship" => "Made to stand in the line, where nothing outguns it. It cannot skirmish at all well.",
        _ => "",
    };
    /// <summary>What the ships in a line make of a card, in words for its hover: "" where they make nothing of it.</summary>
    public static string CardSays(BattleSide s, string card)
    {
        int pc = (int)Math.Round(100 * (Of(s, card) - 1)); if (Math.Abs(pc) < 3) return "";
        return pc > 0 ? $"Your ships are made for it: {pc} in 100 harder." : $"Your ships are not made for it: {-pc} in 100 softer.";
    }
}
