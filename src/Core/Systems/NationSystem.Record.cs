using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Wars beyond in the record (docs/BEYOND.md, "Wars beyond in the record"; round 1, D-12): every war with a nation is written down as it
/// stands and kept once it ends, with its tally each year, its battles, the worlds taken and held, and how it ended, so the house's
/// "Your wars" lists the Senate's wars beyond and its own beside its wars with other houses.
/// </summary>
public sealed partial class NationSystem
{
    /// <summary>The record of the war being fought with this nation, begun if it is not yet.</summary>
    private static BeyondWar RecordFor(World w, Nation n, NationDef d)
    {
        var r = w.BeyondWars.LastOrDefault(x => x.NationId == n.Id && x.Ended == 0);
        if (r != null) return r;
        r = new BeyondWar { NationId = n.Id, Name = d.Name, Since = n.WarSince };
        w.BeyondWars.Add(r);
        return r;
    }

    /// <summary>The war's tally moves, and the move is written on its record where it happened (round 2, H-11: "the tally went from 0 to 3 to
    /// 0 to 7 in one turn ... No world, battle or raid was named"). Every point of a war beyond goes through here or <see cref="TallyTo"/>,
    /// so the change in a year is the sum of its named events.</summary>
    public static void Tally(World w, Nation n, int reach, int nation, string what, string place, string by = "")
    {
        if (!n.AtWar || reach + nation == 0) return;
        n.ScoreReach += reach; n.ScoreNation += nation;
        Write(w, n, what, place, by, reach, nation);
    }

    /// <summary>The Reach's side of the tally is raised to a mark (their capital taken, an invasion beaten), and written with what it moved by.</summary>
    public static void TallyTo(World w, Nation n, int reachAtLeast, string what, string place, string by = "")
    {
        if (!n.AtWar || n.ScoreReach >= reachAtLeast) return;
        int moved = reachAtLeast - n.ScoreReach; n.ScoreReach = reachAtLeast;
        Write(w, n, what, place, by, moved, 0);
    }

    private static void Write(World w, Nation n, string what, string place, string by, int reach, int nation)
    {
        var r = w.BeyondWars.LastOrDefault(x => x.NationId == n.Id && x.Ended == 0);
        if (r == null) { r = new BeyondWar { NationId = n.Id, Name = n.Id, Since = n.WarSince }; w.BeyondWars.Add(r); }
        r.Events.Add(new TallyEvent { Year = w.YearOfRecord, What = what, Place = place, By = by, Reach = reach, Nation = nation, ReachAfter = n.ScoreReach, NationAfter = n.ScoreNation });
    }

    /// <summary>One change of the tally in a line: "Raid on Cinderfall: 1 to them, 0 to 1"; "Battle at The Veil, won by House Voss: 2 to the Reach, 2 to 1".</summary>
    public static string TallySays(World w, TallyEvent e, string viewer)
    {
        string Who(string id) => id.Length == 0 ? "" : id == viewer ? "your fleets" : w.House(id)?.Name ?? id;
        string pts = e.Reach > 0 ? $"{e.Reach} to the Reach" : $"{e.Nation} to them";
        string what = e.What switch
        {
            "battle" => e.Reach > 0 ? $"Battle at {e.Place}, won{(e.By.Length > 0 ? " by " + Who(e.By) : "")}" : $"Battle at {e.Place}, lost{(e.By.Length > 0 ? " by " + Who(e.By) : "")}",
            "raid" => $"Raid on {e.Place}",
            "sack" => $"{e.Place} sacked{(e.By.Length > 0 ? " by " + Who(e.By) : "")}",
            "world" => e.Reach > 0 ? $"{e.Place} taken{(e.By.Length > 0 ? " by " + Who(e.By) : "")}" : $"{e.Place} taken by them",
            "capital" => $"Their capital, {e.Place}, taken{(e.By.Length > 0 ? " by " + Who(e.By) : "")}",
            "sweep" => $"{(e.By.Length > 0 ? Cap1(Who(e.By)) : "A fleet of the Reach")} swept their lanes unopposed",
            "beaten" => $"The invasion beaten{(e.By.Length > 0 ? " by " + Who(e.By) : "")}{(e.Place.Length > 0 ? ": " + e.Place : "")}",
            _ => Cap1(e.What),
        };
        return $"{what}: {pts}, {e.ReachAfter} to {e.NationAfter}.";
    }

