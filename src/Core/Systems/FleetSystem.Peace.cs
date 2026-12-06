using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// After a peace (docs/MILITARY.md, "Truces, and a war with nothing left in it"; round 1, D-22 and D-23): a truce binds both houses for
/// <see cref="TruceYears"/> years, shown on the house's page; a house that breaks it states its reason and pays for it in legitimacy and
/// in the regard of every house, and the war it begins carries the breach on its record (for the Senate's reading of it, C-15). A house
/// left with no world and no hull is beaten: it sues at once, or, between two other houses, the war ends with a line.
/// </summary>
public sealed partial class FleetSystem
{
    /// <summary>How long the peace binds both houses: "Truce until year N".</summary>
    public const int TruceYears = 5;
    /// <summary>What breaking a truce costs the house that breaks it: legitimacy, and the regard of every other house's head for its head.</summary>
    public const int TruceLegitimacy = 3, TruceRegard = 10;

    /// <summary>The war whose peace still binds the two houses to a truce, or null.</summary>
    public static War? Truce(World w, string a, string b) =>
        w.PastWars.Where(p => p.Between(a, b) && p.TruceUntil >= w.Turn).OrderByDescending(p => p.TruceUntil).FirstOrDefault();
    /// <summary>"Truce until year 21, by the peace of year 16", or "".</summary>
    public static string TruceSays(World w, string a, string b) => Truce(w, a, b) is { } t ? $"Truce until year {t.TruceUntil}, by the peace of year {t.EndedYear}" : "";
    /// <summary>What a declaration of war on a house under truce would cost, said before it is done, or "".</summary>
    public static string TruceCostSays(World w, string a, string b) => Truce(w, a, b) is { } t
        ? $"It breaks the truce the peace of year {t.EndedYear} made, which runs to year {t.TruceUntil}: {TruceLegitimacy} legitimacy, and every house's head thinks {TruceRegard} the less of you."
        : "";

    /// <summary>A war begun against a truce: the breach is written on the war, and the house that declared pays for it.</summary>
    private void TruceBroken(World w, War war)
    {
        var t = w.PastWars.Where(p => p.Between(war.HouseA, war.HouseB) && p.TruceUntil >= war.Since).OrderByDescending(p => p.TruceUntil).FirstOrDefault();
        if (t == null) return;
        war.BrokeTruce = t.TruceUntil;
        var breaker = w.House(war.HouseA); string bn = breaker?.Name ?? war.HouseA, vn = w.House(war.HouseB)?.Name ?? war.HouseB;
        LegitimacyBook.Move(w, breaker, -TruceLegitimacy, LegitimacyBook.War, $"Broke the truce with {vn} made by the peace of year {t.EndedYear}");
        var head = breaker != null ? Economy.HeadOf(w, breaker) : null;
        if (head != null)
            foreach (var other in w.Houses.Values.Where(h => h.Id != war.HouseA && !World.Outsider(h.Id) && !w.Foreign(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
                if (Economy.HeadOf(w, other) is { } oh) RegardBook.Move(w, oh.Id, head.Id, -TruceRegard, RegardBook.War, $"broke the truce with {vn}");
        w.Log($"{bn} breaks the truce with {vn} that the peace of year {t.EndedYear} bound it to until year {t.TruceUntil}, and every house of the Reach thinks the less of it.");
    }

    /// <summary>The two sides' hulls as a war on <paramref name="viewer"/>'s house was declared, and now if they differ, each labelled for what
    /// it counts (round 1, D-11: "the banner says 9 hulls to your 3; the worst of it two lines below says 6 hulls to your 0"): "6 hulls to your
    /// 0 when it was declared; 9 to your 3 now, with what has been built, hired or called out since".</summary>
    public static string DeclaredSays(World w, War war, string viewer)
    {
        string foe = war.Other(viewer); bool first = war.HouseA == viewer;
        int nowFoe = StrengthOf(w, foe), nowMine = StrengthOf(w, viewer);
        if (war.DeclaredHullsA < 0 || war.DeclaredHullsB < 0) return $"{Counted.Hulls(nowFoe)} to your {nowMine} now";
        int thenFoe = first ? war.DeclaredHullsB : war.DeclaredHullsA, thenMine = first ? war.DeclaredHullsA : war.DeclaredHullsB;
        string then = $"{Counted.Hulls(thenFoe)} to your {thenMine} when it was declared";
        return thenFoe == nowFoe && thenMine == nowMine ? then : $"{then}; {nowFoe} to your {nowMine} now, with what has been built, hired or called out since";
    }

    /// <summary>A house with no world and no hull left: beaten, whatever station or province it still has.</summary>
    public static bool Beaten(World w, string houseId) =>
        !w.Holdings.Values.Any(h => h.OwnerId == houseId && h.IsPlanet) && !w.Fleets.Values.Any(f => f.OwnerId == houseId && f.Strength > 0);

    /// <summary>After the year's battles and sieges: a house beaten in a war (no world and no hull) sues at once. Against the player's house
    /// its envoy waits on the player's answer; between two other houses the war ends with a line (the war gamer's W-6: "House Oriel held no
    /// world and no hull, and the war went on. I had to send an envoy").</summary>
    public void EndBeatenWars(World w)
    {
        string? player = w.Protagonist?.HouseId;
        foreach (var war in w.Wars.Where(x => (Beaten(w, x.HouseA) || Beaten(w, x.HouseB)) && !ThroneSystem.ForTheThrone(w, x.HouseA, x.HouseB)).OrderBy(x => x.HouseA, StringComparer.Ordinal).ThenBy(x => x.HouseB, StringComparer.Ordinal).ToList())
        {
            string beaten = Beaten(w, war.HouseA) ? war.HouseA : war.HouseB, other = war.Other(beaten);
            if (beaten == player || Beaten(w, other)) continue;   // the player's own house answers for itself
            string Nm(string id) => w.House(id)?.Name ?? id;
            if (other == player)
            {
                var head = w.House(beaten) is { } bh ? Economy.HeadOf(w, bh) : null;
                if (head == null || head.Flags.Contains(SuingForPeaceFlag)) continue;
                head.Flags.Add(SuingForPeaceFlag);
                string text = $"{Nm(beaten)} has no world and no hull left to fight with, and sues for peace: {head.Name}'s envoy waits on your answer. The terms are under Military, Wars.";
                w.Log($"{head.Name} of {Nm(beaten)} sues for peace: the house has no world and no hull left.");
                w.Tell("info", text, "military", beaten);
                continue;
            }
            w.Log($"The war between {Nm(other)} and {Nm(beaten)} is over: {Nm(beaten)} has no world and no hull left, and sues for peace.");
            if (player != null && war.Involves(player)) continue;
            MakePeace(w, war.HouseA, war.HouseB, terms: true);
        }
    }
}
