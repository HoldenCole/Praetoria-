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
    /// <summary>What breaking a truce costs the house that breaks it: legitimacy, and the regard of every other house's head for its head
    /// (round 4, politician W12: "each break costs Aurelian 3 legitimacy, which plainly does not deter it"; it was 3 and 10).</summary>
    public const int TruceLegitimacy = 10, TruceRegard = 20;

    /// <summary>The war whose peace still binds the two houses to a truce, or null.</summary>
    public static War? Truce(World w, string a, string b) =>
        w.PastWars.Where(p => p.Between(a, b) && p.TruceUntil >= w.Turn).OrderByDescending(p => p.TruceUntil).FirstOrDefault();
    /// <summary>Why <paramref name="houseId"/> may break the truce that binds it to <paramref name="other"/>, or null when the truce binds it
    /// (round 4, politician W12: "no peace ever holds: seven peaces, every one broken within a year"). A truce binds every house of the Reach
    /// to its year, however its head thinks of the other's; the one cause that frees a house is blood shed since the peace: a killing of its
    /// own by the other house, which it is owed. Even then it pays <see cref="TruceLegitimacy"/> and <see cref="TruceRegard"/>, and says why.</summary>
    public static string? TruceCause(World w, string houseId, string other)
    {
        if (Truce(w, houseId, other) is not { } t) return null;
        var f = w.Feuds.Where(f => f.Open && f.WrongedId == houseId && f.OwingId == other && f.Since >= t.EndedYear).OrderBy(f => f.Since).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        return f == null ? null : $"for the blood of {f.VictimName}, killed in year {f.Since}, since the peace";
    }
    /// <summary>A truce stands between the two houses and <paramref name="houseId"/> has no cause to break it (<see cref="TruceCause"/>).</summary>
    public static bool TruceBinds(World w, string houseId, string other) => Truce(w, houseId, other) != null && TruceCause(w, houseId, other) == null;
    /// <summary>"Truce until year 21, by the peace of year 16", or "".</summary>
    public static string TruceSays(World w, string a, string b) => Truce(w, a, b) is { } t ? $"Truce until year {t.TruceUntil}, by the peace of year {t.EndedYear}" : "";
    /// <summary>What a declaration of war on a house under truce would cost, said before it is done, or "".</summary>
    public static string TruceCostSays(World w, string a, string b) => Truce(w, a, b) is { } t
        ? $"It breaks the truce the peace of year {t.EndedYear} made, which runs to year {t.TruceUntil}: {TruceLegitimacy} legitimacy, and every house's head thinks {TruceRegard} the less of you."
        : "";

    /// <summary>A war begun against a truce: the breach is written on the war, and the house that declared pays for it.</summary>
    private void TruceBroken(World w, War war) => BreakTruce(w, war, war.HouseA);

    /// <summary>A war begun against a truce by <paramref name="breakerId"/>, whichever way it began (a declaration, a province taken by force,
    /// round 3: "a truce binding until year 23 broken in year 20 with no reason and no cost"): the breach is written on the war, the breaker
    /// pays its legitimacy and every other head's regard, and with <paramref name="tell"/> the player's house is told why and what it cost.</summary>
    public static void BreakTruce(World w, War war, string breakerId, string why = "", bool tell = false)
    {
        var t = w.PastWars.Where(p => p.Between(war.HouseA, war.HouseB) && p.TruceUntil >= war.Since).OrderByDescending(p => p.TruceUntil).FirstOrDefault();
        if (t == null) return;
        war.BrokeTruce = t.TruceUntil; war.TruceBrokenBy = breakerId; if (why.Length > 0) war.BrokeTruceWhy = why;
        string victimId = war.Other(breakerId);
        var breaker = w.House(breakerId); string bn = breaker?.Name ?? breakerId, vn = w.House(victimId)?.Name ?? victimId;
        LegitimacyBook.Move(w, breaker, -TruceLegitimacy, LegitimacyBook.War, $"Broke the truce with {vn} made by the peace of year {t.EndedYear}");
        var head = breaker != null ? Economy.HeadOf(w, breaker) : null;
        if (head != null)
            foreach (var other in w.Houses.Values.Where(h => h.Id != breakerId && !World.Outsider(h.Id) && !w.Foreign(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
                if (Economy.HeadOf(w, other) is { } oh) RegardBook.Move(w, oh.Id, head.Id, -TruceRegard, RegardBook.War, $"broke the truce with {vn}");
        w.Log($"{bn} broke the truce with {vn} that the peace of year {t.EndedYear} bound it to until year {t.TruceUntil}{(why.Length > 0 ? ", " + why : "")}, and every house of the Reach thought the less of it.");
        if (!tell) return;
        string? mine = w.Protagonist?.HouseId;
        if (victimId == mine) w.Tell("warn", $"{bn} has broken the truce the peace of year {t.EndedYear} made, which ran to year {t.TruceUntil}{(why.Length > 0 ? ": " + why : "")}. It pays {TruceLegitimacy} legitimacy for it, and every house's head thinks {TruceRegard} the less of its head.", "military", breakerId);
        else if (breakerId == mine) w.Tell("bad", $"Your house has broken the truce with {vn} the peace of year {t.EndedYear} made, which ran to year {t.TruceUntil}{(why.Length > 0 ? ": " + why : "")}. It costs {TruceLegitimacy} legitimacy, and every house's head thinks {TruceRegard} the less of you.", "military", victimId);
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

    /// <summary>How far behind in a war's score a house must be to have had enough of it (round 2, H-10).</summary>
    public const int LosingLead = 4;

    /// <summary>The losing side of a house war sues sooner (round 2, H-10: "a war for one world should end in two to four years when one side
    /// commits"): from the war's second year, a house <see cref="LosingLead"/> or more behind in its score (two small battles lost, one that
    /// cost it three hulls or more, or a world taken and a battle), with no more hulls than the other, has had enough. Against the player's house its envoy sues (NpcAi); between two
    /// other houses the war ends on the customary terms (<see cref="EndLostWars"/>). The civil war and a war for the throne end their own way.</summary>
    public static bool Losing(World w, War war, string houseId) =>
        w.Turn - war.Since >= 1 && war.Lead(houseId) <= -LosingLead && !war.Civil && StrengthOf(w, houseId) <= StrengthOf(w, war.Other(houseId))
        && !ThroneSystem.ForTheThrone(w, war.HouseA, war.HouseB);

    /// <summary>Between two houses neither of them the player's: the side that is losing (<see cref="Losing"/>) sues, and the war ends on the
    /// customary terms (tribute by the score, a world at a rout), with a line. The wars ended.</summary>
    public int EndLostWars(World w)
    {
        string? player = w.Protagonist?.HouseId; int ended = 0;
        foreach (var war in w.Wars.Where(x => !x.Involves(player ?? "") && (Losing(w, x, x.HouseA) || Losing(w, x, x.HouseB))).OrderBy(x => x.HouseA, StringComparer.Ordinal).ThenBy(x => x.HouseB, StringComparer.Ordinal).ToList())
        {
            string loser = Losing(w, war, war.HouseA) ? war.HouseA : war.HouseB, winner = war.Other(loser);
            string Nm(string id) => w.House(id)?.Name ?? id;
            w.Log($"{Nm(loser)} sued {Nm(winner)} for peace in the war's {WarLedger.Nth(w.Turn - war.Since + 1)} year, {-war.Lead(loser)} behind in its score: it had had enough.");
            MakePeace(w, war.HouseA, war.HouseB, terms: true); ended++;
        }
        return ended;
    }

    /// <summary>The least <see cref="Difficulty"/> at which a rich house with no navy draws a war (Hard), the credits it must keep, in all and
    /// for each hull it has, the years between such wars on it, and the regard that spares it.</summary>
    public const double CovetDifficulty = 1.5;
    public const int CovetCredits = 80, CovetPerHull = 40, CovetYears = 6, CovetFriend = 25;
    public const string CovetedKey = "coveted_at";

    /// <summary>A rich house with no navy is a magnet for wars (round 2, H-20: "in twenty years on Hard with Schemers, nobody attacked after
    /// year II"): on Hard and harsher, a house of the Reach with twice the hulls (three at least) covets the treasury of one that keeps
    /// <see cref="CovetCredits"/> or more in it, and <see cref="CovetPerHull"/> for each hull it has, and holds a world to take.</summary>
    public static bool Coveted(World w, string coveter, string target)
    {
        if (w.Difficulty < CovetDifficulty || coveter == target || World.Outsider(coveter) || World.Outsider(target)) return false;
        var t = w.House(target); if (t == null || w.House(coveter) == null) return false;
        int theirs = StrengthOf(w, target), ours = StrengthOf(w, coveter);
        return t.Treasury.Credits >= Math.Max(CovetCredits, CovetPerHull * Math.Max(1, theirs)) && ours >= Math.Max(3, 2 * theirs) && w.Holdings.Values.Any(h => h.OwnerId == target && h.IsPlanet);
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
                w.Log($"{head.Name} of {Nm(beaten)} sued for peace: the house had no world and no hull left.");
                w.Tell("info", text, "military", beaten);
                continue;
            }
            w.Log($"The war between {Nm(other)} and {Nm(beaten)} was over: {Nm(beaten)} had no world and no hull left, and sued for peace.");
            if (player != null && war.Involves(player)) continue;
            MakePeace(w, war.HouseA, war.HouseB, terms: true);
        }
    }
}
