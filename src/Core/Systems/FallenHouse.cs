using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A house that loses its last world (docs/GOALS.md, "A fallen house"). The review of the game found a house that had lost all its
/// land told so in one line of a year's summary, and offered nothing (docs/STEAM_REVIEW.md, item 6). The player's house holding no
/// world where it held one when last looked raises <see cref="Flag"/>, marked as news, for the report the_last_world_lost
/// (content/events/fallen.json), and writes the loss into the head's life. It is looked at as the year opens, after the fleets have
/// taken what they take (<see cref="Check"/>, so the report comes in the year the world falls and not the year after:
/// docs/PERSONA_PLAYTEST.md, D2), and again at the year's end (<see cref="Tick"/>), which also lowers the flag after the year that
/// follows. RNG-free.
/// </summary>
public static class FallenHouse
{
    public const string Flag = "the_last_world_lost", HeldKey = "worlds_held_last_year", ToldKey = "the_last_world_lost_told";

    /// <summary>The year's end: last year's news comes down, and the house is looked at again.</summary>
    public static void Tick(World w)
    {
        // news for the year it happens and the next, not for ever
        if (w.HasFlag(Flag) && w.Counter("mark:" + Flag) < w.Turn) { w.WorldFlags.Remove(Flag); w.WorldCounters.Remove("mark:" + Flag); }
        Check(w);
    }

    /// <summary>Whether the house has lost its last world since it was last looked at: if so the flag is raised, marked this year, and the
    /// loss is written into the head's life. True when it was raised now.</summary>
    public static bool Check(World w)
    {
        if (w.Protagonist is not { } p || w.House(p.HouseId) is not { } house) return false;
        int now = Goals.WorldsHeld(w, house.Id), before = w.Counter(HeldKey);
        w.WorldCounters[HeldKey] = now;
        if (before <= 0 || now > 0) return false;
        w.WorldFlags.Add(Flag); w.WorldCounters["mark:" + Flag] = w.Turn;
        string? name = LastLost(w, house.Id);
        LifeSystem.Note(w, p, LifeSystem.FallKind, name != null ? $"Lost {name}, the last world of the house." : "Lost the last world of the house.");
        return true;
    }

    /// <summary>The Fallen House's own fall, before the game opens (docs/LORE.md, "The Fallen House"): the start's head carries
    /// <see cref="FellFlag"/>, and in the first year the report of how the house fell, <c>how_the_house_fell</c>, is drawn as the year
    /// opens, beside the year's own report, by the world flag <see cref="OpeningFlag"/>.</summary>
    public const string FellFlag = "house_fell", OpeningFlag = "how_the_house_fell";

    /// <summary>The first year of a start whose head's house fell before it, and the report of the fall not yet raised.</summary>
    public static bool Opening(World w) => w.Turn == 1 && !w.InAcademy && w.Protagonist is { } p && p.Flags.Contains(FellFlag) && !w.HasFlag(OpeningFlag);
    /// <summary>Raise the flag the report of the fall is drawn by (it stays up, and the report is not repeatable).</summary>
    public static void Open(World w) => w.WorldFlags.Add(OpeningFlag);
    /// <summary>The second act of the fall (content/events/fallen_truth.json): from its sixth year the house that fell is dealt the next step of
    /// it as a year opens, at most one in <see cref="ActEvery"/> years, whatever else the year holds (the price trend, 2026-12-23: "then
    /// silence in V, VI").</summary>
    public const string ActFlag = "fall_second_act", ActKey = "fall_act_turn"; public const int ActFrom = 6, ActEvery = 2;
    public static bool ActDue(World w)
    {
        if (!w.HasFlag(OpeningFlag) || w.Turn < ActFrom) return false;
        w.WorldFlags.Add(ActFlag); return w.Turn - w.Counter(ActKey) >= ActEvery;
    }
    public static void Acted(World w) => w.WorldCounters[ActKey] = w.Turn;

    /// <summary>The unsigned orders come to the house that unsigned orders ruined in words that know it, and to every other house in the plain
    /// ones (the price trend, 2026-12-23: "The Unsigned Ledger comes to House Voss, ruined by exactly that, and the text does not know it").</summary>
    public const string LedgerReport = "the_unsigned_ledger";
    public static void NameLedger(World w) => w.WorldCounters[Events.EventEngine.VersionKey(LedgerReport)] = w.HasFlag(OpeningFlag) ? 1 : 0;

    /// <summary>The report of the fall is due: the flag is up and the report has not yet been drawn for it.</summary>
    public static bool Untold(World w) => w.HasFlag(Flag) && w.Counter(ToldKey) < w.Counter("mark:" + Flag);
    /// <summary>The report of the fall has been drawn into the year's reports.</summary>
    public static void Told(World w) => w.WorldCounters[ToldKey] = w.Turn;

    /// <summary>The world the house has just lost, by the wars' accounts of this year and the last, or the one world it is the former holder of.</summary>
    private static string? LastLost(World w, string houseId)
    {
        var changes = w.Wars.Concat(w.PastWars).SelectMany(x => x.Years.Where(y => y.Turn >= w.Turn - 1)).SelectMany(y => y.Changed)
            .Where(c => c.FromId == houseId && c.World).ToList();
        if ((changes.LastOrDefault(c => c.Seat) ?? changes.LastOrDefault()) is { } change) return change.Name;
        var former = w.Holdings.Values.Where(h => h.IsPlanet && h.FormerOwnerId == houseId && h.OwnerId != houseId).ToList();
        return former.Count == 1 ? former[0].Name : null;
    }
}
