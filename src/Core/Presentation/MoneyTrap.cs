using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// Where the money traps itself (docs/QOL_PLAYTEST.md 18; docs/MONEY.md, "When the money traps itself"): wealth that lies still with no
/// word said of it, and a project whose yearly shares the year ahead cannot carry. Notes, not alerts (docs/WEB_CLIENT.md, "Quiet by
/// default"): each is said where the choice is made, the ledger or the plate that begins the thing. The steward's half of it (the reserve
/// kept while the head's purse fills) is <see cref="HouseholdSystem.PurseWouldHelp"/>.
/// </summary>
public static class MoneyTrap
{
    /// <summary>Wealth is idle when the treasury and the purse together hold this many years of what the house spends, and at least
    /// <see cref="IdleFloor"/> (in the books' hundreds: 10,000 credits).</summary>
    public const int IdleYears = 5, IdleFloor = 100;

    /// <summary>What the house spends in the year ahead, in the books' hundreds: every standing cost in the ledger, what goes out this year
    /// only, and what the standing orders pay. What comes in is not set against it.</summary>
    public static int YearSpends(YearAhead ahead) =>
        ahead.Ledger.Lines.Sum(l => Math.Max(0, -l.Delta.Credits)) + ahead.Outgoings.Sum(o => Math.Max(0, o.cost.Credits)) + ahead.Orders.Sum(o => Math.Max(0, -o.delta.Credits));

    /// <summary>The note on idle wealth: the treasury and the head's purse hold far more than the year needs and the house owes nothing.
    /// Null otherwise.</summary>
    public static string? Idle(World w, House house, Character head, YearAhead? ahead)
    {
        if (ahead == null || house.Debt > 0 || house.Treasury.Total < 0) return null;
        int held = house.Treasury.Credits + Math.Max(0, head.Purse), spends = Math.Max(1, YearSpends(ahead));
        if (held < IdleFloor || held < IdleYears * spends) return null;
        string where = head.Purse > 0 ? $"The treasury and your purse hold {Money.Show(held)} between them" : $"The treasury holds {Money.Show(held)}";
        return $"{where}, {Counted.Years(held / spends)} of what the house spends ({Money.Show(spends)} a year). Money that lies still brings nothing in: "
             + "a venture on the Exchange, a building on a world or shares in a company would.";
    }

    /// <summary>What beginning a project would do to the year ahead (docs/QOL_PLAYTEST.md 18: "warn when a project's yearly shares would
    /// take the year ahead below nothing"): null when it costs at once or the year ahead carries its shares; otherwise the whole of what it
    /// costs, and what its share does: takes the top bar's small figure below nothing, or the treasury too, when the site would stall.</summary>
    /// <param name="ahead">The year ahead as it stands, before the project is begun.</param>
    public static string? Shares(World w, House house, YearAhead? ahead, Resources cost, int years)
    {
        if (ahead == null || years <= 1) return null;
        var split = ProjectSystem.Split(cost, years); var yearly = split.Yearly;
        long net = ahead.Exact, after = net - ((long)yearly.Credits * Money.PerUnit + yearly.Coin);   // to the single credit, as the top bar says it (docs/MONEY.md, "One ledger")
        // what the treasury would hold a year on: what it holds, less the first share paid now, with the year ahead and the next share
        var stalls = Resource.All.Where(r => yearly.Get(r) > 0 && house.Treasury.Get(r) - split.First.Get(r) + ahead.Net.Get(r) - yearly.Get(r) < 0).ToList();
        if (after >= 0 && stalls.Count == 0) return null;
        string whole = $"In all {CourtProjection.Bundle(cost)}: {CourtProjection.SharesSaid(cost, years)}.";
        if (stalls.Count > 0)
            return $"{whole} Its yearly share would take the treasury below nothing in {string.Join(" and ", stalls.Select(Resource.Label))} as the year turns, and the site would stall.";
        return $"{whole} Its yearly share would take the year ahead from {Money.SignedExact(net)} to {Money.SignedExact(after)}: the treasury would fall by that each year it is built.";
    }
}
