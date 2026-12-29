using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What each region pays for a good (docs/REGIONS_TRADE.md). A region that digs more than it burns is cheap, and one that burns more than it digs is dear.
/// Ships carry the difference, so where the lanes are quiet the prices are near one another, and where a region is besieged, raided or cut off they are not.
/// The Reach's price is what they come to together, by what each uses. Deterministic and RNG-free.
/// </summary>
public static class RegionMarket
{
    /// <summary>How far a region's price may stand from the Reach's by itself (a doubling, or a halving); how much of it the ships carry off on quiet lanes, in the hundred; how much of the way a price goes in a year.</summary>
    public const double Reach = 1.0; public const int CarriedPct = 55, EasePct = 50;
    public const double Least = 0.45, Greatest = 2.2;

    /// <summary>A region's price against the Reach's: 1 where nothing is known of it.</summary>
    public static double Factor(World w, string good, string regionId) => regionId.Length > 0 && w.Market?.Good(good) is { } g && g.Local.TryGetValue(regionId, out var f) ? f : 1;
    /// <summary>What a unit is worth in a region, under any ceiling.</summary>
    public static double PriceIn(World w, GoodDef d, string regionId) => EdictSystem.Capped(w, d, (w.Market?.Good(d.Id)?.Price ?? d.Base) * Factor(w, d.Id, regionId));
    /// <summary>The region a house trades in: its seat's; "" where it has none in the Reach.</summary>
    public static string HomeOf(World w, string houseId)
    {
        if (w.Galaxy is not { } g || WarLedger.SeatOf(w, houseId) is not { } seat) return ""; string r = g.System(seat.SystemId)?.RegionId ?? ""; return g.Region(r)?.Ring == Ring.Beyond ? "" : r;
    }

    /// <summary>How open a region's lanes are, from 0 to 1, and what shuts them.</summary>
    public static (double open, double shut, List<string> why) Lanes(World w, string regionId, IReadOnlyDictionary<string, RoadSystem.Cut>? cuts = null)
    {
        var why = new List<string>(); if (w.Galaxy is not { } g) return (1, 0, why); var systems = g.SystemsIn(regionId).Select(s => s.Id).ToHashSet(StringComparer.Ordinal); if (systems.Count == 0) return (1, 0, why);
        int held = 0, shut = 0;
        foreach (var s in systems.OrderBy(s => s, StringComparer.Ordinal))
        {
            string? holder = w.PlanetHolder(s); if (holder != null) held++; string name = g.System(s)?.Name ?? s;
            if (w.Sieges.Values.Any(x => w.Holding(x.HoldingId)?.SystemId == s)) { shut++; why.Add($"{name} is under siege"); continue; }
            var foe = w.Fleets.Values.Where(f => f.SystemId == s && !f.Moving && !f.IsAway && f.Strength > 0 && (PirateSystem.IsPirate(f.OwnerId) || (holder != null && holder != f.OwnerId && w.AtWar(holder, f.OwnerId)))).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
            if (foe != null) { shut++; why.Add(PirateSystem.IsPirate(foe.OwnerId) ? $"raiders lie at {name}" : $"a fleet of {w.House(foe.OwnerId)?.Name} lies at {name}"); continue; }
            if (cuts != null && cuts.ContainsKey(s)) { shut++; why.Add($"the Great Road is cut at {name}"); }
        }
        int lawless = RegionSystem.StateOf(w, regionId).Lawlessness; if (lawless >= 60) why.Add("raiders work its lanes");
        double part = Math.Clamp(shut / (double)Math.Max(2, held), 0, 1); return (Math.Clamp(1 - lawless / 220.0 - 0.75 * part, 0.05, 1), part, why);
    }

