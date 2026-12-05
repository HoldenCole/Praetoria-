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
