using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What buying the goods a house lacks for something would cost (docs/QOL_PLAYTEST.md 20: "buy the shortfall on a plate locked
/// for want of goods"). <see cref="Missing"/> is the goods it lacks, never credits; <see cref="Exact"/> what they come to on the Exchange,
/// to the single credit, at the price the house pays (its spread, the law of trade, each order's own weight); <see cref="Refusal"/> why it
/// cannot be done in one click, or null.</summary>
public sealed record ShortfallQuote(Resources Missing, long Exact, string? Refusal)
{
    /// <summary>The goods it lacks, said: "4 materials and 1 rare earths".</summary>
    public string Says => string.Join(" and ", Resource.All.Where(r => Missing.Get(r) > 0).Select(r => $"{Money.Of(r, Missing.Get(r))} {Resource.Label(r)}"));
    public bool Any => Resource.All.Any(r => Missing.Get(r) > 0);
}

/// <summary>Buying what is missing: one order for each good a cost needs and the house does not hold, at the Exchange's price.</summary>
public static class Shortfall
{
    /// <summary>The goods (not credits) a cost needs beyond what the house holds.</summary>
    public static Resources Missing(House house, Resources cost)
    {
        var m = new Resources();
        foreach (var r in Resource.All) if (r != Resource.Credits && cost.Get(r) > house.Treasury.Get(r)) m.Set(r, cost.Get(r) - house.Treasury.Get(r));
        return m;
    }

    /// <summary>What a thing asks for on the day it is begun: the first year's share when it is built over years, else all of it.</summary>
    public static Resources Now(Resources cost, int years) => years > 1 ? ProjectSystem.Split(cost, years).First : cost.Clone();

    /// <summary>Whether want of goods is what stops a thing (its refusal is the treasury's "… short" for what it asks on the day, and some
    /// of what is short is goods, not credits): the plates that offer to buy the shortfall show only then.</summary>
    public static bool ForWant(House house, Resources now, string? refusal)
    {
        if (refusal == null) return false;
        string s = house.Treasury.Short(now);
        if (s.Length == 0 || !refusal.StartsWith(s, StringComparison.Ordinal)) return false;
        var m = Missing(house, now); return Resource.All.Any(r => m.Get(r) > 0);
    }

    /// <summary>What buying the goods <paramref name="cost"/> lacks would come to, and why it cannot be done. The treasury must hold their
    /// price and, after it, the credits the thing itself costs: buying goods for something the treasury cannot then pay for is no help.</summary>
    public static ShortfallQuote Quote(World w, TradeRules t, string houseId, Resources cost)
    {
        var house = w.House(houseId); if (house == null) return new ShortfallQuote(new Resources(), 0, "no house");
        var missing = Missing(house, cost);
        if (Resource.All.All(r => missing.Get(r) == 0)) return new ShortfallQuote(missing, 0, "nothing is missing");
        long exact = 0;
        foreach (var r in Resource.All)
        {
            int n = missing.Get(r); if (n <= 0) continue;
            if (r == Resource.Influence) return new ShortfallQuote(missing, 0, "clout is not sold on the Exchange");
            var q = MarketSystem.QuoteBuy(w, t, houseId, r, n);
            if (q.Exact <= 0 && q.Refusal != null) return new ShortfallQuote(missing, 0, $"{Resource.Label(r)}: {q.Refusal}");
            exact += q.Exact;
        }
        long need = exact + (long)Math.Max(0, cost.Credits) * Money.PerUnit;
        if (house.Treasury.Total < exact) return new ShortfallQuote(missing, exact, $"the goods cost {Money.Exact(exact)} and the treasury holds {Money.Held(house.Treasury)}");
        if (house.Treasury.Total < need) return new ShortfallQuote(missing, exact, $"the treasury would not then hold the {Money.Show(cost.Credits)} credits it also costs");
        return new ShortfallQuote(missing, exact, null);
    }

    /// <summary>Buy every good a cost lacks, one order each.</summary>
    public static void Buy(World w, TradeRules t, string houseId, Resources cost)
    {
        var house = w.House(houseId); if (house == null) return;
        var missing = Missing(house, cost); var bought = new List<string>();
        foreach (var r in Resource.All)
        {
            int n = missing.Get(r); if (n <= 0) continue;
            if (MarketSystem.Buy(w, t, houseId, r, n)) bought.Add($"{Money.Of(r, n)} {Resource.Label(r)}");
        }
        if (bought.Count > 0) w.Log($"{house.Name} bought {string.Join(" and ", bought)} on the Exchange, what it lacked.");
    }

    /// <summary>Why the house cannot lay down a hull anywhere now, said plainly, and where it is answered (docs/QOL_PLAYTEST.md, the map's
    /// playtest: Military said "Lay one down at a world with a shipyard" when what stopped it was materials). Null when a hull can be laid
    /// down at one of its worlds. <c>cost</c> is the cheapest hull's cost where it is short of goods or credits, for "Buy the shortfall";
    /// <c>go</c> is where the answer is: the Exchange's good, or the House window's worlds.</summary>
    public static (string says, string go, Resources? cost, string? holdingId)? HullBlock(World w, FleetRules rules, ShipClassCatalog classes, Progression.TitleCatalog? titles, Character head, CommandContext ctx)
    {
        var house = w.House(head.HouseId); if (house == null) return null;
        var worlds = w.HoldingsOf(house.Id).Where(h => h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        if (worlds.Count == 0) return ("The house holds no world to lay a hull down at. A world is won, granted, settled or married into.", "worlds:colonies", null, null);
        var ids = classes.Defs.Select(c => c.Id).DefaultIfEmpty(rules.DefaultClass).ToList();
        (ShipClassDef cls, Holding at, double lack)? best = null;
        foreach (var h in worlds)
            foreach (var id in ids)
            {
                var cmd = new RaiseFleetCommand(head.Id, h.Id, rules, classes, id, titles); var no = cmd.Refusal(ctx);
                if (no == null) return null;
                var cls = classes.Resolve(id);
                if (no != house.Treasury.Short(cls.Cost)) continue;   // a class this world cannot take, or a rank not reached: not a want of goods
                double lack = Economy.WorthOf(w, Missing(house, cls.Cost)) + Math.Max(0, cls.Cost.Credits - house.Treasury.Credits);
                if (best == null || lack < best.Value.lack) best = (cls, h, lack);
            }
        if (best is { } b)
        {
            var missing = Missing(house, b.cls.Cost); string good = Resource.All.FirstOrDefault(r => missing.Get(r) > 0) ?? "";
            return ($"No hull can be laid down now: the cheapest, {Counted.A(b.cls.Name.ToLowerInvariant())} at {b.at.Name}, costs {Presentation.CourtProjection.Bundle(b.cls.Cost)}, and the house is {house.Treasury.Short(b.cls.Cost)}.",
                good.Length > 0 ? "exchange:goods:" + good : "house:ledger", b.cls.Cost, b.at.Id);
        }
        return ("No world of yours can lay down a hull now: each class wants a world given over to it or a higher rank. The House window's worlds say what each lacks.", "house:estate", null, null);
    }
}