    /// <summary>What a region's worlds and ventures bring up this year, and what it uses: its houses' ledgers, at their seats, and its people.</summary>
    public static void Reckon(World w, TradeRules t, Economy? econ, IReadOnlyDictionary<(string house, string good), double> neededBy)
    {
        if (w.Market is not { } m || w.Galaxy is not { } g || econ == null || t.Market.Rules.WorksPct <= 0) return;
        var regions = g.ReachRegions.Select(r => r.Id).OrderBy(r => r, StringComparer.Ordinal).ToList(); if (regions.Count < 2) return;
        var made = regions.ToDictionary(r => r, _ => new Dictionary<string, double>()); var need = regions.ToDictionary(r => r, _ => new Dictionary<string, double>()); var people = regions.ToDictionary(r => r, _ => 0.0);
        void Put(Dictionary<string, Dictionary<string, double>> to, string region, string good, double v) { if (v > 0 && to.TryGetValue(region, out var x)) x[good] = x.GetValueOrDefault(good) + v; }
        foreach (var h in w.Holdings.Values.Where(h => h.SystemId.Length > 0 && !World.Outsider(h.OwnerId) && w.House(h.OwnerId) != null).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            string r = g.System(h.SystemId)?.RegionId ?? ""; if (!people.ContainsKey(r)) continue; if (h.IsPlanet) people[r] += Math.Max(0, h.Population);
            var goods = econ.HoldingGoods(w, h); foreach (var d in t.Market.Goods) Put(made, r, d.Id, goods.Get(d.Id));
        }
        foreach (var b in w.Businesses.Values.OrderBy(b => b.Id, StringComparer.Ordinal)) { string r = g.System(b.SystemId)?.RegionId ?? ""; if (!made.ContainsKey(r)) continue; var line = econ.VentureLine(w, b); foreach (var d in t.Market.Goods) Put(made, r, d.Id, line.Get(d.Id)); }
        var homes = w.Houses.Values.Where(h => !World.Outsider(h.Id)).ToDictionary(h => h.Id, h => HomeOf(w, h.Id));
        foreach (var ((house, good), v) in neededBy) if (homes.TryGetValue(house, out var r) && r.Length > 0) Put(need, r, good, v);
        double all = Math.Max(1, people.Values.Sum()); var cuts = RoadSystem.Cuts(w); var lanes = regions.ToDictionary(r => r, r => Lanes(w, r, cuts));
        foreach (var d in t.Market.Goods)
        {
            var s = m.Goods[d.Id]; double own = MarketSystem.OwnDemand(w, d), usual = Math.Max(1, regions.Sum(r => made[r].GetValueOrDefault(d.Id)) + own) / regions.Count;
            var diggings = m.Rushes.Where(x => x.Good == d.Id).Select(x => g.System(x.SystemId)?.RegionId ?? "").Where(made.ContainsKey).Distinct().ToList(); foreach (var r in diggings) Put(made, r, d.Id, s.Works * 0.5 / diggings.Count);
            var want = new Dictionary<string, double>(); s.LocalMade.Clear(); s.LocalNeed.Clear();
            foreach (var r in regions)
            {
                double up = made[r].GetValueOrDefault(d.Id), use = need[r].GetValueOrDefault(d.Id) + own * people[r] / all; s.LocalMade[r] = Math.Round(up, 1); s.LocalNeed[r] = Math.Round(use, 1);
                double gap = Math.Clamp((use - up) / (use + up + usual), -1, 1) + 0.35 * lanes[r].shut;   // what is shut in is short of everything it does not dig
                want[r] = Math.Clamp(gap, -1, 1.2) * Reach * (1 - CarriedPct / 100.0 * lanes[r].open);
            }
            // together they come to the Reach's own price, by what each uses
            double weight = regions.Sum(r => s.LocalNeed[r] + 1), mean = regions.Sum(r => want[r] * (s.LocalNeed[r] + 1)) / weight;
            foreach (var r in regions)
            {
                double to = Math.Clamp(Math.Pow(2, want[r] - mean), Least, Greatest), was = s.Local.GetValueOrDefault(r, to); s.Local[r] = Math.Round(was + (to - was) * EasePct / 100.0, 4);
            }
            foreach (var gone in s.Local.Keys.Where(k => !regions.Contains(k)).ToList()) s.Local.Remove(gone);
        }
    }

    /// <summary>Goods landed in a region, or taken out of it, move its price: by their share of what it uses in a year.</summary>
    public static void Moved(World w, string good, string regionId, int units)
    {
        if (w.Market?.Good(good) is not { } g || !g.Local.TryGetValue(regionId, out var f)) return; double by = units / Math.Max(12, 3 * (g.LocalNeed.GetValueOrDefault(regionId) + g.LocalMade.GetValueOrDefault(regionId)));
        g.Local[regionId] = Math.Round(Math.Clamp(f * Math.Exp(-0.6 * by), Least, Greatest), 4);
    }

    /// <summary>Where a good is dearest and cheapest now, or null where nothing is known.</summary>
    public static ((string region, double price) dear, (string region, double price) cheap)? Ends(World w, GoodDef d)
    {
        if (w.Market?.Good(d.Id) is not { Local.Count: > 1 } g) return null; var by = g.Local.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
        return ((by[0].Key, PriceIn(w, d, by[0].Key)), (by[^1].Key, PriceIn(w, d, by[^1].Key)));
    }
}
