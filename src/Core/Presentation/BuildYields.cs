using Praetoria.Core.Galaxy;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What a thing that could be built would bring a year where it would stand, what it would cost to keep, what that is worth at
/// this year's prices, and how many years until it has paid for itself (docs/QOL_PLAYTEST.md 8: "the build list gives the cost but not
/// what a building yields"). Every figure is reckoned the way the ledger reckons the thing once it stands: a building that works a
/// deposit brings up richness-many of its good; one of the world's own is scaled by the world's prosperity and cut by raiders on the
/// lanes, as the world's line in the ledger is; a work on a body is neither (<see cref="SystemWorks.Lines"/>).</summary>
/// <param name="Yield">What it brings a year at level I, before its keep.</param>
/// <param name="Upkeep">What it costs to keep a year.</param>
/// <param name="Net">The year's yield less its keep, scaled as the ledger scales it.</param>
/// <param name="Worth">The net at this year's prices, in the books' hundreds (<see cref="Economy.WorthOf(World, Resources)"/>).</param>
/// <param name="CostWorth">What it costs, at this year's prices, in the books' hundreds.</param>
public sealed record BuildYield(Resources Yield, Resources Upkeep, Resources Net, double Worth, double CostWorth)
{
    /// <summary>The net at the market's price, where <see cref="Worth"/> is at the price the house would get (<see cref="HouseValue.ForHouse"/>);
    /// NaN where it is the market's own.</summary>
    public double AtMarket { get; init; } = double.NaN;
    /// <summary>Where the house's own output of a good would weigh on its price, the words for it; "" otherwise.</summary>
    public string Flood { get; init; } = "";
    /// <summary>How the worth at the house's price is made, good by good; "" at the market's price.</summary>
    public string SaleSays { get; init; } = "";
    /// <summary>Whether the worth is at the price the house would get, not the market's.</summary>
    public bool AtSale => !double.IsNaN(AtMarket);
    /// <summary>The worth a year at the market's price, to the nearest hundred.</summary>
    public int MarketPerYear => (int)Math.Round(AtSale ? AtMarket : Worth);
    /// <summary>The worth a year to the nearest hundred, as the ledger shows a line.</summary>
    public int PerYear => (int)Math.Round(Worth);
    /// <summary>The worth a year to the single credit: the figure the payback is reckoned from, and the one the build list shows beside it,
    /// so the two agree (the Paradox player's E-06: "clears +200 a year, pays back in 29 years", the true figure about +152).</summary>
    public long PerYearExact => (long)Math.Round(Worth * Money.PerUnit);
    /// <summary>The worth a year at the market's price, to the single credit (beside <see cref="PerYearExact"/>, at the house's own price).</summary>
    public long MarketPerYearExact => (long)Math.Round((AtSale ? AtMarket : Worth) * Money.PerUnit);
    /// <summary>What the prosperity it adds to its world would bring the house a year once the world has climbed to it, in the books'
    /// hundreds: the world's own line and the house's ventures in its system, scaled up (<see cref="Economy.ProsperityLift"/>). 0 where it
    /// adds none, or where it is not reckoned.</summary>
    public double Lift { get; init; }
    /// <summary>Where the world's prosperity settles without it and with it, where <see cref="Lift"/> is reckoned.</summary>
    public int LiftFrom { get; init; }
    public int LiftTo { get; init; }
    /// <summary>The lift a year to the single credit.</summary>
    public long LiftExact => (long)Math.Round(Lift * Money.PerUnit);
    /// <summary>Whether the lift was reckoned: it adds prosperity to a world of the house.</summary>
    public bool Lifts => LiftTo > LiftFrom;
    /// <summary>What it clears a year and what it lifts the world by, to the single credit: what the payback is reckoned from.</summary>
    public long AllExact => PerYearExact + LiftExact;
    /// <summary>Whether it pays for itself at all at this year's prices: a credit a year or more, its lift counted.</summary>
    public bool Pays => AllExact >= 1;
    /// <summary>Years until it has paid for itself, its lift counted; infinity when it never does.</summary>
    public double Payback => Pays ? CostWorth / (Worth + Lift) : double.PositiveInfinity;
    /// <summary>Whole years until it has paid for itself (rounded up), or <see cref="int.MaxValue"/> when it never does: a key to sort by.</summary>
    public int PaybackYears => Pays ? Math.Max(1, (int)Math.Ceiling(Payback - 1e-9)) : int.MaxValue;
    /// <summary>"9 years", or "never" (at these prices).</summary>
    public string PaysBack => Pays ? Counted.Years(PaybackYears) : "never";
}

public static class BuildYields
{
    /// <summary>One of <see cref="SystemWorks.BuildableOn"/>, on the home world it would stand on.</summary>
    public static BuildYield Of(World w, Holding planet, SystemWorks.Buildable b) =>
        b.Work != null ? OfWork(w, w.Galaxy?.System(planet.SystemId), b.Work) : OfBuilding(w, planet, b.Building!);

