using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Posts a death or a succession empties (docs/HOUSEHOLD.md, "Posts a death empties"; docs/QOL_PLAYTEST.md, item 11 and bug B6). The long
/// game found a steward's seat empty for four years with 24,000 unspent, and a dead man in a governor's chair for five. Now a death clears
/// every post the dead held at once: a world's governing in any house (another house names its next at once; the player's waits for the
/// player), and in the player's house the council seat and the place at court. A succession lapses whatever the new head held that a head
/// does not hold. Each post of the player's house so emptied is kept here as a vacancy, an alert with the best of the house to take it
/// (<see cref="Presentation.EmptyPosts"/>), until it is filled or <see cref="Years"/> have gone. The post's standing orders stay with the
/// house (<see cref="House.PostOrders"/>). RNG-free.
/// </summary>
public static class Vacancies
{
    public const string Council = "council", Governor = "governor", Court = "court", Admiral = "admiral", Captain = "captain";
    /// <summary>How long an empty post is called to the player's notice.</summary>
    public const int Years = 3;

    /// <summary>A death: the posts of the dead are empty from this day, not from the day someone is named in their place.</summary>
    public static void Died(World w, Character c)
    {
        string? mine = w.Protagonist?.HouseId;
        foreach (var h in w.Holdings.Values.Where(h => h.GovernorId == c.Id).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            h.GovernorId = "";
            if (h.OwnerId == mine) { if (h.IsPlanet) Mark(w, Governor, h.Id, c.Id, "death"); }
            else if (w.House(h.OwnerId) is { } other && Ablest(w, other) is { } next) h.GovernorId = next.Id;   // another house names its next at once
        }
        // a squadron of the house whose admiral died: its command is empty too, and filled with the rest (the persona playtest, round 1,
        // I-15: "governor of Highmarch, governor of The Spire, admiral of the 2nd Squadron, and steward"); the fleet itself is not touched
        if (mine != null) foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine && f.AdmiralId == c.Id).OrderBy(f => f.Id, StringComparer.Ordinal)) Mark(w, Admiral, f.Id, c.Id, "death");
        if (mine == null || c.HouseId != mine || w.House(mine) is not { } house) return;
        foreach (var d in house.Duties.Where(d => d.HolderId == c.Id).ToList()) { HouseholdSystem.KeepOrders(house, d); house.Duties.Remove(d); Mark(w, Council, d.Role, c.Id, "death"); }
        foreach (var r in house.Court.Where(r => r.KinId == c.Id).ToList()) { house.Court.Remove(r); Mark(w, Court, r.Role, c.Id, "death"); }
    }

    /// <summary>One of the house sent out of every post of it they hold, for a cause (the persona playtest, round 2, M-03: "'Let her return the
    /// coin and resign': Mira stays steward"): the posts are empty from this day, with a line that says so, and called to notice as a death's
    /// are. <paramref name="why"/> finishes "... has left it, ...". Returns the posts' names.</summary>
    public static List<string> Dismissed(World w, Character c, string why)
    {
        var left = new List<string>(); string? mine = w.Protagonist?.HouseId;
        if (mine == null || c.HouseId != mine || w.House(mine) is not { } house) return left;
        foreach (var d in house.Duties.Where(d => d.HolderId == c.Id).ToList())
        {
            HouseholdSystem.KeepOrders(house, d); house.Duties.Remove(d); Mark(w, Council, d.Role, c.Id, "dismissed");
            left.Add($"the {HouseholdSystem.RoleName(d.Role).ToLowerInvariant()}'s seat");
        }
        foreach (var r in house.Court.Where(r => r.KinId == c.Id).ToList()) { house.Court.Remove(r); Mark(w, Court, r.Role, c.Id, "dismissed"); left.Add("a place at court"); }
        if (left.Count > 0) w.Log($"{Presentation.PurseBook.Cap(string.Join(" and ", left))} of {house.Name} {(left.Count == 1 ? "was" : "were")} empty: {c.Name} had left {(left.Count == 1 ? "it" : "them")}, {why}.");
        return left;
    }

    /// <summary>A world taken in war, freed, or ceded: whoever governed it for the house it was taken from governs it no more (round 1, D-27:
    /// "Rowena Thalen is now the governor of the world I took from her"). The player's house names its own, the post called to notice as a
    /// death's is; another house names its ablest at once. A governor already of the new holder's house stays.</summary>
    public static void Taken(World w, Holding h, string leftById)
    {
        if (w.Char(h.GovernorId) is { Alive: true } gov && gov.HouseId == h.OwnerId) return;
        h.GovernorId = "";
        if (h.OwnerId == w.Protagonist?.HouseId) { if (h.IsPlanet) Mark(w, Governor, h.Id, leftById, "taken"); }
        else if (w.House(h.OwnerId) is { } house && !World.Outsider(house.Id) && Ablest(w, house) is { } next) h.GovernorId = next.Id;
    }

    /// <summary>The seat passes: a head holds no seat of the council and no place at court, so what the new head held lapses, and is
    /// empty for whoever the head names.</summary>
    public static void HandedOver(World w, Character heir)
    {
        if (w.House(heir.HouseId) is not { } house) return;
        foreach (var d in house.Duties.Where(d => d.HolderId == heir.Id).ToList())
        {
            HouseholdSystem.KeepOrders(house, d); house.Duties.Remove(d); Mark(w, Council, d.Role, heir.Id, "seat");
            w.Log($"{heir.Name} was head of {house.Name} now, and the {HouseholdSystem.RoleName(d.Role).ToLowerInvariant()}'s work wanted someone else.");
        }
        foreach (var r in house.Court.Where(r => r.KinId == heir.Id).ToList()) { house.Court.Remove(r); Mark(w, Court, r.Role, heir.Id, "seat"); }
    }

    public static void Mark(World w, string kind, string id, string leftById, string why)
    {
        w.Vacancies.RemoveAll(v => v.Kind == kind && v.Id == id);
        w.Vacancies.Add(new Vacancy { Kind = kind, Id = id, Turn = w.Turn, LeftById = leftById, Why = why });
    }

    /// <summary>Whether the post is empty still.</summary>
    public static bool Empty(World w, Vacancy v)
    {
        if (w.Protagonist is not { } p || w.House(p.HouseId) is not { } house) return false;
        return v.Kind switch
        {
            Council => house.Duty(v.Id) == null,
            Governor => w.Holding(v.Id) is { } h && h.OwnerId == house.Id && w.Char(h.GovernorId) is not { Alive: true },
            Court => house.Position(v.Id) == null,
            Admiral => w.Fleets.TryGetValue(v.Id, out var f) && f.OwnerId == house.Id && w.Char(f.AdmiralId) is not { Alive: true },
            _ => false
        };
    }

    /// <summary>Whether a post a death left (<see cref="DeathRecord.Posts"/>) is empty still. One that says not which post it was (an office of
    /// the Reach, or a game saved before posts were named) counts as empty only in the year of the death and the next, while its report is read (dynast B5).</summary>
    public static bool Empty(World w, DeathPost post, int diedIn) => post.Kind switch
    {
        "" => diedIn >= w.YearOfRecord - 1,
        Captain => w.Fleets.TryGetValue(post.Id, out var f) && f.OwnerId == w.Protagonist?.HouseId && w.Char(f.CaptainId) is not { Alive: true },
        _ => Empty(w, new Vacancy { Kind = post.Kind, Id = post.Id })
    };

    /// <summary>The posts emptied in the last <see cref="Years"/> years that are empty still, the oldest first.</summary>
    public static List<Vacancy> Open(World w) => w.Vacancies.Where(v => w.Turn - v.Turn <= Years && Empty(w, v)).ToList();

    /// <summary>At the year's end: what has been filled, or has stood empty too long to call for notice, is let go.</summary>
    public static void Sweep(World w) => w.Vacancies.RemoveAll(v => !Empty(w, v) || w.Turn - v.Turn >= Years);

    /// <summary>Whom another house names to a world's governing: the ablest of it at administration, the head counted.</summary>
    private static Character? Ablest(World w, House house) =>
        w.LivingCharacters().Where(x => x.HouseId == house.Id && x.Age >= DynastySystem.AgeOfMajority && !x.Flags.Contains(DynastySystem.HiddenFlag))
            .OrderByDescending(x => x.Skill("administration")).ThenByDescending(x => x.Age).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
}