    /// <summary>What a war's tally did in a year, event by event, for the year in brief and the Beyond tab.</summary>
    public static List<TallyEvent> TallyIn(World w, string nationId, int year) =>
        (w.BeyondWars.LastOrDefault(x => x.NationId == nationId && x.Ended == 0) ?? w.BeyondWars.LastOrDefault(x => x.NationId == nationId))?.Events.Where(e => e.Year == year).ToList() ?? new();

    /// <summary>What the war stands at now, written on its record: whose it is, who moved it, the tally, and each house's battles.</summary>
    private static void Note(World w, Nation n, NationDef d, BeyondWar r)
    {
        if (r.Name == r.NationId) r.Name = d.Name;
        if (n.WarOf.Length > 0) r.WarOf = n.WarOf;
        if (n.MovedBy.Length > 0) r.MovedBy = n.MovedBy;
        r.OnMap |= n.OnMap; r.ScoreReach = n.ScoreReach; r.ScoreNation = n.ScoreNation;
        foreach (var h in w.Houses.Keys.Where(w.OfTheReach).OrderBy(h => h, StringComparer.Ordinal))
        {
            int fought = w.Counter(FoughtKey(h, n.Id)), won = w.Counter(WinsKey(h, n.Id));
            if (fought > 0) r.Fought[h] = fought; if (won > 0) r.Won[h] = won;
        }
    }

    /// <summary>As the year turns: the year's account of each war beyond being fought.</summary>
    private static void Chronicle(World w, Nation n, NationDef d)
    {
        if (!n.AtWar) return;
        var r = RecordFor(w, n, d); Note(w, n, d, r);
        if (r.Years.Any(y => y.Turn == w.Turn)) return;
        var fought = w.Battles.Where(b => b.Turn == w.Turn && n.OnMap && b.Involves(n.HouseId)).ToList();
        r.Years.Add(new BeyondYear
        {
            Turn = w.Turn, ScoreReach = n.ScoreReach, ScoreNation = n.ScoreNation,
            Battles = fought.Count, WonByReach = fought.Count(b => b.WinnerId != n.HouseId),
            Taken = n.OnMap ? Worlds(w, d).Count(x => w.Holding(x.Id) is { } hx && hx.OwnerId != n.HouseId && w.OfTheReach(hx.OwnerId)) : 0,
            Held = n.OnMap ? w.Holdings.Values.Count(x => x.IsPlanet && x.OwnerId == n.HouseId && x.FormerOwnerId.Length > 0 && w.OfTheReach(x.FormerOwnerId)) : 0,
            Fought = new Dictionary<string, int>(r.Fought), Won = new Dictionary<string, int>(r.Won),
        });
    }

    /// <summary>The war is over: its record is closed with how it ended and the chronicle's line of it (read before the war's counters are struck).</summary>
    private static void CloseRecord(World w, Nation n, NationDef d)
    {
        var r = RecordFor(w, n, d); Note(w, n, d, r);
        r.Ended = w.Turn; r.Peace = n.LastPeace;
        r.Ending = w.History.LastOrDefault(h => h.Turn == w.Turn && h.Text.Contains(Counted.Bare(d.Name), StringComparison.Ordinal))?.Text ?? "";
    }

