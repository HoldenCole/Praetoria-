using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>What an order would cost or fetch, and why it cannot be placed if it cannot. <see cref="UnitPrice"/> is the price a unit with
/// the order's own weight, in the books' hundreds and not rounded. An order is paid in single credits (docs/MONEY.md): every unit of the
/// lot at <see cref="Unit"/> credits, rounded up for a purchase and down for a sale, so the lot is <see cref="Exact"/> = the unit's price
/// times the count, to the credit (docs/STEAM_REVIEW.md 8: "7,500 for five" against "1,489 a unit"). <see cref="Credits"/> is the lot in
/// whole hundreds (up for a purchase, down for a sale), for what reckons in the books' units.</summary>
public sealed record TradeQuote(int Credits, double UnitPrice, string? Refusal)
{
    /// <summary>The price of each unit of the lot, in single credits.</summary>
    public int Unit { get; init; }
    /// <summary>What the lot costs or fetches, in single credits: <see cref="Unit"/> times the count.</summary>
    public long Exact { get; init; }
}

/// <summary>
/// The Reach's commodity market (docs/ECONOMY_MARKET.md stage A; the owner's direction: prices that react to what is really happening —
/// war and scarcity). One price a good, recomputed each turn from the houses' own ledgers, RNG-free:
/// <list type="bullet">
/// <item>SUPPLY is what every house produced this turn (the positive lines of its ledger: sieges, raiders and revolts are already in
/// those lines) plus what friendly nations ship in.</item>
/// <item>DEMAND is what the houses consumed since the last reckoning (production less the change in what they hold, plus what they
/// bought), lifted by a percentage for every war: yards and magazines buying ahead.</item>
/// <item>The price follows the CHANGE of each from its own long-run average (a short average over a long one), so a Reach at peace
/// sits at the base price, a shock spikes, and the spike fades as the long average catches up.</item>
/// <item>A DEFICIT (the Reach needs more than it brings up) adds a standing premium; the merchants' STOCK, which orders and any
/// unusual surplus or shortfall move and which drifts back over years, adds depth: a house that buys a large share of it pays
/// more and leaves the price higher.</item>
/// </list>
/// A house that holds a third or more of all there is of a good lifts its price and slows the merchants' refill for as long as it
/// holds it (<see cref="CornerSystem"/>). Houses buy and sell through <see cref="Buy"/> and <see cref="Sell"/>: a spread, the tariff
/// law, an order's own weight.
/// </summary>
public sealed class MarketSystem
{
    public const string BoughtCounter = "market_bought", SoldCounter = "market_sold";
    private readonly TradeRules _trade; private readonly Economy? _economy; private readonly FleetSystem? _fleets; private readonly NationCatalog _nations;
    public MarketSystem(TradeRules trade, Economy? economy, FleetSystem? fleets, NationCatalog? nations = null) { _trade = trade; _economy = economy; _fleets = fleets; _nations = nations ?? NationCatalog.Empty; }
    public TradeRules Trade => _trade;

    // ---------------------------------------------------------------- state

    /// <summary>The market as it stands; created at base prices with the merchants' least stock when a world has none yet (a hand-built
    /// test world, or a save from before the market).</summary>
    public static MarketState Of(World w, MarketCatalog cat)
    {
        w.Market ??= new MarketState();
        foreach (var d in cat.Goods)
            if (!w.Market.Goods.TryGetValue(d.Id, out var g))
                w.Market.Goods[d.Id] = new GoodState { Id = d.Id, Price = d.Base, Base = d.Base, Stock = d.MinStock, StockRef = d.MinStock, DemandShort = d.MinDemand, DemandLong = d.MinDemand, SupplyShort = d.MinDemand, SupplyLong = d.MinDemand, LastTotal = Total(w, d.Id), History = new List<double> { d.Base } };
            else if (g.Base != d.Base) g.Base = d.Base;   // a save from before the base was kept on the state, or content that changed it
        return w.Market;
    }

    private static int Total(World w, string good) => w.Houses.Values.Where(h => !World.Outsider(h.Id)).Sum(h => Math.Max(0, h.Treasury.Get(good)));

    /// <summary>What each house needs of each good this turn, as <see cref="Ledgers"/> last read it (for the regions' own prices).</summary>
    private readonly Dictionary<(string house, string good), double> _neededBy = new();
    /// <summary>What every house produced and needs of each good this turn, from its ledger.</summary>
    private Dictionary<string, (double produced, double needed)> Ledgers(World w)
    {
        var sums = _trade.Market.Goods.ToDictionary(g => g.Id, _ => (produced: 0.0, needed: 0.0)); _neededBy.Clear();
        if (_economy == null) return sums;
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
            foreach (var line in _economy.Compute(w, h.Id, _fleets).Lines.Where(l => l.Kind != HouseTradeSystem.LedgerKind))   // goods passed from one house's store to another's are neither made nor used up
                foreach (var g in _trade.Market.Goods)
                {
                    int v = line.Delta.Get(g.Id); if (v == 0) continue;
                    var s = sums[g.Id]; sums[g.Id] = v > 0 ? (s.produced + v, s.needed) : (s.produced, s.needed - v);
                    if (v < 0) _neededBy[(h.Id, g.Id)] = _neededBy.GetValueOrDefault((h.Id, g.Id)) - v;
                }
        // a company's ventures pay the company, which sells what they bring up: it is still the Reach's production
        foreach (var b in w.Businesses.Values.Where(b => b.CompanyId.Length > 0).OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            var line = _economy.VentureLine(w, b);
            foreach (var g in _trade.Market.Goods) { int v = line.Get(g.Id); if (v > 0) { var s = sums[g.Id]; sums[g.Id] = (s.produced + v, s.needed); } }
        }
        return sums;
    }

