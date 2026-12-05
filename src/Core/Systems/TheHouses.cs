using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Which houses "the houses" are, wherever a screen counts or ranks them (docs/STEAM_REVIEW.md, item 8, "Numbers disagree"): every house
/// with a name and a family on the rolls, of the Reach or gone into a state of its own, and never the raiders or a nation beyond the Reach.
/// A nation is not a house: it has worlds and fleets, but no family, no seat, no marriages and no place in the wealth of the houses, and it
/// is counted apart (<see cref="Nations"/>). Before this, the House window counted the houses without the nations ("of 31 houses") and
/// the Senate and the Houses window counted them with ("36 houses") in the same game. Now the House window's ranks and its wealth table,
/// the Senate, the Houses window, the Chronicle, the map and the advisers all count these, so the one number is the same on every screen.
/// Where a screen counts fewer (the houses that sit in the Senate, when some have broken away), its words say so ("29 of the 30 houses").
/// </summary>
public static class TheHouses
{
    /// <summary>Is this one of the houses: not the raiders, and not a house that stands for a nation beyond the Reach.</summary>
    public static bool Counts(string houseId) => !World.Outsider(houseId);

    /// <summary>The houses, in the order the world keeps them.</summary>
    public static IEnumerable<House> Of(World w) => w.Houses.Values.Where(h => Counts(h.Id));

    /// <summary>How many houses there are: the number every screen gives.</summary>
    public static int Count(World w) => w.Houses.Keys.Count(Counts);

    /// <summary>The houses that sit in the Senate: those of the Reach, not gone into a state of their own (docs/BREAKAWAY.md).</summary>
    public static IEnumerable<House> Sitting(World w) => Of(w).Where(h => PolitySystem.InReach(w, h.Id));

    /// <summary>The houses that stand for the nations beyond the Reach on the map: not houses, and counted apart from them.</summary>
    public static IEnumerable<House> Nations(World w) => w.Houses.Values.Where(h => w.Foreign(h.Id));

    /// <summary>The houses by standing: the rank of the title, then legitimacy, then the order of the rolls. The Houses window's list by
    /// rank and its "you stand 2nd of 30" read this one order, so the house said to stand second is the second row (persona playtest E10).</summary>
    public static List<House> ByStanding(World w, Func<string, int> rankOf) =>
        Of(w).OrderByDescending(h => rankOf(h.Title)).ThenByDescending(h => h.Legitimacy).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();
    /// <summary>A house's place by standing (<see cref="ByStanding"/>), the first being 1.</summary>
    public static int Standing(World w, House house, Func<string, int> rankOf) => 1 + Math.Max(0, ByStanding(w, rankOf).FindIndex(h => h.Id == house.Id));

    /// <summary>A house's place among the houses by one measure, the highest first: one more than the houses above it.</summary>
    public static int RankBy(World w, House house, Func<House, int> by)
    {
        int mine = by(house); return 1 + Of(w).Count(h => h.Id != house.Id && by(h) > mine);
    }

    /// <summary>The houses in words, with the nations apart: "30 houses", or "30 houses, and 5 nations beyond the Reach".</summary>
    public static string Says(World w)
    {
        int nations = Nations(w).Count();
        return Counted.Houses(Count(w)) + (nations > 0 ? $", and {Counted.Nations(nations)} beyond the Reach" : "");
    }
}
