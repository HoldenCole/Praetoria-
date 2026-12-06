using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What another house keeps by, and what it may spend (docs/WEALTH.md, "Houses that keep a reserve"; the persona loop, round 2, L-01: "The
/// other houses are still paupers ... Every house trade, bond, gift and suit is capped by those purses"). The other houses take in what the
/// player's house would from the same worlds and ventures (one reckoning, <see cref="Economy.Compute"/>); what kept them poor was a steward
/// who spent every hundred it had the turn it had it. Now a steward keeps a reserve and spends on what the house could do without only out
/// of what is above it (<see cref="Spare"/>):
/// <list type="bullet">
/// <item>the reserve is the most of: <see cref="CostYears"/> years of what the house pays out (its worlds' and ventures' keep, its fleets,
/// its loans); a fifth of what it is worth (<see cref="WorthPart"/>), so that coin is a fair share of its wealth; and <see cref="Least"/>;</item>
/// <item>fuel, a debt's instalment, a judgment, a loan to keep a war going and the year's dues are paid from the whole treasury; what pays
/// the house back (a building that pays, a colony, a venture, a share, a bond, a loan to another house) from the treasury above half the
/// reserve, for half the reserve may be held in what earns and can be sold or called; a building that pays nothing, a work, a hull, a
/// claim, a seat or a client only from what is spare;</item>
/// <item>of what it builds, what pays comes first, the best return first; a building that pays nothing only where it is wanted (a granary
/// for a restless world, a depot for a navy, guns and an arsenal at war);</item>
/// <item>clout past <see cref="CloutKept"/> is sold to the brokers, as the player may sell it.</item>
/// </list>
/// RNG-free.
/// </summary>
public static class NpcPurse
{
    /// <summary>The reserve's floor, in the books' hundreds (2,000 credits: a judgment and its keep-by).</summary>
    public const int Least = 20;
    /// <summary>Years of what the house pays out that its reserve holds.</summary>
    public const int CostYears = 2;
    /// <summary>The reserve holds at least one part in this of what the house is worth.</summary>
    public const int WorthPart = 5;
    /// <summary>The clout a steward keeps for suits and the year's goodwill; the rest is sold.</summary>
    public const int CloutKept = 12;

    /// <summary>What a house pays out in a year, in the books' hundreds: every line of its ledger that takes credits.</summary>
    public static int Outgoings(World w, House h, Economy eco, FleetSystem? fleets) =>
        -eco.Compute(w, h.Id, fleets).Lines.Where(l => l.Delta.Credits < 0).Sum(l => l.Delta.Credits);

    /// <summary>What a house keeps by before it spends on anything it could do without.</summary>
    public static int Reserve(World w, House h, Economy eco, FleetSystem? fleets) =>
        Math.Max(Least, Math.Max(CostYears * Outgoings(w, h, eco, fleets), Math.Max(0, h.Wealth) / WorthPart));

    /// <summary>What it may spend now on what it could do without: its treasury above the reserve (below nought when under it).</summary>
    public static int Spare(House h, int reserve) => h.Treasury.Credits - reserve;

    /// <summary>The reserve and its parts in words, for a house's page: "it keeps 6,200 by: a fifth of what it is worth".</summary>
    public static string Says(World w, House h, Economy eco, FleetSystem? fleets)
    {
        int costs = CostYears * Outgoings(w, h, eco, fleets), worth = Math.Max(0, h.Wealth) / WorthPart, r = Math.Max(Least, Math.Max(costs, worth));
        string why = r == worth && worth >= costs ? "a fifth of what it is worth" : r == costs ? $"{Counted.Years(CostYears)} of what it pays out" : "what every house keeps by";
        return $"it keeps {Money.Show(r)} by ({why}) and spends only what is above it";
    }

    /// <summary>Does a building pay: its yield at the usual prices is worth more than its keep.</summary>
    public static double Return(BuildingDef b) => ReturnTargets.Returns(b.Cost, b.Yield, new Resources(), b.Upkeep);

    /// <summary>Is a building that pays nothing wanted here: a granary on a restless world, a depot where the house keeps ships, guns and an
    /// arsenal in a war.</summary>
    public static bool Wanted(World w, House h, Holding at, BuildingDef b)
    {
        bool navy = w.Fleets.Values.Any(f => f.OwnerId == h.Id), war = w.Wars.Any(x => x.Involves(h.Id));
        return b.Id switch
        {
            Economy.GranaryId => at.Unrest >= 40,
            "helium_depot" or "supply_depot" => navy,
            "arsenal" or "bastion_guns" => war,
            _ => false
        };
    }
}