    /// <summary>The prosperity a thing that could be built adds to where the world settles: every building of the world's own adds
    /// <see cref="Economy.ProsperityPerBuilding"/>, a work what it says.</summary>
    public static int ProsperityOf(SystemWorks.Buildable b) => b.Work != null ? Math.Max(0, b.Work.Prosperity) : b.Building != null ? Economy.ProsperityPerBuilding : 0;

    /// <summary><paramref name="y"/> with what the prosperity it adds to <paramref name="planet"/> would bring the house a year, reckoned
    /// from the house's own lines there (<see cref="Economy.ProsperityLift"/>): a world with the house's ventures around it gains more by a
    /// building than a bare one.</summary>
    public static BuildYield Lifted(World w, Economy? econ, Ledger? ledger, Holding planet, SystemWorks.Buildable b, BuildYield y) =>
        Lifted(w, econ, ledger, planet.OwnerId, planet, ProsperityOf(b), y);
    /// <summary>The same for <paramref name="points"/> of prosperity on <paramref name="planet"/>, reckoned for <paramref name="houseId"/>:
    /// a work in another house's system lifts only the house's ventures there.</summary>
    public static BuildYield Lifted(World w, Economy? econ, Ledger? ledger, string houseId, Holding? planet, int points, BuildYield y)
    {
        if (econ == null || ledger == null || planet == null || points <= 0 || !planet.IsPlanet) return y;
        var (worth, from, to) = econ.ProsperityLift(w, ledger, planet, points, houseId);
        return y with { Lift = worth, LiftFrom = from, LiftTo = to };
    }

    /// <summary>What the lift is, said: "prosperity settles at 65, not 62: +70 a year on the world's own line and your 2 ventures here", or
    /// that it settles at the height already; "" where nothing is reckoned.</summary>
    public static string LiftSays(World w, Holding? planet, BuildYield y, int points, string? houseId = null, Data.HoldingCatalog? cat = null)
    {
        if (planet == null || points <= 0 || !planet.IsPlanet) return "";
        houseId ??= planet.OwnerId; bool own = planet.OwnerId == houseId;
        if (!y.Lifts) return y.LiftFrom >= 100 ? $"{planet.Name}'s prosperity already settles at 100, the height: the {points} points it adds bring nothing more" : "";
        int ventures = w.Businesses.Values.Count(b => b.OwnerId == houseId && b.SystemId == planet.SystemId && b.CompanyId.Length == 0);
        string your = ventures == 1 ? "your venture" : $"your {ventures} ventures";
        string on = own ? "the world's own line" + (ventures > 0 ? $" and {your} in the system" : "") : $"{your} in the system";
        string draws = own && (cat?.Spec(planet.Specialization)?.PopGrowth ?? 0) > 0 && y.LiftFrom < Economy.ThrivingAt && y.LiftTo >= Economy.ThrivingAt ? $"; and thriving at {Economy.ThrivingAt}, it draws people: a point more of growth a year" : "";   // growth from a building (docs/ALIVE_PLAN.md, item 4)
        return $"{planet.Name}'s prosperity settles at {y.LiftTo}, not {y.LiftFrom}: {Money.SignedExact(y.LiftExact)} a year on {on}, at this year's prices{draws}";
    }

    /// <summary>A work on a body of a system: richness-many of the good of its deposit, less its keep, unscaled (the ledger's
    /// <see cref="SystemWorks.Lines"/>).</summary>
    public static BuildYield OfWork(World w, StarSystem? sys, WorkDef d, int level = 1)
    {
        var y = new Resources(); var keep = new Resources(); var net = new Resources(); level = Math.Max(1, level);
        foreach (var r in Resource.All)
        {
            y.Set(r, (d.Deposit == r ? d.Yield.Get(r) * Math.Max(1, sys?.Deposit(r) ?? 0) : d.Yield.Get(r)) * level);
            keep.Set(r, d.Upkeep.Get(r) * level); net.Set(r, y.Get(r) - keep.Get(r));
        }
        if (sys != null && GreatWorks.Expected(w, d, sys.Id) is > 0 and var more) { y.Credits += more; net.Credits += more; }   // a bank's interest, an exchange's fee, a hub's trade
        return new BuildYield(y, keep, net, Economy.WorthOf(w, net), Economy.WorthOf(w, d.Cost));
    }

