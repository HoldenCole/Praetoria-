using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>The largest danger on the march, as the Military header names it (round 1, J-18): who, how many hulls as your captains
/// report them, how far from the nearest world of yours, and what it comes for. <paramref name="Toward"/> is a host of invasion's
/// declared aim, or else the world of yours it lies nearest (<paramref name="From"/>).</summary>
public sealed record ThreatLine(string FleetId, string OwnerId, string Who, int Hulls, int Jumps, string From, string Toward, bool Host, int Confidence, int Seen, bool Fresh = false)
{
    /// <summary>For the header strip: "A Vashti host of 12, two jumps from Greywater"; "about 12" when it was not seen this year.</summary>
    public string Short => $"{Who} of {(Fresh ? "" : "about ")}{Hulls}, {Threat.JumpWord(Jumps)} {From}" + (Toward.Length > 0 && Toward != From ? $", bound for {Toward}" : "");

    /// <summary>The whole of it, for the tooltip and the lede: "about" only where the sight of it is not of this year (round 2, H-05).</summary>
    public string Says => (Fresh ? $"{Who} of {Counted.Hulls(Hulls)} (seen this year), " : $"{Who} of about {Counted.Hulls(Hulls)} (as reported in year {Seen}, {Confidence} in a hundred sure), ") + $"{Threat.JumpWord(Jumps)} {From}"
        + (Toward.Length > 0 && Toward != From ? $", bound for {Toward}." : ".");
}

/// <summary>Reads, from what the house's captains report, the greatest hostile force near its worlds (round 1, J-18).</summary>
public static class Threat
{
    /// <summary>How far out the header looks: three jumps from any world of yours, as the Near view's plot does.</summary>
    public const int Within = 3;

    /// <summary>The largest hostile force within <see cref="Within"/> jumps of the house's worlds: raiders, a house it is at war with, or
    /// a nation's host. The most hulls as reported first, then the nearest, then by fleet id; null when nothing hostile is near. Rival
    /// fleets are read through intelligence (<see cref="GalaxyProjection.Fleets"/>), so the hulls are an estimate.</summary>
    public static ThreatLine? Largest(World w, string houseId, NationCatalog? nations = null)
    {
        var g = w.Galaxy; if (g == null) return null;
        var nodes = GalaxyProjection.Nodes(w); var names = nodes.ToDictionary(n => n.SystemId, n => n.Name);
        var jumps = new Dictionary<string, (int d, string from)>(); var queue = new Queue<string>();
        foreach (var n in nodes.Where(n => n.OwnerHouseId == houseId).OrderBy(n => n.SystemId, StringComparer.Ordinal)) { jumps[n.SystemId] = (0, n.Name); queue.Enqueue(n.SystemId); }
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue(); var (d, from) = jumps[cur]; if (d >= Within) continue;
            foreach (var x in g.Neighbors(cur).OrderBy(x => x, StringComparer.Ordinal)) if (!jumps.ContainsKey(x)) { jumps[x] = (d + 1, from); queue.Enqueue(x); }
        }
        var enemies = w.EnemiesOf(houseId).ToHashSet();
        var mine = w.Protagonist?.HouseId == houseId;
        var seen = mine ? GalaxyProjection.Fleets(w).Where(f => !f.IsPlayer).Select(f => (id: f.FleetId, owner: f.OwnerHouseId, sys: f.SystemId, hulls: f.Strength, conf: f.Confidence, turn: f.TurnObserved))
            : w.Fleets.Values.Where(f => !f.IsAway && f.OwnerId != houseId).Select(f => (id: f.Id, owner: f.OwnerId, sys: f.SystemId, hulls: f.Strength, conf: 100, turn: w.Turn));
        var top = seen.Where(f => f.hulls > 0 && (f.owner == PirateSystem.HouseId || enemies.Contains(f.owner)) && jumps.ContainsKey(f.sys))
            .OrderByDescending(f => f.hulls).ThenBy(f => jumps[f.sys].d).ThenBy(f => f.id, StringComparer.Ordinal).FirstOrDefault();
        if (top.id == null) return null;
        var (dist, near) = jumps[top.sys];
        var nation = w.NationOfHouse(top.owner);
        string who = top.owner == PirateSystem.HouseId ? "A raider band"
            : nation != null ? Host(Adjective(w, nation, nations?.Def(nation.Id)))
            : $"{w.House(top.owner)?.Name ?? top.owner}'s fleet";
        string toward = nation != null && nation.Invasion == top.id && nation.InvasionTarget.Length > 0 && w.Holdings.TryGetValue(nation.InvasionTarget, out var aim) ? aim.Name : near;
        // a report of a fleet larger than its house's whole navy now is old news: the count is never over what the house has in commission,
        // as the war's row gives it (round 2, H-05: "the header said a fleet of 4; the war row said 3, and the battle had left them 1")
        int hulls = top.owner != PirateSystem.HouseId && w.House(top.owner) != null ? Math.Min(top.hulls, Math.Max(1, FleetSystem.StrengthOf(w, top.owner))) : top.hulls;
        bool fresh = top.turn >= w.Turn && w.Fleets.TryGetValue(top.id, out var real) && real.Strength == hulls;
        return new ThreatLine(top.id, top.owner, who, hulls, dist, near, toward, nation != null && nation.Invasion == top.id, top.conf, top.turn, fresh);
    }

    /// <summary>How a nation's people are named before a noun ("a Vashti host"): its own word when the content gives one, else its name
    /// without the article ("Outer Compact").</summary>
    public static string Adjective(World w, Nation n, NationDef? d)
    {
        if (d is { Adjective.Length: > 0 }) return d.Adjective;
        string name = d?.Name ?? w.House(n.HouseId)?.Name ?? n.Id;
        return name.StartsWith("The ", StringComparison.Ordinal) ? name[4..] : name;
    }

    public static string JumpWord(int d) => d == 0 ? "at" : d == 1 ? "one jump from" : d == 2 ? "two jumps from" : d == 3 ? "three jumps from" : d + " jumps from";
    private static string Host(string adjective) => (StartsWithVowel(adjective) ? "An " : "A ") + adjective + " host";
    private static bool StartsWithVowel(string s) => s.Length > 0 && "AEIOU".Contains(char.ToUpperInvariant(s[0]));
}