    /// <summary>The wars beyond a house fought, standing first and then the latest ended. A war begun this year, whose first year has
    /// not turned, is read from the nation as it stands (and not kept).</summary>
    public static List<BeyondWar> RecordOf(World w, string houseId, Func<string, string>? nameOf = null)
    {
        var list = w.BeyondWars.Where(r => r.Of(houseId)).ToList();
        if (nameOf != null) foreach (var r in list.Where(r => r.Name == r.NationId)) r.Name = nameOf(r.NationId);   // a record begun by a tally event, before its year turned
        foreach (var n in w.Nations.Where(n => n.AtWar && Foe(w, n, houseId) && !w.BeyondWars.Any(r => r.NationId == n.Id && r.Ended == 0)).OrderBy(n => n.Id, StringComparer.Ordinal))
            list.Add(new BeyondWar { NationId = n.Id, Name = nameOf?.Invoke(n.Id) ?? n.Id, Since = n.WarSince, WarOf = n.WarOf, MovedBy = n.MovedBy, OnMap = n.OnMap, ScoreReach = n.ScoreReach, ScoreNation = n.ScoreNation });
        return list.OrderBy(r => r.Ended == 0 ? 0 : 1).ThenByDescending(r => r.Ended).ThenByDescending(r => r.Since).ToList();
    }

    private static string Whose(World w, BeyondWar r, string viewer) =>
        r.WarOf.Length > 0 ? (r.WarOf == viewer ? "your house's own war" : $"{w.House(r.WarOf)?.Name ?? r.WarOf}'s own war")
        : r.MovedBy.Length > 0 ? (r.MovedBy == viewer ? "the Reach's war, which you moved in the Senate" : $"the Reach's war, moved by {w.House(r.MovedBy)?.Name ?? r.MovedBy}")
        : "the Reach's war";

    /// <summary>The war in a line: with whom, whose, since when, and the tally; and, once ended, how it ended.</summary>
    public static string RecordSays(World w, BeyondWar r, string viewer)
    {
        var live = r.Standing ? w.Nations.FirstOrDefault(n => n.Id == r.NationId && n.AtWar) : null;   // a standing war's tally as it is now
        string head = r.Standing
            ? $"At war with {Counted.Mid(r.Name)} since year {r.Since}: {Whose(w, r, viewer)}. The tally stands {live?.ScoreReach ?? r.ScoreReach} to {live?.ScoreNation ?? r.ScoreNation}."
            : $"The war with {Counted.Mid(r.Name)} is over: {Whose(w, r, viewer)}, from year {r.Since} to year {r.EndedYear}. The tally stood {r.ScoreReach} to {r.ScoreNation}.";
        int fought = r.Fought.GetValueOrDefault(viewer), won = r.Won.GetValueOrDefault(viewer);
        string mine = fought > 0 ? $" Your fleets fought {Counted.Of(fought, "battle")} in it and won {won}." : "";
        return head + mine + (!r.Standing && r.Ending.Length > 0 ? " " + r.Ending : "");
    }

    /// <summary>One year of it: the tally and how it moved, the battles on the map, your fleets' part, and the worlds held each way.</summary>
    public static string YearSays(World w, BeyondWar r, BeyondYear y, string viewer)
    {
        int i = r.Years.IndexOf(y); var prev = i > 0 ? r.Years[i - 1] : null;
        var parts = new List<string> { $"The tally {y.ScoreReach} to {y.ScoreNation}{(prev != null ? $"; it was {prev.ScoreReach} to {prev.ScoreNation}" : "")}." };
        if (y.Battles > 0) parts.Add($"{Counted.Of(y.Battles, "battle")} on the map, {y.WonByReach} won by the Reach.");
        int fought = y.Fought.GetValueOrDefault(viewer) - (prev?.Fought.GetValueOrDefault(viewer) ?? 0), won = y.Won.GetValueOrDefault(viewer) - (prev?.Won.GetValueOrDefault(viewer) ?? 0);
        if (fought > 0) parts.Add($"Your fleets fought {Counted.Of(fought, "battle")} and won {won}.");
        if (y.Taken > 0 || y.Held > 0) parts.Add($"Of their worlds the Reach holds {y.Taken}; of the Reach's they hold {y.Held}.");
        return string.Join(" ", parts);
    }
}
