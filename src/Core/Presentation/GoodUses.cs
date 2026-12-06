using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One use of a good this year: who burns or buys it, how many units, and a word on it.</summary>
public sealed record GoodUse(string Kind, string Name, double Units, string Note);

/// <summary>What is built with a good, from the content: a building, a work or a hull class, what one takes to raise and to keep, and how many stand.</summary>
public sealed record GoodNeed(string Kind, string Name, int Build, int Keep, int Standing);

/// <summary>
/// What a good is for (docs/ECONOMY_MARKET.md, "Used by"; the persona playtest: "No goods screen says what a good is for"): this year's
/// demand for it, part by part (the Reach's own, which grows with its people and its works; what the houses' worlds, works, ventures and
/// fleets burn; what the nations at peace buy of it), and what is built with it (buildings, works and hull classes that take it to raise or
/// to keep, with how many stand). Read only.
/// </summary>
public static class GoodUses
{
    public const string Own = "own", Houses = "houses", Nations = "nations";

    /// <summary>This year's demand, part by part, largest first within each kind; the sum is what the market reads as the year's demand
    /// before a war's (<see cref="WarPct"/>).</summary>
    public static List<GoodUse> Of(World w, ContentDatabase c, Economy? economy, FleetSystem? fleets, string good)
    {
        var uses = new List<GoodUse>(); var d = c.Market.Good(good); if (d == null) return uses;
        double growth = MarketSystem.Growth(w);
        uses.Add(new GoodUse(Own, "The Reach's own demand", MarketSystem.OwnDemand(w, d),
            Math.Abs(growth - 1) < 0.005 ? "its people and works, as when the markets opened" : $"its people and works: {(int)Math.Round(growth * 100)}% of what it was when the markets opened"));
        if (economy != null)
        {
            var byGroup = new Dictionary<string, double>();
            foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
                foreach (var l in economy.Compute(w, h.Id, fleets).Lines.Where(l => l.Kind != HouseTradeSystem.LedgerKind))
                {
                    int v = l.Delta.Get(good); if (v >= 0) continue;
                    string grp = Group(l.Kind); byGroup[grp] = byGroup.GetValueOrDefault(grp) - v;
                }
            foreach (var (grp, units) in byGroup.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal))
                uses.Add(new GoodUse(Houses, GroupName(grp), units, "what the houses' ledgers burn this year"));
        }
        foreach (var n in w.Nations.OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var nd = c.Nations.Def(n.Id); if (nd == null || !nd.Imports.TryGetValue(good, out var units)) continue;
            bool open = !n.AtWar && n.Disposition > MarketSystem.NationsClosedAt;
            uses.Add(new GoodUse(Nations, $"{nd.Name} imports", open ? units : 0, open ? "at peace with the Reach, it buys each year" : n.AtWar ? $"at war with the Reach: it would buy {units} a year" : $"shut against the Reach: it would buy {units} a year"));
        }
        return uses;
    }

    /// <summary>How much a war adds to the year's demand for the good now, in the hundred.</summary>
    public static int WarPct(World w, ContentDatabase c, string good) => c.Market.Good(good) is { } d ? d.WarPct * Math.Min(4, w.Wars.Count + (NationSystem.AtWar(w) != null ? 1 : 0)) : 0;

    /// <summary>What is built with the good: the buildings and works that take it to raise or to keep, and the hull classes, each with how
    /// many stand in the Reach; the most wanted first, at most <paramref name="most"/>.</summary>
    public static List<GoodNeed> Needs(World w, ContentDatabase c, string good, int most = 8)
    {
        var needs = new List<GoodNeed>();
        foreach (var b in c.Holdings.Buildings)
            if (b.Cost.Get(good) > 0 || b.Upkeep.Get(good) > 0)
                needs.Add(new GoodNeed("building", b.Name, b.Cost.Get(good), b.Upkeep.Get(good), w.Holdings.Values.Count(h => !World.Outsider(h.OwnerId) && h.Buildings.Contains(b.Id))));
        foreach (var wd in c.Holdings.Works)
            if (wd.Cost.Get(good) > 0 || wd.Upkeep.Get(good) > 0)
                needs.Add(new GoodNeed(wd.IsMegastructure ? "great work" : "work", wd.Name, wd.Cost.Get(good), wd.Upkeep.Get(good), w.BodyWorks.Count(x => x.DefId == wd.Id)));
        foreach (var s in c.ShipClasses.Defs)
            if (s.Cost.Get(good) > 0 || s.Upkeep.Get(good) > 0)
                needs.Add(new GoodNeed("hull", s.Name, s.Cost.Get(good), s.Upkeep.Get(good), w.Fleets.Values.Where(f => !World.Outsider(f.OwnerId)).Sum(f => f.Ships.GetValueOrDefault(s.Id))));
        return needs.OrderByDescending(x => x.Standing * Math.Max(1, x.Keep) + x.Build).ThenBy(x => x.Name, StringComparer.Ordinal).Take(most).ToList();
    }

    /// <summary>The line for a good's tooltip: "Used by: ..." with this year's demand.</summary>
    public static string Line(World w, ContentDatabase c, Economy? economy, FleetSystem? fleets, string good)
    {
        var uses = Of(w, c, economy, fleets, good).Where(u => u.Units >= 0.5).ToList(); if (uses.Count == 0) return "";
        int all = (int)Math.Round(uses.Sum(u => u.Units)); int war = WarPct(w, c, good);
        var parts = uses.Take(4).Select(u => $"{Lower(u.Name)} {(int)Math.Round(u.Units)}");
        return $"Used by: {string.Join(", ", parts)}{(uses.Count > 4 ? ", and the rest" : "")}. This year's demand {all}{(war > 0 ? $", and {war}% more for the wars" : "")}.";
    }

    private static string Group(string kind) => kind switch
    {
        "fleet" or "fuel" => "fleets",
        "claim" => "claims",
        "venture" or "charter" or Systems.Economy.CharterPaidKind => "ventures",
        "world" or "province" or "station" or "work" or "rebellion" or "court" => "worlds",
        _ => "other"
    };
    private static string GroupName(string grp) => grp switch
    {
        "fleets" => "The houses' fleets: hulls' keep and fuel",
        "claims" => "The houses' belt claims",
        "ventures" => "The houses' ventures",
        "worlds" => "The houses' worlds, buildings and works",
        _ => "The houses' other needs"
    };
    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
