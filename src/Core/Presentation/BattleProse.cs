using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The battle as a scene (docs/MILITARY.md, "The battle as a scene"; the reader of science fiction's wish 7): the field named before the
/// first round, a line of prose for each round from the pool in content/fleets/battle_words.json keyed to the cards and the edge, the hulls
/// hit and lost by name, and how each side's blow became the hulls it sank (the war gamer's W-4). Told from the viewer's side. Every line is
/// picked by a hash of the battle and the round, so a battle reads the same each time it is opened.
/// </summary>
public static class BattleProse
{
    /// <summary>The rule a round's losses follow, for the hover beside them.</summary>
    public const string Rule = "A blow is the side's weight now × its card's strike × the edge (30% either way) × its admiral's tactics over the other's (3% a point) × the dice. "
        + "What strikes home is the blow × what the other side's card takes of it (the press and boarding take 1.2 of it, the line and torpedoes all of it, skirmish 0.7, withdrawing half). "
        + "Hulls go whole, in the order they are lost, while what struck home and the damage already carried cover their weight; what is left over is carried on the next hull, for the next blow to finish. "
        + "Where both lines stand after the third round, the side that took the more harm in weight gives way, whichever was the larger.";

    private static ulong Hash(string key) { ulong h = 14695981039346656037UL; foreach (var ch in key) h = (h ^ ch) * 1099511628211UL; return h; }
    private static string Pick(BattleWords words, string key, string seed) =>
        words.Rounds.TryGetValue(key, out var l) && l.Count > 0 ? l[(int)(Hash(seed + "|" + key) % (ulong)l.Count)] : "";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Hull names in a phrase: "the Ardent", "the Ardent and the Vigil", "the Ardent, the Vigil and 2 more".</summary>
    public static string Hulls(IReadOnlyList<string> names)
    {
        var n = names.Where(x => x.Length > 0).Select(x => "the " + x).ToList();
        if (n.Count == 0) return "";
        if (n.Count == 1) return n[0];
        if (n.Count <= 3) return string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1];
        return string.Join(", ", n.Take(2)) + $" and {n.Count - 2} more";
    }

    /// <summary>The field before the first round: by the system's primary world, a gas giant there, or a belt.</summary>
    public static string Field(World w, BattleWords words, string systemId, string seed)
    {
        var s = w.Galaxy?.System(systemId); if (s == null) return "";
        var giant = s.Bodies.FirstOrDefault(b => b.Class == "gas" && !b.IsPrimary);
        var keys = new List<string>();
        if (giant != null) keys.Add("giant");
        if (s.Belt > 0 || s.Bodies.Any(b => b.Class == "belt")) keys.Add("belt");
        keys.Add(s.Primary.Class); keys.Add("any");
        var have = keys.Where(k => words.Fields.TryGetValue(k, out var l) && l.Count > 0).ToList();
        if (have.Count == 0) return "";
        string key = have[(int)(Hash(seed + "|field") % (ulong)Math.Min(2, have.Count))];   // the first two that fit: the giant or the belt, else the world
        var lines = words.Fields[key];
        return lines[(int)(Hash(seed + "|" + key) % (ulong)lines.Count)].Replace("{place}", s.Name).Replace("{world}", s.Primary.Name).Replace("{giant}", giant?.Name ?? s.Name);
    }

    /// <summary>A round in a line or two of prose, from the viewer's side: what the cards did, then the hulls lost and hit, by name.</summary>
    public static string Round(BattleWords words, string battleId, BattleRound r, bool viewerAttacks, IReadOnlyList<string> myNames, IReadOnlyList<string> theirNames, int myLostBefore, int theirLostBefore)
    {
        string seed = battleId + "|" + r.N;
        string mine = viewerAttacks ? r.AttackerTactic : r.DefenderTactic, theirs = viewerAttacks ? r.DefenderTactic : r.AttackerTactic;
        int edge = viewerAttacks ? r.Edge : -r.Edge;
        string said;
        if (mine == BattleTactics.Withdraw) said = Pick(words, "you_withdraw", seed);
        else if (theirs == BattleTactics.Withdraw) said = Pick(words, "they_withdraw", seed);
        else
        {
            string key = edge > 0 ? $"{mine}>{theirs}" : edge < 0 ? $"{mine}<{theirs}" : $"{mine}={theirs}";
            said = Pick(words, key, seed);
            if (said.Length == 0 && edge == 0 && mine == BattleTactics.Torpedoes) said = Pick(words, "torpedoes=any", seed);
            if (said.Length == 0 && edge == 0 && theirs == BattleTactics.Torpedoes) said = Pick(words, "any=torpedoes", seed);
            if (said.Length == 0) said = Pick(words, edge > 0 ? "win" : edge < 0 ? "lose" : "even", seed);
        }
        int lostMine = viewerAttacks ? r.AttackerLost : r.DefenderLost, lostTheirs = viewerAttacks ? r.DefenderLost : r.AttackerLost;
        double dmgMine = viewerAttacks ? r.AttackerDamage : r.DefenderDamage, dmgTheirs = viewerAttacks ? r.DefenderDamage : r.AttackerDamage;
        var parts = new List<string> { said };
        string Names(IReadOnlyList<string> all, int from, int n) => Hulls(all.Skip(from).Take(n).ToList());
        if (lostMine > 0) { var h = Names(myNames, myLostBefore, lostMine); parts.Add(h.Length > 0 ? Cap(Pick(words, "yours_lost", seed).Replace("{hulls}", h)) : $"You lost {Counted.Hulls(lostMine)}."); }
        if (lostTheirs > 0) { var h = Names(theirNames, theirLostBefore, lostTheirs); parts.Add(h.Length > 0 ? Cap(Pick(words, "theirs_lost", seed).Replace("{hulls}", h)) : $"They lost {Counted.Hulls(lostTheirs)}."); }
        if (lostMine == 0 && lostTheirs == 0) parts.Add(Pick(words, "none_lost", seed));
        if (dmgMine > 0 && myLostBefore + lostMine < myNames.Count && myNames[myLostBefore + lostMine] is { Length: > 0 } hm) parts.Add(Cap(Pick(words, "yours_hit", seed).Replace("{hull}", "the " + hm)));
        if (dmgTheirs > 0 && theirLostBefore + lostTheirs < theirNames.Count && theirNames[theirLostBefore + lostTheirs] is { Length: > 0 } ht) parts.Add(Cap(Pick(words, "theirs_hit", seed).Replace("{hull}", "the " + ht)));
        return string.Join(" ", parts.Where(p => p.Length > 0));
    }

    /// <summary>How a side's blow became the hulls the other lost, in a sentence (the war gamer's W-4 and the Paradox player's "blows to hulls
    /// is not shown anywhere"): the blow, what the other side's card took of it, what struck home with the damage already carried, the hulls
    /// it sank and what is carried on the next.</summary>
    public static string Blow(bool yours, double blow, string targetTactic, double struck, double carriedBefore, int sunk, double hullWeight, double carriedAfter)
    {
        var card = BattleTactics.Card(targetTactic);
        string who = yours ? "Your" : "Their", target = yours ? "their" : "your";
        string takes = Math.Abs(card.Takes - 1) < 1e-9 ? "takes all of it" : $"takes {card.Takes:0.0#} of it";
        string home = $"{struck:0.0} struck home" + (carriedBefore > 0.005 ? $", with {carriedBefore:0.0} already carried" : "");
        string result = sunk > 0 ? $"{Counted.Hulls(sunk)} sunk" : $"short of a hull ({hullWeight:0.0})";
        string after = carriedAfter > 0.005 ? $", {carriedAfter:0.0} carried on the next" : "";
        return $"{who} blow {blow:0.0}, and {target} {card.Name} card {takes}: {home}; {result}{after}.";
    }
}