    /// <summary>What the nations beyond the Reach buy of it this year (docs/ECONOMY_MARKET.md, "Used by"): a nation at peace and not hostile
    /// imports what its entry names; one at war or closed buys nothing.</summary>
    public double Exports(World w, string good)
    {
        double sum = 0;
        foreach (var n in w.Nations)
        {
            var d = _nations.Def(n.Id); if (d == null || !d.Imports.TryGetValue(good, out var units)) continue;
            if (n.AtWar || n.Disposition <= NationsClosedAt) continue;
            sum += units;
        }
        return sum;
    }

    /// <summary>Everyone on the Reach's worlds: what its own appetite for goods grows with.</summary>
    public static int ReachPopulation(World w) => w.Holdings.Values.Where(h => h.IsPlanet && !World.Outsider(h.OwnerId)).Sum(h => Math.Max(0, h.Population));
    /// <summary>The works that stand in the Reach, on every body of every system.</summary>
    public static int WorksStanding(World w) => w.BodyWorks.Count;
    /// <summary>How much the Reach's own appetite has grown since the markets opened: half the growth of its people, and a two-hundredth more
    /// for each work that stands, between four-fifths and half as much again.</summary>
    public static double Growth(World w)
    {
        int pop0 = w.Market?.PopRef ?? 0; double people = pop0 <= 0 ? 0 : 0.5 * (ReachPopulation(w) / (double)pop0 - 1);
        return Math.Clamp(1 + people + 0.005 * WorksStanding(w), 0.8, 1.5);
    }
    /// <summary>The Reach's own demand for a good this year, apart from what the houses' ledgers burn: its least demand, grown.</summary>
    public static double OwnDemand(World w, GoodDef d) => d.MinDemand * Growth(w);

    /// <summary>What the nations beyond the Reach ship in this turn: a nation at peace and not hostile exports; a subdued one, twice as much.</summary>
    public double Imports(World w, string good)
    {
        double sum = 0;
        foreach (var n in w.Nations)
        {
            var d = _nations.Def(n.Id); if (d == null || !d.Exports.TryGetValue(good, out var units)) continue;
            if (n.AtWar || n.Disposition <= NationsClosedAt) continue;
            sum += n.Subdued(w.Turn) ? units * 2 : units;
        }
        return sum;
    }
    public const int NationsClosedAt = -30, WarmUpTurns = 4;

    /// <summary>Is the good fetching a fair price: at least the given percentage of its base? A steward with a hoard waits for one.</summary>
    public static bool FairPrice(World w, MarketCatalog cat, string good, int pct = 80) => cat.Good(good) is { } d && Of(w, cat).Goods[d.Id].Price >= d.Base * pct / 100.0;

    private static int WarsOf(World w) => Math.Min(4, w.Wars.Count + (NationSystem.AtWar(w) != null ? 1 : 0));

    /// <summary>Open the markets on a new world: prices at base, the averages at this world's own production and consumption, the stock at
    /// its target. Idempotent.</summary>
    public void Seed(World w)
    {
        if (_trade.Market.IsEmpty) return;
        bool fresh = w.Market == null || w.Market.Goods.Count == 0;
        var m = Of(w, _trade.Market); if (!fresh) return;
        var ledgers = Ledgers(w); var rules = _trade.Market.Rules; int wars = WarsOf(w);
        foreach (var d in _trade.Market.Goods)
        {
            var g = m.Goods[d.Id]; var (produced, needed) = ledgers[d.Id];
            m.PopRef = Math.Max(1, ReachPopulation(w));
            double supply = d.MinDemand + produced + Imports(w, d.Id), demand = (d.MinDemand + needed + Exports(w, d.Id)) * (1 + d.WarPct * wars / 100.0);
            g.SupplyShort = g.SupplyLong = supply; g.DemandShort = g.DemandLong = demand;
            g.Stock = g.StockRef = TargetStock(d, rules, g); g.LastTotal = Total(w, d.Id); g.LastProduction = produced; g.LastConsumption = needed;
            // a good the Reach is short of from the first day opens at its premium, so the first year is not a false alarm
            g.Deficit = needed <= 0 ? 0 : Math.Clamp((needed - produced - Imports(w, d.Id)) / needed, 0, 1);
            g.Price = d.Base * (1 + rules.DeficitPct / 100.0 * g.Deficit); g.History = new List<double> { g.Price }; g.Cause = "the markets open";
            g.Target = g.Price; g.Factors = new Dictionary<string, double> { [PartShort] = Math.Log(1 + rules.DeficitPct / 100.0 * g.Deficit) };   // the shortfall's share of where the price opens, so the first year's move is split from here
        }
        m.LastTick = w.Turn;
    }

    private static double TargetStock(GoodDef d, MarketRules r, GoodState g) => Math.Max(d.MinStock, r.CoverYears * r.SharePct / 100.0 * g.SupplyLong);

    // ---------------------------------------------------------------- the yearly reckoning