    /// <summary>One of a world's own buildings, as the world's line in the ledger reckons it (<see cref="Economy.Compute"/>): its yield
    /// (richness-many where it works a deposit) less its keep, credits and materials scaled by the world's prosperity (par at 50) and cut
    /// by raiders on the region's lanes, men by the world's unrest.</summary>
    public static BuildYield OfBuilding(World w, Holding planet, BuildingDef d)
    {
        var sys = w.Galaxy?.System(planet.SystemId);
        int lawless = sys != null && w.Regions.TryGetValue(sys.RegionId, out var rs) ? rs.Lawlessness : 0;
        var y = new Resources(); var keep = new Resources(); var net = new Resources();
        foreach (var r in Resource.All)
        {
            y.Set(r, d.RequiresDeposit == r ? d.Yield.Get(r) * Math.Max(1, sys?.Deposit(r) ?? 0) : d.Yield.Get(r));
            keep.Set(r, d.Upkeep.Get(r));
            int v = y.Get(r) - keep.Get(r);
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0) v = v * (50 + planet.Prosperity) / 100;
            if ((r == Resource.Credits || r == Resource.Materials) && v > 0 && lawless > 0) v = v * (200 - lawless) / 200;
            if (r == Resource.Manpower && v > 0) v = v * (100 - planet.Unrest) / 100;
            net.Set(r, v);
        }
        return new BuildYield(y, keep, net, Economy.WorthOf(w, net), Economy.WorthOf(w, d.Cost));
    }

    /// <summary>What a building does where it stands, at its level, for its name's tooltip wherever it is shown, the system's panel and
    /// the House window's slots alike (round 4, the newcomer, C14: the Patronage Office's tooltip on House, Estate was its name alone):
    /// "Opens your own market: ... · +2 clout a year · upkeep 200 credits".</summary>
    public static string Does(BuildingDef d, TradeRules? t, int level = 1)
    {
        var parts = new List<string>(); var y = new Resources(); var keep = new Resources(); level = Math.Max(1, level);
        foreach (var r in Resource.All) { y.Set(r, d.Yield.Get(r) * level); keep.Set(r, d.Upkeep.Get(r) * level); }
        string perPoint = d.RequiresDeposit != null ? " for each point of the deposit" : "";
        if (!y.IsEmpty()) parts.Add(CourtProjection.SignedBundle(y) + " a year" + perPoint);
        if (!keep.IsEmpty()) parts.Add($"upkeep {CourtProjection.Bundle(keep)}");
        if (d.Defense > 0) parts.Add($"defence +{d.Defense * 100:0}% to fleets defending here");
        if (d.Id == Economy.GranaryId) parts.Insert(0, $"unrest eases {Economy.GranaryCalm} more each year");
        if (d.Id == "supply_depot") parts.Insert(0, "your fleets are in supply within 2 lanes of here, not 1");
        if (d.Id == FleetSystem.DepotId) parts.Insert(0, FleetSystem.DepotDoes);
        string counted = parts.Count == 0 ? "Nothing that is counted." : string.Join(" · ", parts);
        return t != null && TradeTermsOf.Opens(t, d.Id) is { Length: > 0 } opens ? char.ToUpperInvariant(opens[0]) + opens[1..] + " · " + counted : counted;   // what it does on the Exchange (K-06)
    }

    /// <summary>What else it does, that the ledger does not count: defence, a depot, room for people, calm, prosperity, legitimacy.</summary>
    public static string Besides(SystemWorks.Buildable b, TradeRules? t = null, World? w = null, string systemId = "")
    {
        var parts = new List<string>();
        if (b.Work is { } d)
        {
            if (d.Defense > 0) parts.Add($"defence +{d.Defense:0.##}");
            if (d.Depot) parts.Add("supplies fleets as a depot");
            if (d.Population > 0) parts.Add($"room for more people (+{d.Population} on the world's scale)");
            if (d.Prosperity != 0) parts.Add($"prosperity {(d.Prosperity > 0 ? "+" : "−")}{Math.Abs(d.Prosperity)}");
            if (d.Unrest != 0) parts.Add(d.Unrest < 0 ? $"unrest −{-d.Unrest} a year" : $"unrest +{d.Unrest} a year");
            if (d.Legitimacy > 0) parts.Add($"legitimacy +{d.Legitimacy} when finished");
            if (d.Seats > 0) parts.Add($"weight in the Senate +{d.Seats}");
            if (d.Loyalty > 0) parts.Add($"the world's governor's loyalty +{d.Loyalty}");
            if (d.Effect.Length > 0 && w != null) parts.Add(GreatWorks.Says(w, d, systemId));
        }
        else if (b.Building is { } bd)
        {
            if (t != null && TradeTermsOf.Opens(t, bd.Id, w, w?.Protagonist?.HouseId) is { Length: > 0 } opens) parts.Add(opens);   // what it does on the Exchange (round 1, K-06), or that the house's market is open already (round 4, I21)
            if (bd.Id == Economy.GranaryId) parts.Add($"unrest eases {Economy.GranaryCalm} more each year");
            if (bd.Id == "supply_depot") parts.Add("your fleets are in supply within 2 lanes of here, not 1");
            if (bd.Id == FleetSystem.DepotId) parts.Add(FleetSystem.DepotDoes);
            if (bd.Defense > 0) parts.Add($"defence +{bd.Defense * 100:0}% to fleets defending here");
        }
        return string.Join(" · ", parts);
    }
}
