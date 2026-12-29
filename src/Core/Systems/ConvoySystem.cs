using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Goods on the lanes (docs/REGIONS_TRADE.md). The merchants send convoys from where a good is cheap to where it is dear, and so may the player: goods sent out are
/// sold where they land at that region's price, and goods bought abroad come home to the house's stores. A convoy takes years on the way, and what lies on its lanes takes
/// it: raiders, or a fleet of a house its own is at war with. A fleet of the player's lying on an enemy's trade takes the enemy's. Deterministic and RNG-free.
/// </summary>
public static class ConvoySystem
{
    public const int LanesYear = 5, YearsMost = 4, UnitsMost = 20, AtOnce = 3, MerchantsAtOnce = 4, FeePct = 6;
    public const double WorthIt = 1.35;
    public const string LostFlag = "convoy_lost", TakenFlag = "convoy_taken", LandedFlag = "convoy_landed", LostCounter = "convoys_lost", LandedCounter = "convoys_landed", TakenCounter = "convoys_taken";
    private static uint Hash(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; h ^= h >> 13; h *= 0x5bd1e995; return h ^ (h >> 15); }

    public static IEnumerable<Convoy> Of(World w, string houseId) => w.Market?.Convoys.Where(c => c.HouseId == houseId) ?? Enumerable.Empty<Convoy>();
    /// <summary>Where a region's trade goes in and out: its most peopled world, and the house's own seat for the region it is in.</summary>
    public static string Port(World w, string regionId, string houseId = "")
    {
        if (w.Galaxy is not { } g) return ""; if (houseId.Length > 0 && WarLedger.SeatOf(w, houseId) is { } seat && g.System(seat.SystemId)?.RegionId == regionId) return seat.SystemId;
        var here = g.SystemsIn(regionId).ToDictionary(s => s.Id, _ => 0, StringComparer.Ordinal); foreach (var h in w.Holdings.Values) if (h.IsPlanet && here.ContainsKey(h.SystemId)) here[h.SystemId] += Math.Max(1, h.Population);
        return here.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key).FirstOrDefault() ?? "";
    }
    public static int Years(int lanes) => Math.Clamp((lanes + LanesYear - 1) / LanesYear, 1, YearsMost);
    /// <summary>The way between two regions and the years it takes, or an empty way where there is none.</summary>
    public static (IReadOnlyList<string> path, int years) Way(World w, string from, string to, string houseId)
    {
        if (w.Galaxy is not { } g) return (Array.Empty<string>(), 0); var p = g.Path(Port(w, from, houseId), Port(w, to, houseId)); return p.Count < 2 ? (Array.Empty<string>(), 0) : (p, Years(p.Count - 1));
    }

    /// <summary>What lies on the way now that would take a convoy of a house's, in words: raiders, its enemies' fleets, lawless lanes.</summary>
    public static List<string> Dangers(World w, string houseId, IReadOnlyList<string> path)
    {
        var says = new List<string>(); if (w.Galaxy is not { } g) return says;
        foreach (var s in path) if (Taker(w, houseId, s) is { } f) says.Add(PirateSystem.IsPirate(f.OwnerId) ? $"raiders at {g.System(s)?.Name}" : $"{w.House(f.OwnerId)?.Name} at {g.System(s)?.Name}");
        var wild = path.Select(s => g.System(s)?.RegionId ?? "").Distinct().Where(r => r.Length > 0 && RegionSystem.StateOf(w, r).Lawlessness > 40).OrderByDescending(r => RegionSystem.StateOf(w, r).Lawlessness).FirstOrDefault();
        if (wild != null) says.Add($"the lawless lanes of {Counted.Mid(g.Region(wild)?.Name ?? wild)}"); return says;
    }
    private static Fleet? Taker(World w, string houseId, string systemId) => w.Fleets.Values.Where(f => f.OwnerId == houseId && f.SystemId == systemId && !f.Moving && !f.IsAway && f.Strength > 0).Any() ? null
        : w.Fleets.Values.Where(f => f.SystemId == systemId && !f.Moving && !f.IsAway && f.Strength > 0 && f.OwnerId != houseId && (PirateSystem.IsPirate(f.OwnerId) || w.AtWar(houseId, f.OwnerId))).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();

    // ---- what one costs and fetches ----

    private static double Weight(World w, string good, string region, int units) { var g = w.Market!.Good(good)!; return units / (units + 12 + 2 * (g.LocalNeed.GetValueOrDefault(region) + g.LocalMade.GetValueOrDefault(region))); }
    /// <summary>What a lot would fetch where it lands, at this year's price there, in single credits.</summary>
    public static int Fetches(World w, GoodDef d, string region, int units) => w.Market?.Good(d.Id) == null ? 0 : (int)(RegionMarket.PriceIn(w, d, region) * units * (1 - FeePct / 100.0) * (1 - 0.6 * Weight(w, d.Id, region, units)) * Money.PerUnit);
    /// <summary>What a lot costs to buy where it is, in single credits.</summary>
    public static int Costs(World w, GoodDef d, string region, int units) => w.Market?.Good(d.Id) == null ? 0 : (int)Math.Ceiling(RegionMarket.PriceIn(w, d, region) * units * (1 + FeePct / 100.0) * (1 + 0.6 * Weight(w, d.Id, region, units)) * Money.PerUnit);

    public static string? Refusal(World w, TradeRules t, string houseId, string good, int units, string region, bool home)
    {
        if (w.House(houseId) is not { } h || t.Market.Good(good) is not { } d || w.Market?.Good(good) is not { } g) return "there is no market for it"; string from = RegionMarket.HomeOf(w, houseId);
        if (from.Length == 0) return "the house has no seat in the Reach to send it from"; if (region == from || !g.Local.ContainsKey(region)) return "choose another region";
        if (units < 1 || units > UnitsMost) return $"from 1 to {UnitsMost} units"; if (SenateSystem.Embargoed(w, houseId)) return "the Senate's embargo closes the exchanges to you";
        if (Of(w, houseId).Count() >= AtOnce) return $"{Counted.Of(AtOnce, "convoy")} are on the lanes already"; if (Way(w, from, region, houseId).years == 0) return "no lane goes there";
        if (!home) return !d.Sell ? "not sold on the exchanges" : h.Treasury.Get(good) < units ? $"you hold only {Math.Max(0, h.Treasury.Get(good))}" : null;
        if (!d.Buy || good == Resource.Manpower) return "not to be bought abroad"; if (d.License.Length > 0 && (t.Policies.IsEmpty || PolicySystem.ReachModifier(w, t.Policies, d.License) <= 0)) return "not to be bought on any open market";
        if (g.Stock < units) return $"the merchants hold only {Math.Floor(g.Stock):0}"; int cost = Costs(w, d, region, units); return h.Treasury.Total < cost ? $"needs {Money.Exact(cost)} credits" : null;
    }
    /// <summary>Sends one: out to be sold, or for goods to be brought home.</summary>
    public static bool Send(World w, TradeRules t, string houseId, string good, int units, string region, bool home)
    {
        if (Refusal(w, t, houseId, good, units, region, home) != null) return false; var h = w.House(houseId)!; var d = t.Market.Good(good)!; var g = w.Market!.Good(good)!; string mine = RegionMarket.HomeOf(w, houseId);
        var (path, years) = Way(w, mine, region, houseId); var c = new Convoy { Id = $"convoy_{++w.Market.TradeSeq}", HouseId = houseId, Good = good, Units = units, FromRegion = home ? region : mine, ToRegion = home ? mine : region, Path = (home ? path.Reverse() : path).ToList(), Sent = w.Turn, Due = w.Turn + years, Home = home };
        if (home) { c.Paid = Costs(w, d, region, units); h.Treasury.AddCoin(-c.Paid); g.Stock -= units; RegionMarket.Moved(w, good, region, -units); }
        else { h.Treasury.Add(good, -units); g.Sold += units; }   // out of the stores now; the merchants have it when it lands
        w.Market.Convoys.Add(c); return true;
    }
    /// <summary>Where a convoy is, as the system it has come to by now.</summary>
    public static string At(World w, Convoy c) => c.Path.Count == 0 ? "" : c.Path[Math.Clamp((c.Path.Count - 1) * (w.Turn - c.Sent) / Math.Max(1, c.Due - c.Sent), 0, c.Path.Count - 1)];

    // ---- the year ----

    public static void Tick(World w, TradeRules t)
    {
        if (w.Market is not { } m || t.Market.Rules.WorksPct <= 0) return; foreach (var f in new[] { LostFlag, TakenFlag, LandedFlag }) w.WorldFlags.Remove(f);
        string mine = w.Protagonist?.HouseId ?? "";
        foreach (var c in m.Convoys.ToList())
        {
            if (t.Market.Good(c.Good) is not { } d || w.House(c.HouseId) == null || c.Path.Count < 2) { m.Convoys.Remove(c); continue; } if (c.Sent == w.Turn) continue;
            int span = Math.Max(1, c.Due - c.Sent), last = (c.Path.Count - 1) * (w.Turn - 1 - c.Sent) / span, now = Math.Min(c.Path.Count - 1, (c.Path.Count - 1) * (w.Turn - c.Sent) / span);
            var leg = c.Path.Skip(Math.Max(1, last + 1)).Take(now - last).ToList(); if (Met(w, c, leg, mine)) { m.Convoys.Remove(c); continue; }
            if (w.Turn >= c.Due) { Land(w, d, c, mine); m.Convoys.Remove(c); }
        }
        Merchants(w, t, mine); Flags(w, mine);
    }
    private static bool Met(World w, Convoy c, List<string> leg, string mine)
    {
        string what = $"{c.Units} {Resource.Label(c.Good)}"; var g = w.Galaxy; if (g == null) return false;
        foreach (var s in leg)
        {
            string at = g.System(s)?.Name ?? s;
            if (Taker(w, c.HouseId, s) is { } f)
            {
                if (f.OwnerId == mine) { w.House(mine)!.Treasury.Add(c.Good, c.Units); w.WorldFlags.Add(TakenFlag); Bump(w, TakenCounter); w.Tell("good", $"{f.Name} took a convoy of {w.House(c.HouseId)?.Name} at {at}: {what}, now in your stores", "exchange:regions"); w.Log($"{f.Name} took a convoy of {w.House(c.HouseId)?.Name} at {at}, with {what} aboard."); }
                else if (!PirateSystem.IsPirate(f.OwnerId)) w.House(f.OwnerId)?.Treasury.Add(c.Good, c.Units);
                if (c.HouseId == mine) Lost(w, $"{(PirateSystem.IsPirate(f.OwnerId) ? "Raiders" : w.House(f.OwnerId)?.Name)} took your convoy at {at}, with {what} aboard"); return true;
            }
            int lawless = RegionSystem.StateOf(w, g.System(s)?.RegionId ?? "").Lawlessness;
            if (Hash($"{c.Id}:{s}") % 1000 < Math.Max(0, lawless - 40) * 0.8 * Math.Clamp(100 - SenateActs.Reach(w, EdictSystem.ConvoySafety), 0, 200) / 100.0) { if (c.HouseId == mine) Lost(w, $"Your convoy did not come out of {at}. {char.ToUpperInvariant(what[0])}{what[1..]} went with it, and nobody there saw anything"); return true; }
        }
        return false;
    }
    private static void Bump(World w, string k) => w.WorldCounters[k] = w.Counter(k) + 1;
    private static void Lost(World w, string says) { w.WorldFlags.Add(LostFlag); Bump(w, LostCounter); w.Tell("bad", says, "exchange:regions"); w.Log(says.Replace("your convoy", "a convoy of " + (w.House(w.Protagonist!.HouseId)?.Name ?? "")).Replace("Your convoy", "A convoy of " + (w.House(w.Protagonist!.HouseId)?.Name ?? "")) + "."); }
    private static void Land(World w, GoodDef d, Convoy c, string mine)
    {
        var g = w.Market!.Good(c.Good)!; string port = w.Galaxy?.System(c.Path[^1])?.Name ?? "";
        if (c.Home) { w.House(c.HouseId)!.Treasury.Add(c.Good, c.Units); g.Bought += c.Units; if (c.HouseId == mine) w.Tell("good", $"Your convoy is home at {port}, with {c.Units} {Resource.Label(c.Good)} for your stores", "exchange:regions"); }
        else if (c.HouseId == mine)
        {
            int got = Fetches(w, d, c.ToRegion, c.Units); var me = w.House(mine)!; long had = me.Treasury.Total; me.Treasury.AddCoin(got); Presentation.TurnStages.NoteSince(w, me, $"Your convoy's {c.Units} {Resource.Label(c.Good)}, sold at {port}", had); g.Stock += c.Units; w.Tell("good", $"Your convoy landed at {port}, and its {c.Units} {Resource.Label(c.Good)} sold for {Money.Exact(got)} credits", "exchange:regions");
        }
        if (c.HouseId == mine) { w.WorldFlags.Add(LandedFlag); Bump(w, LandedCounter); }
        if (!c.Home) RegionMarket.Moved(w, c.Good, c.ToRegion, c.Units);
    }
    /// <summary>What the player holds that is dearest elsewhere against here, where, and the two prices: nothing under a third dearer.</summary>
    public static (string good, string region, double here, double there)? Gap(World w)
    {
        if (w.Market is not { } m || w.Protagonist?.HouseId is not { } mine || w.House(mine) is not { } h) return null; string home = RegionMarket.HomeOf(w, mine); if (home.Length == 0) return null;
        return m.Goods.Values.Where(g => g.Id != Resource.Manpower && g.Local.Count > 1 && h.Treasury.Get(g.Id) >= 4).Select(g => { var far = g.Local.Where(x => x.Key != home).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First();
            double At(string r) => Math.Min(EdictSystem.UnderCeiling(w, g.Id, g.Base, g.Price * RegionMarket.Factor(w, g.Id, r)), g.Id == Resource.Helium3 ? g.Base * 2 : double.MaxValue); return (g.Id, far.Key, At(home), At(far.Key)); })
            .Where(x => x.Item4 >= x.Item3 * 1.3).OrderByDescending(x => x.Item4 / Math.Max(0.01, x.Item3)).Select(x => ((string, string, double, double)?)x).FirstOrDefault();
    }
    /// <summary>The first convoy the house sends, by a report's answer: up to eight of what is dearest elsewhere, on its way there now.</summary>
    public static void First(World w, string houseId)
    {
        if (Gap(w) is not { } g || w.House(houseId) is not { } h) return; int units = Math.Min(8, h.Treasury.Get(g.good)); string home = RegionMarket.HomeOf(w, houseId); var (path, years) = Way(w, home, g.region, houseId); if (years == 0 || units < 1) return;
        h.Treasury.Add(g.good, -units); w.Market!.Good(g.good)!.Sold += units; w.Market.Convoys.Add(new Convoy { Id = $"convoy_{++w.Market.TradeSeq}", HouseId = houseId, Good = g.good, Units = units, FromRegion = home, ToRegion = g.region, Path = path.ToList(), Sent = w.Turn, Due = w.Turn + years });
    }
    /// <summary>What the reports may read of it: whether the house's own region is shut in, and whether something it holds is much dearer elsewhere.</summary>
    private static void Flags(World w, string mine)
    {
        w.WorldFlags.Remove("home_shut"); w.WorldFlags.Remove("trade_gap"); string home = RegionMarket.HomeOf(w, mine); if (home.Length == 0) return;
        if (RegionMarket.Lanes(w, home) is { shut: >= 0.4, why.Count: > 0 }) w.WorldFlags.Add("home_shut"); if (Gap(w) != null && !Of(w, mine).Any()) w.WorldFlags.Add("trade_gap");
    }
    /// <summary>The merchants' own: from the cheapest region to the dearest, the widest gaps first, under the flag of whoever holds the port they sail from.</summary>
    private static void Merchants(World w, TradeRules t, string mine)
    {
        var m = w.Market!; int room = MerchantsAtOnce - m.Convoys.Count(c => c.HouseId != mine); if (room <= 0) return;
        var gaps = t.Market.Goods.Where(d => d.Sell && !m.Convoys.Any(c => c.Good == d.Id && c.HouseId != mine)).Select(d => (d, ends: RegionMarket.Ends(w, d))).Where(x => x.ends != null).Select(x => (x.d, dear: x.ends!.Value.dear, cheap: x.ends.Value.cheap)).Where(x => x.cheap.price > 0 && x.dear.price / x.cheap.price >= WorthIt)
            .OrderByDescending(x => x.dear.price / x.cheap.price).ThenBy(x => x.d.Id, StringComparer.Ordinal).Take(room).ToList();
        foreach (var (d, dear, cheap) in gaps)
        {
            var (path, years) = Way(w, cheap.region, dear.region, ""); if (years == 0) continue; string? flag = w.PlanetHolder(path[0]); if (flag == null || flag == mine || World.Outsider(flag)) continue;
            int units = Math.Clamp((int)(m.Good(d.Id)!.LocalMade.GetValueOrDefault(cheap.region) / 4) + 2, 3, 10);
            m.Convoys.Add(new Convoy { Id = $"convoy_{++m.TradeSeq}", HouseId = flag, Good = d.Id, Units = units, FromRegion = cheap.region, ToRegion = dear.region, Path = path.ToList(), Sent = w.Turn, Due = w.Turn + years }); RegionMarket.Moved(w, d.Id, cheap.region, -units);
        }
    }
}