    public void Tick(World w)
    {
        if (_trade.Market.IsEmpty) return;
        if (w.Market == null || w.Market.Goods.Count == 0) { Seed(w); }
        var m = Of(w, _trade.Market); var rules = _trade.Market.Rules; var ledgers = Ledgers(w); int wars = WarsOf(w); var mine = w.Protagonist?.HouseId;
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("price_spike") || f.StartsWith("price_slump")).ToList()) w.WorldFlags.Remove(f);
        // what the Reach traded on its exchanges this year, for a listed exchange's fee (GreatWorks)
        w.WorldCounters[GreatWorks.TradedKey] = (int)Math.Round(_trade.Market.Goods.Sum(d => (m.Goods[d.Id].Bought + m.Goods[d.Id].Sold) * m.Goods[d.Id].Price));
        foreach (var d in _trade.Market.Goods)
        {
            var g = m.Goods[d.Id]; var (produced, needed) = ledgers[d.Id];
            // men past what a house's worlds can muster (Economy.MusterCap) were not taken into its service: the worlds still raised
            // them and they are there for hire, so they count as made, and they are not counted as used up. They are this year's: the
            // year's reckoning (Economy.Accrue) runs after the year is turned and before the market, and keeps them under this year.
            // Read a year late, as they were, every year that more went unmustered than the last was counted as men used up, and the
            // price of manpower climbed in a peace while the houses held more than ever (docs/PERSONA_PLAYTEST.md B13)
            double unkept = 0;
            if (d.Id == Resource.Manpower)
            {
                unkept = w.Counter(Economy.UnmusteredKey(w.Turn));
                w.WorldCounters.Remove(Economy.UnmusteredKey(w.Turn)); w.WorldCounters.Remove(Economy.UnmusteredKey(w.Turn - 1));   // and a save from before this keeps none
            }
            RushSystem.Works(w, rules, d, g);   // the works opened while it was dear, come into their own this year; or closing (docs/BOOMS.md)
            int total = Total(w, d.Id); double imports = Imports(w, d.Id) + g.Works;
            // conservation: what the houses hold changed by production less consumption, plus what they bought, less what they sold
            double consumed = Math.Max(needed, produced - unkept - (total - g.LastTotal) + (g.Bought - g.Sold));
            consumed = Math.Min(consumed, needed + Math.Max(8, g.LastTotal));   // an event that empties a treasury is not a year's appetite
            double warMult = 1 + d.WarPct * wars / 100.0;
            // the Reach's own appetite grows with its people and its works (docs/ECONOMY_MARKET.md, "Used by"), and the nations at peace buy of it
            if (m.PopRef <= 0) m.PopRef = Math.Max(1, ReachPopulation(w));
            double supply = d.MinDemand + produced + imports, demand = (OwnDemand(w, d) + consumed + Exports(w, d.Id)) * warMult;
            double prevSupplyLong = g.SupplyLong, prevDemandLong = g.DemandLong;
            // the first years teach the market what is usual for this world (the opening estimate knows upkeep, not building): the long
            // average learns as fast as the short one until the fifth year, so an opening is not read as a shock
            int longPct = w.Turn <= WarmUpTurns ? rules.ShortPct : rules.LongPct;
            // what the demand averages would be had this year no war in it: the share of the year's pressure that is the war's (the price
            // note splits the move into its causes with figures, docs/ECONOMY_MARKET.md, "Why a price moved")
            double dsCalm = g.DemandShort + (demand / warMult - g.DemandShort) * rules.ShortPct / 100.0, dlCalm = g.DemandLong + (demand / warMult - g.DemandLong) * longPct / 100.0;
            g.SupplyShort += (supply - g.SupplyShort) * rules.ShortPct / 100.0; g.SupplyLong += (supply - g.SupplyLong) * longPct / 100.0;
            g.DemandShort += (demand - g.DemandShort) * rules.ShortPct / 100.0; g.DemandLong += (demand - g.DemandLong) * longPct / 100.0;
            double supplyRatio = Math.Max(0.01, g.SupplyShort / Math.Max(0.01, g.SupplyLong));
            double pressure = (g.DemandShort / Math.Max(0.01, g.DemandLong)) / supplyRatio;
            double pressureCalm = (dsCalm / Math.Max(0.01, dlCalm)) / supplyRatio;
            // a standing deficit: the Reach needs more than it brings up and is shipped
            g.Deficit = needed <= 0 ? 0 : Math.Clamp((needed - produced - imports) / needed, 0, 1);
            // the merchants' stock: the traded share of the year's surplus or shortfall, then a drift back toward what they like to hold
            double target = TargetStock(d, rules, g);
            // only the ABNORMAL part of the year's surplus or shortfall reaches the stock: the Reach's usual surplus is already where it usually goes
            double surplus = rules.SharePct / 100.0 * ((supply - demand) - (prevSupplyLong - prevDemandLong));
            double stockNoOrders = Math.Max(0, g.Stock + g.Bought - g.Sold + surplus);   // the same, had nobody bought or sold this year
            g.Stock = Math.Max(0, g.Stock + surplus);
            // more brought up by the new works than there was ever a want of: a glut, which stands for as long as they do
            double glut = g.Works <= 0 ? 0 : Math.Clamp((produced + imports - needed) / Math.Max(d.MinDemand, needed), 0, Math.Min(1, g.Works / Math.Max(d.MinDemand, needed)));
            // a house that holds a third or more of all there is (CornerSystem): the merchants bring back half of what they would, a
            // quarter while it holds half, because what they bring is bought as it lands or priced out of reach
            double refill = CornerSystem.Standing(w, _trade.Market, d.Id) is { Top: { } most } held ? CornerSystem.Refill(most.Units, held.All) : 1;
            double Relax(double stock) => stock + (target - stock) * (stock > target ? rules.ExcessRelaxPct : rules.RelaxPct * refill) / 100.0;   // a shortage refills slowly; a glut is carried beyond the Reach quickly
            g.Stock = Relax(g.Stock); stockNoOrders = Relax(stockNoOrders);
            double premiumBefore = g.CornerPremium; string holderBefore = g.CornerHouse;
            CornerSystem.Reckon(w, _trade.Market, d, g);   // who holds the most of it now, and what that adds to the price
            double Depth(double stock) => Math.Clamp(1 + rules.DepthPct / 100.0 * (1 - stock / Math.Max(1, target)), 0.75, 1.75);
            double depth = Depth(g.Stock), depthNoOrders = Depth(stockNoOrders);
            double pull = Math.Max(0.05, 1 + d.Sensitivity * (pressure - 1)), pullCalm = Math.Max(0.05, 1 + d.Sensitivity * (pressureCalm - 1));
            double factor = pull * (1 + rules.DeficitPct / 100.0 * g.Deficit) * depth * (1 + g.CornerPremium) * (1 - rules.GlutPct / 100.0 * glut);
            double capPct = d.CapPct > 0 ? Math.Min(rules.CapPct, d.CapPct) : rules.CapPct;   // a good's own cap below the market's (round 2, I-12)
            double clamped = Math.Clamp(factor, rules.FloorPct / 100.0, capPct / 100.0);
            double targetPrice = d.Base * clamped;
            double before = g.Price;
            g.Price += (targetPrice - g.Price) * rules.EasePct / 100.0;
            // the year's move, cause by cause: each cause's part of the change in where the market aims, and what is left of last year's
            var factors = new Dictionary<string, double>
            {
                [PartWar] = Math.Log(pull) - Math.Log(pullCalm), [PartFlow] = Math.Log(pullCalm), [PartShort] = Math.Log(1 + rules.DeficitPct / 100.0 * g.Deficit),
                [PartStock] = Math.Log(depthNoOrders), [PartOrders] = Math.Log(depth) - Math.Log(depthNoOrders), [PartHold] = Math.Log(1 + g.CornerPremium), [PartGlut] = Math.Log(1 - rules.GlutPct / 100.0 * glut), [PartLimit] = Math.Log(clamped) - Math.Log(factor)
            };
            g.Parts = Split(g, factors, before, g.Price, d.Base, rules.EasePct / 100.0, out var shares);
            g.Factors = shares; g.Target = targetPrice;
            g.Cause = Cause(w, d, g, before, wars, produced + imports, prevSupplyLong - d.MinDemand, demand, prevDemandLong, target, premiumBefore, holderBefore);
            if (d.CapPct > 0 && factor >= d.CapPct / 100.0) g.Cause += "; " + CapSays(d);   // held at its own cap: said, so the price is not a mystery (round 2, I-12)
            g.History.Add(g.Price); while (g.History.Count > rules.HistoryKept) g.History.RemoveAt(0);
            g.LastProduction = produced; g.LastConsumption = consumed; g.LastTotal = total; g.Bought = 0; g.Sold = 0; g.TopBuyer = ""; g.TopBought = 0; g.StockRef = g.Stock;
            if (g.Price >= d.Base * rules.SpikePct / 100.0) { w.WorldFlags.Add("price_spike"); w.WorldFlags.Add("price_spike:" + d.Id); }
            if (g.Price <= d.Base * rules.SlumpPct / 100.0) { w.WorldFlags.Add("price_slump"); w.WorldFlags.Add("price_slump:" + d.Id); }
            RushSystem.Answer(w, rules, d, g, needed + OwnDemand(w, d));   // dear, and works are opened for it
        }
        FuelWar.Sweep(w);
        RushSystem.Tick(w, _trade);   // the money that goes after them (docs/BOOMS.md)
        RegionMarket.Reckon(w, _trade, _economy, _neededBy);   // what each region pays (docs/REGIONS_TRADE.md)
        ConvoySystem.Tick(w, _trade);   // and what is on the lanes between them
        m.LastTick = w.Turn;
        // the year as a venture's line reads it, kept as long as the prices are, so a venture that swings can say what it would have
        // earned in each of the last years (the persona loop, round 2, K-04: "a range, at the lowest and highest prices of the last five years")
        w.WorldCounters[SwingWarsKey(w.Turn)] = Economy.VentureWars(w); w.WorldCounters[SwingSpikesKey(w.Turn)] = Economy.Spikes(w);
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("swing_", StringComparison.Ordinal) && int.TryParse(k[(k.LastIndexOf(':') + 1)..], out int t) && t <= w.Turn - rules.HistoryKept).ToList()) w.WorldCounters.Remove(k);
    }
    /// <summary>A good's price <paramref name="years"/> years ago, as the market kept it (0: this year's); null where it was not kept.</summary>
    public static double? PriceAgo(World w, string good, int years) =>
        w.Market?.Good(good) is { } g && years >= 0 && g.History.Count > years ? g.History[g.History.Count - 1 - years] : years == 0 && w.Market?.Good(good) is { } now ? now.Price : null;
    /// <summary>A bundle at the prices of <paramref name="years"/> years ago (this year's for a good whose price was not kept then).</summary>
    public static double WorthAgo(World w, Resources bundle, int years)
    {
        double sum = bundle.Coin / (double)Money.PerUnit;
        foreach (var r in Resource.All) { int n = bundle.Get(r); if (n != 0) sum += n * (years > 0 && w.Market?.Good(r) != null ? PriceAgo(w, r, years) ?? Economy.WorthOf(w, r) : Economy.WorthOf(w, r)); }   // this year's at the settled price, as every screen says it
        return sum;
    }
    public static string SwingWarsKey(int turn) => "swing_wars:" + turn;
    public static string SwingSpikesKey(int turn) => "swing_spikes:" + turn;
    /// <summary>The wars and the spiking goods of a year gone by, as the market kept them when it reckoned that year's prices; null for a
    /// year it did not keep (a save from before it did, or before the markets opened).</summary>
    public static Economy.Times? SwingOf(World w, int turn) =>
        w.WorldCounters.TryGetValue(SwingWarsKey(turn), out int wars) && w.WorldCounters.TryGetValue(SwingSpikesKey(turn), out int spikes) ? new Economy.Times(wars, spikes) : null;

    // the causes a year's move is split into (docs/ECONOMY_MARKET.md, "Why a price moved")
    /// <summary>A good held at its own cap, in words: "at its cap: the factors will not ask more than twice the base".</summary>
    public static string CapSays(GoodDef d) =>
        $"at its cap: the factors will not ask more than {(d.CapPct == 200 ? "twice" : d.CapPct == 300 ? "three times" : d.CapPct == 150 ? "half as much again as" : $"{d.CapPct} in the hundred of")} the base";
    /// <summary>Is the good's price at its own cap (the market's target held there this year)?</summary>
    public static bool AtCap(World w, GoodDef d) => d.CapPct > 0 && w.Market?.Good(d.Id) is { } g && g.Target >= d.Base * d.CapPct / 100.0 - 1e-9;

    public const string PartWar = "war", PartFlow = "flow", PartShort = "short", PartStock = "stock", PartOrders = "orders", PartHold = "hold", PartGlut = "glut", PartLimit = "limit", PartLag = "lag";

    /// <summary>The year's move split into its causes, in whole per cent of last year's price, largest first, adding up to the move as the
    /// note says it ("up 12%"). The market aims at the usual price times one factor for each cause (the war's demand, the rest of supply
    /// against demand, the Reach's shortfall, the merchants' stock, the year's orders, a house's hoard, the market's floor and ceiling),
    /// and the price closes part of the gap each year. So each cause carries its own share of where the price stands against the usual
    /// (<see cref="GoodState.Factors"/>, in logarithms), and each year each share closes the same part of the gap to what that cause asks
    /// now: a war that has lifted the price for three years is still named while the price climbs toward it, and named again, the other
    /// way, when the peace lets it down. A good with no shares kept (a save from before them) counts where it stood as "lag": earlier
    /// years, easing off. <paramref name="shares"/> is the shares after the move. RNG-free.</summary>
    public static Dictionary<string, int> Split(GoodState g, IReadOnlyDictionary<string, double> factors, double before, double after, double basePrice, double ease, out Dictionary<string, double> shares)
    {
        var had = new Dictionary<string, double>(g.Factors);
        if (had.Count == 0 && before > 0 && basePrice > 0) had[PartLag] = Math.Log(before / basePrice);
        var parts = new Dictionary<string, double>();
        foreach (var k in factors.Keys.Union(had.Keys).OrderBy(k => k, StringComparer.Ordinal)) parts[k] = ease * (factors.GetValueOrDefault(k) - had.GetValueOrDefault(k));
        double sum = parts.Values.Sum(), move = before <= 0 ? 0 : (after - before) / before;
        double toLog = Math.Abs(sum) < 1e-12 ? 1 : Math.Log(1 + move) / sum;   // the price eases in credits, the shares add in logarithms
        shares = new Dictionary<string, double>();
        foreach (var (k, part) in parts) { double v = had.GetValueOrDefault(k) + part * toLog; if (Math.Abs(v) >= 1e-6 || factors.GetValueOrDefault(k) != 0) shares[k] = v; }
        double perPart = Math.Abs(sum) < 1e-12 ? 0 : move / sum;   // what a unit of a part is in per cent of last year's price: the parts add up to the move
        var pct = parts.ToDictionary(kv => kv.Key, kv => 100 * kv.Value * perPart);
        int total = (int)Math.Round(100 * move, MidpointRounding.AwayFromZero);
        var shown = pct.ToDictionary(kv => kv.Key, kv => (int)Math.Round(kv.Value, MidpointRounding.AwayFromZero));
        int drift = total - shown.Values.Sum();
        if (drift != 0) { var big = pct.OrderByDescending(kv => Math.Abs(kv.Value)).ThenBy(kv => kv.Key, StringComparer.Ordinal).First().Key; shown[big] += drift; }   // the parts add up to the move as it is said
        return shown.Where(kv => kv.Value != 0).OrderByDescending(kv => Math.Abs(kv.Value)).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    /// <summary>Why the price moved, in the world's terms, each cause with its figure ("down 19% on the year: −25% heavy selling; +4% your
    /// house holds 36% of all there is; +2% a war"): wars, sieges, worlds in revolt, raiders, closed ports, a house buying or selling
    /// heavily, a hoard, a standing shortage, the merchants' stocks, or the market settling. The figures are <see cref="GoodState.Parts"/>.</summary>
    private string Cause(World w, GoodDef d, GoodState g, double before, int wars, double supplyNow, double supplyNorm, double demandNow, double demandNorm, double targetStock, double premiumBefore = 0, string holderBefore = "")
    {
        double move = before <= 0 ? 0 : (g.Price - before) / before * 100;
        int said = (int)Math.Round(Math.Abs(move), MidpointRounding.AwayFromZero);
        // a house whose holding adds a hundredth or more to the price is named, whichever way the price went
        string holder = g.CornerPremium >= 0.01 && w.House(g.CornerHouse) is { } hoarder
            ? $"{(hoarder.Id == w.Protagonist?.HouseId ? "your house" : hoarder.Name)} {(g.Cornered ? "has cornered it and holds" : "holds")} {g.CornerShare * 100:0}% of all there is" : "";
        string adds = holder.Length > 0 ? $"{holder}, which adds {g.CornerPremium * 100:0}% to the price the market settles at" : "";
        if (said == 0 || g.Parts.Count == 0) return adds.Length > 0 ? "steady: " + adds : "steady";
        var why = new List<string>(); bool holdSaid = false;
        foreach (var (key, pct) in g.Parts)
        {
            string says = PartSays(w, d, g, key, pct, wars, supplyNow, supplyNorm, holder, premiumBefore, holderBefore);
            if (key == PartHold && holder.Length > 0) holdSaid = true;
            why.Add($"{(pct > 0 ? "+" : "−")}{Math.Abs(pct)}% {says}");
        }
        if (!holdSaid && adds.Length > 0) why.Add(adds);
        return $"{(move > 0 ? "up" : "down")} {said}% on the year: {string.Join("; ", why)}";
    }

    /// <summary>One cause of a year's move in words, by which way it pushed.</summary>
    private string PartSays(World w, GoodDef d, GoodState g, string key, int pct, int wars, double supplyNow, double supplyNorm, string holder, double premiumBefore, string holderBefore)
    {
        bool up = pct > 0; string mine = w.Protagonist?.HouseId ?? "";
        switch (key)
        {
            case PartWar:
                if (up) return w.Wars.Count > 4 ? "war across the Reach" : wars == 1 ? "a war" : $"{Number(wars)} wars";
                return wars == 0 ? "peace" : "the yards have bought ahead for the war";
            case PartFlow:
            {
                if (!up) return supplyNow > supplyNorm * 1.02 ? "more is coming up" : "demand is falling";
                var why = new List<string>();
                if (supplyNow < supplyNorm * 0.98)
                {
                    var sieged = w.Sieges.Keys.Select(id => w.Holding(id)).Where(h => h != null && Yields(h!, d.Id)).Select(h => h!.Name).OrderBy(n => n, StringComparer.Ordinal).Take(2).ToList();
                    if (sieged.Count > 0) why.Add(string.Join(" and ", sieged) + " under siege");
                    int risen = w.Holdings.Values.Count(h => h.InRebellion && Yields(h, d.Id));
                    if (risen > 0) why.Add(risen == 1 ? "a world in revolt" : $"{Number(risen)} worlds in revolt");
                    var lawless = w.Galaxy?.Regions.Where(r => RegionSystem.StateOf(w, r.Id).Lawlessness >= 60 && w.Holdings.Values.Any(h => w.Galaxy.System(h.SystemId)?.RegionId == r.Id && Yields(h, d.Id))).Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
                    if (lawless != null) why.Add($"raiders on the lanes of {lawless}");
                }
                var closed = w.Nations.Where(n => _nations.Def(n.Id) is { } nd && nd.Exports.ContainsKey(d.Id) && n.AtWar).Select(n => _nations.Def(n.Id)!.Name).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
                if (closed != null) why.Add($"no ships from {closed}");
                if (why.Count == 0) why.Add(supplyNow < supplyNorm * 0.98 ? "less is coming up" : "demand is rising");
                return string.Join(", ", why);
            }
            case PartShort: return up ? "the Reach burns more than it brings up" : "the Reach's shortfall eases";
            case PartStock: return up ? "the merchants' stocks are thin" : "the merchants' stocks fill";
            case PartOrders:
                if (up)
                {
                    if (g.TopBought >= 2 && w.House(g.TopBuyer) is { } buyer)
                        return buyer.Id == mine ? $"your own order of {g.TopBought:0} took {100 * g.TopBought / Math.Max(1, g.StockRef):0}% of what the merchants held" : $"heavy buying by {buyer.Name}";
                    return "buying on the exchanges";
                }
                { int sold = w.Counter(SellKey(w.Turn, mine, d.Id)); return sold >= 2 && sold * 2 >= g.Sold ? $"your own sales of {sold}" : "heavy selling"; }
            case PartHold:
                if (holder.Length > 0) return up || g.CornerPremium >= premiumBefore - 0.005 ? holder : $"{holder}, a smaller share than it was";
                return w.House(holderBefore) is { } gone ? $"{(gone.Id == mine ? "your house" : gone.Name)} no longer holds a third of all there is" : "no house holds a third of it now";
            case PartGlut: return up ? "the glut is being used up" : "more is dug than anyone wants";
            // which limit it is goes by where the price is held and not by the way this year moved it: a ceiling that eases lifts the price
            case PartLimit: return g.Target <= d.Base * _trade.Market.Rules.FloorPct / 100.0 + 1e-9 || (g.Target < d.Base) ? "the floor no price falls below" : "the ceiling no price rises above";
            default: return up ? "the price recovering from earlier years" : "earlier years' rise wearing off";
        }
    }

    private static string Number(int n) => n switch { 2 => "two", 3 => "three", 4 => "four", 5 => "five", _ => n.ToString() };
    private bool Yields(Holding h, string good) =>
        (_trade.Holdings.Spec(h.Specialization)?.BaseYield.Get(good) ?? 0) > 0 || h.Buildings.Any(b => (_trade.Holdings.Building(b)?.Yield.Get(good) ?? 0) > 0) || (good == Resource.Materials && h.IsClaim);

    // ---------------------------------------------------------------- orders

    /// <summary>Has the house a market of its own, or the capital? Then it trades at the narrow spread; otherwise the caravaneers take a wider one.</summary>
    public static bool HasMarket(World w, string houseId, HoldingCatalog holdings) =>
        (holdings.ExchangeBuildings.Count > 0 && w.HoldingsOf(houseId).Any(h => h.Buildings.Any(b => holdings.ExchangeBuildings.Contains(b)))) || RegionSystem.CapitalHolder(w)?.Id == houseId;

    private static double Spread(World w, string houseId, TradeRules t) => SpreadPct(w, t, houseId) / 100.0;
    private static double Tariff(World w, string houseId, TradeRules t) =>
        t.Policies.IsEmpty ? 1 : Math.Max(0.1, 1 + (PolicySystem.ReachModifierFor(w, t.Policies, "market_price_pct", houseId)   // the law of the Reach, and its edicts, fall only on the houses of the Reach (docs/BREAKAWAY.md, docs/EDICTS.md)
            + PolicySystem.Modifier(w, t.Policies, houseId, "market_price_pct")) / 100.0);

    /// <summary>The price a house would pay for the next unit, with its spread and the tariff, before its order's own weight. Never less
    /// than what the merchants would pay the house for one (<see cref="SellPrice"/>): a law of trade that takes more off a purchase than
    /// the half of the spread used to leave the price to buy below the price to sell, so that a good bought and sold again at once made
    /// money (docs/STEAM_REVIEW.md 8: "buy 1,186, sell 1,309"). The law's saving stops at the merchants' own price.
    /// Under an edict of maximum prices no house pays more than its ceiling, spread and law of trade and all (docs/EDICTS.md: "that good
    /// bought and sold at no more than 125 in the hundred"; docs/PERSONA_PLAYTEST.md B5: the ceiling was put on the market's price and the
    /// spread laid on top).</summary>
    public static double BuyPrice(World w, TradeRules t, string houseId, string good) =>
        t.Market.Good(good) is { } d ? EdictSystem.Capped(w, d, Math.Max(HerePrice(w, t, houseId, d) * (1 + Spread(w, houseId, t) / 2) * Tariff(w, houseId, t), SellPrice(w, t, houseId, good))) : double.MaxValue;
    /// <summary>The market's price of a good as it may be traded: the year's price, held under an edict's ceiling where one stands on
    /// it. What the Exchange shows as the market's price, and what goods are worth when they are paid in place of credits.</summary>
    public static double PriceOf(World w, MarketCatalog m, string good) =>
        m.Good(good) is { } d ? EdictSystem.Capped(w, d, w.Market?.Good(d.Id)?.Price ?? d.Base) : 0;   // read only: a world with no market yet stands at base
    /// <summary>What the law of trade and its edicts add to a purchase or take off it, as a share of the price ("−18" in the hundred), for
    /// the Exchange's words.</summary>
    public static int TariffPct(World w, TradeRules t, string houseId) => (int)Math.Round((Tariff(w, houseId, t) - 1) * 100);
    /// <summary>The spread the house trades at, in the hundred: its own market's, or the caravaneers'.</summary>
    public static int SpreadPct(World w, TradeRules t, string houseId) => Narrowed(w, houseId, HasMarket(w, houseId, t.Holdings) ? t.Market.Rules.SpreadPct : t.Market.Rules.CaravanSpreadPct);
    /// <summary>A trade hub of the house's narrows its spread (<see cref="GreatWorks"/>), never below the least.</summary>
    private static int Narrowed(World w, string houseId, int pct) => GreatWorks.SpreadCut(w, houseId) is > 0 and var cut ? Math.Max(Math.Min(pct, GreatWorks.LeastSpread), pct - cut) : pct;
    public static double SellPrice(World w, TradeRules t, string houseId, string good) =>
        t.Market.Good(good) is { } d ? HerePrice(w, t, houseId, d) * (1 - Spread(w, houseId, t) / 2) : 0;
    /// <summary>The price in the region a house trades in, which is its seat's (docs/REGIONS_TRADE.md), held under an edict's ceiling: what its two prices are made from.</summary>
    public static double HerePrice(World w, TradeRules t, string houseId, GoodDef d) => EdictSystem.Capped(w, d, Of(w, t.Market).Goods[d.Id].Price * RegionMarket.Factor(w, d.Id, RegionMarket.HomeOf(w, houseId)));

    /// <summary>What buying <paramref name="units"/> would cost: each unit dearer than the last by the order's share of the stock the
    /// turn opened with, counting what has already been bought this turn (so an order split in ten costs what it costs whole).</summary>
    public static TradeQuote QuoteBuy(World w, TradeRules t, string houseId, string good, int units)
    {
        var d = t.Market.Good(good); var house = w.House(houseId);
        if (d == null || house == null) return new TradeQuote(0, 0, "not a thing the exchanges deal in");
        if (units <= 0) return new TradeQuote(0, 0, "nothing ordered");
        if (!d.Buy) return new TradeQuote(0, 0, $"{d.Name.ToLowerInvariant()} are not bought on the exchanges");
        if (d.License.Length > 0 && (t.Policies.IsEmpty || PolicySystem.ReachModifier(w, t.Policies, d.License) <= 0)) return new TradeQuote(0, 0, good == Resource.Isotopes ? "weapons-grade isotopes cannot be bought on any open market: they are brought up or made, and may be sold" : $"{d.Name.ToLowerInvariant()} need a licence of the Senate");
        if (SenateSystem.Embargoed(w, houseId)) return new TradeQuote(0, 0, "the Senate's embargo closes the exchanges to you");
        var g = Of(w, t.Market).Goods[d.Id];
        if (g.Stock < units) return new TradeQuote(0, 0, g.Stock < 1 ? $"the merchants have no {Resource.Label(good)} to sell" : $"the merchants hold only {Math.Floor(g.Stock):0}");
        double unit = BuyPrice(w, t, houseId, good); double reference = Math.Max(4, g.StockRef); double already = Math.Max(0, g.Bought - g.Sold);
        double cost = unit * (units + t.Market.Rules.ImpactPct / 100.0 * (units * already + units * units / 2.0) / reference);
        cost = Math.Min(cost, EdictSystem.Capped(w, d, cost / units) * units);   // however large the lot, no unit above an edict's ceiling
        // every unit at the same price, to the single credit and rounded up: the lot is that price times the count
        int each = Math.Max(1, (int)Math.Ceiling(cost * Money.PerUnit / units - 1e-6)); long exact = (long)each * units;
        int credits = (int)((exact + Money.PerUnit - 1) / Money.PerUnit);
        return new TradeQuote(credits, cost / units, house.Treasury.Total < exact ? $"needs {Money.Exact(exact)} credits" : null) { Unit = each, Exact = exact };
    }

    /// <summary>The least a unit is taken for, however many went before it: this share of the quoted price.</summary>
    public const double SaleFloor = 0.3;
    /// <summary>What the first <paramref name="units"/> sold in a year fetch together, counted in units at the quoted price: each goes for a
    /// little less than the one before it (by the rules' sellImpactPct of its share of the stock), down to <see cref="SaleFloor"/>. A lot is
    /// the difference of two of these, so an order split in ten fetches what it fetches whole.</summary>
    public static double Fetched(MarketRules rules, double stock, double units)
    {
        double k = Math.Max(0.01, rules.SellImpactPct / 100.0) / Math.Max(4, stock), full = Math.Min(units, Math.Log(1 / SaleFloor) / k);
        return (1 - Math.Exp(-k * full)) / k + (units - full) * SaleFloor;
    }
    /// <summary>What selling <paramref name="units"/> would fetch: each unit cheaper than the last by the order's weight; never less than
    /// three-tenths of the quoted price.</summary>
    public static TradeQuote QuoteSell(World w, TradeRules t, string houseId, string good, int units)
    {
        var d = t.Market.Good(good); var house = w.House(houseId);
        if (d == null || house == null) return new TradeQuote(0, 0, "not a thing the exchanges deal in");
        if (units <= 0) return new TradeQuote(0, 0, "nothing offered");
        if (!d.Sell) return new TradeQuote(0, 0, $"{d.Name.ToLowerInvariant()} {(d.Name.EndsWith("s") ? "are" : "is")} not sold on the exchanges" + (d.Id == Resource.Manpower ? ": hire men out to the free companies instead, on the Exchange's manpower row" : ""));
        if (SenateSystem.Embargoed(w, houseId)) return new TradeQuote(0, 0, "the Senate's embargo closes the exchanges to you");
        if (house.Treasury.Get(good) < units) return new TradeQuote(0, 0, $"you hold only {house.Treasury.Get(good)}");
        var g = Of(w, t.Market).Goods[d.Id];
        double unit = SellPrice(w, t, houseId, good); double already = Math.Max(0, g.Sold - g.Bought);
        double fetched = unit * (Fetched(t.Market.Rules, g.StockRef, already + units) - Fetched(t.Market.Rules, g.StockRef, already));
        // every unit at the same price, to the single credit and rounded down: the lot is that price times the count
        int each = Math.Max(0, (int)Math.Floor(fetched * Money.PerUnit / units + 1e-6)); long exact = (long)each * units;
        return new TradeQuote((int)(exact / Money.PerUnit), fetched / units, null) { Unit = each, Exact = exact };
    }

    public static bool Buy(World w, TradeRules t, string houseId, string good, int units)
    {
        var q = QuoteBuy(w, t, houseId, good, units); if (q.Refusal != null) return false;
        var house = w.House(houseId)!; var g = Of(w, t.Market).Goods[good];
        house.Treasury.AddCoin((int)-q.Exact); house.Treasury.Add(good, units);   // paid to the single credit (docs/MONEY.md)
        g.Stock -= units; g.Bought += units;
        double mine = w.Counter($"market_buy:{w.Turn}:{houseId}:{good}") + units; w.WorldCounters[$"market_buy:{w.Turn}:{houseId}:{good}"] = (int)mine;
        if (mine > g.TopBought) { g.TopBought = mine; g.TopBuyer = houseId; }
        w.WorldCounters[BoughtCounter] = w.Counter(BoughtCounter) + units;
        if (Resource.IsStrategic(good)) w.WorldCounters["procured"] = w.Counter("procured") + units;
        return true;
    }

    public static bool Sell(World w, TradeRules t, string houseId, string good, int units)
    {
        var q = QuoteSell(w, t, houseId, good, units); if (q.Refusal != null) return false;
        var house = w.House(houseId)!; var g = Of(w, t.Market).Goods[good];
        house.Treasury.AddCoin((int)q.Exact); house.Treasury.Add(good, -units);   // paid to the single credit (docs/MONEY.md)
        g.Stock += units; g.Sold += units;
        w.WorldCounters[SellKey(w.Turn, houseId, good)] = w.Counter(SellKey(w.Turn, houseId, good)) + units;   // whose sales, for the price note and the year's record
        w.WorldCounters[SoldCounter] = w.Counter(SoldCounter) + units;
        return true;
    }

    /// <summary>What a house bought and sold of a good in a year, by its orders on the exchanges.</summary>
    public static string BuyKey(int turn, string houseId, string good) => $"market_buy:{turn}:{houseId}:{good}";
    public static string SellKey(int turn, string houseId, string good) => $"market_sell:{turn}:{houseId}:{good}";

    /// <summary>Last year's order tallies are swept so the World does not carry them forever.</summary>
    public static void Sweep(World w)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("market_buy:") || k.StartsWith("market_sell:")).ToList())
        {
            var parts = k.Split(':'); if (parts.Length > 1 && int.TryParse(parts[1], out var turn) && turn < w.Turn) w.WorldCounters.Remove(k);
        }
    }
}
