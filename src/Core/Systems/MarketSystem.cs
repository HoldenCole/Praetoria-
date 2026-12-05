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
            if (!w.Market.Goods.ContainsKey(d.Id))
                w.Market.Goods[d.Id] = new GoodState { Id = d.Id, Price = d.Base, Stock = d.MinStock, StockRef = d.MinStock, DemandShort = d.MinDemand, DemandLong = d.MinDemand, SupplyShort = d.MinDemand, SupplyLong = d.MinDemand, LastTotal = Total(w, d.Id), History = new List<double> { d.Base } };
        return w.Market;
    }

    private static int Total(World w, string good) => w.Houses.Values.Where(h => !World.Outsider(h.Id)).Sum(h => Math.Max(0, h.Treasury.Get(good)));

    /// <summary>What every house produced and needs of each good this turn, from its ledger.</summary>
    private Dictionary<string, (double produced, double needed)> Ledgers(World w)
    {
        var sums = _trade.Market.Goods.ToDictionary(g => g.Id, _ => (produced: 0.0, needed: 0.0));
        if (_economy == null) return sums;
        foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
            foreach (var line in _economy.Compute(w, h.Id, _fleets).Lines.Where(l => l.Kind != HouseTradeSystem.LedgerKind))   // goods passed from one house's store to another's are neither made nor used up
                foreach (var g in _trade.Market.Goods)
                {
                    int v = line.Delta.Get(g.Id); if (v == 0) continue;
                    var s = sums[g.Id]; sums[g.Id] = v > 0 ? (s.produced + v, s.needed) : (s.produced, s.needed - v);
                }
        // a company's ventures pay the company, which sells what they bring up: it is still the Reach's production
        foreach (var b in w.Businesses.Values.Where(b => b.CompanyId.Length > 0).OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            var line = _economy.VentureLine(w, b);
            foreach (var g in _trade.Market.Goods) { int v = line.Get(g.Id); if (v > 0) { var s = sums[g.Id]; sums[g.Id] = (s.produced + v, s.needed); } }
        }
        return sums;
    }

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
            double supply = d.MinDemand + produced + Imports(w, d.Id), demand = (d.MinDemand + needed) * (1 + d.WarPct * wars / 100.0);
            g.SupplyShort = g.SupplyLong = supply; g.DemandShort = g.DemandLong = demand;
            g.Stock = g.StockRef = TargetStock(d, rules, g); g.LastTotal = Total(w, d.Id); g.LastProduction = produced; g.LastConsumption = needed;
            // a good the Reach is short of from the first day opens at its premium, so the first year is not a false alarm
            g.Deficit = needed <= 0 ? 0 : Math.Clamp((needed - produced - Imports(w, d.Id)) / needed, 0, 1);
            g.Price = d.Base * (1 + rules.DeficitPct / 100.0 * g.Deficit); g.History = new List<double> { g.Price }; g.Cause = "the markets open";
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
            int total = Total(w, d.Id); double imports = Imports(w, d.Id);
            // conservation: what the houses hold changed by production less consumption, plus what they bought, less what they sold
            double consumed = Math.Max(needed, produced - unkept - (total - g.LastTotal) + (g.Bought - g.Sold));
            consumed = Math.Min(consumed, needed + Math.Max(8, g.LastTotal));   // an event that empties a treasury is not a year's appetite
            double supply = d.MinDemand + produced + imports, demand = (d.MinDemand + consumed) * (1 + d.WarPct * wars / 100.0);
            double prevSupplyLong = g.SupplyLong, prevDemandLong = g.DemandLong;
            // the first years teach the market what is usual for this world (the opening estimate knows upkeep, not building): the long
            // average learns as fast as the short one until the fifth year, so an opening is not read as a shock
            int longPct = w.Turn <= WarmUpTurns ? rules.ShortPct : rules.LongPct;
            g.SupplyShort += (supply - g.SupplyShort) * rules.ShortPct / 100.0; g.SupplyLong += (supply - g.SupplyLong) * longPct / 100.0;
            g.DemandShort += (demand - g.DemandShort) * rules.ShortPct / 100.0; g.DemandLong += (demand - g.DemandLong) * longPct / 100.0;
            double pressure = (g.DemandShort / Math.Max(0.01, g.DemandLong)) / Math.Max(0.01, g.SupplyShort / Math.Max(0.01, g.SupplyLong));
            // a standing deficit: the Reach needs more than it brings up and is shipped
            g.Deficit = needed <= 0 ? 0 : Math.Clamp((needed - produced - imports) / needed, 0, 1);
            // the merchants' stock: the traded share of the year's surplus or shortfall, then a drift back toward what they like to hold
            double target = TargetStock(d, rules, g);
            // only the ABNORMAL part of the year's surplus or shortfall reaches the stock: the Reach's usual surplus is already where it usually goes
            g.Stock = Math.Max(0, g.Stock + rules.SharePct / 100.0 * ((supply - demand) - (prevSupplyLong - prevDemandLong)));
            // a house that holds a third or more of all there is (CornerSystem): the merchants bring back half of what they would, a
            // quarter while it holds half, because what they bring is bought as it lands or priced out of reach
            double refill = CornerSystem.Standing(w, _trade.Market, d.Id) is { Top: { } most } held ? CornerSystem.Refill(most.Units, held.All) : 1;
            g.Stock += (target - g.Stock) * (g.Stock > target ? rules.ExcessRelaxPct : rules.RelaxPct * refill) / 100.0;   // a shortage refills slowly; a glut is carried beyond the Reach quickly
            double premiumBefore = g.CornerPremium; string holderBefore = g.CornerHouse;
            CornerSystem.Reckon(w, _trade.Market, d, g);   // who holds the most of it now, and what that adds to the price
            double depth = Math.Clamp(1 + rules.DepthPct / 100.0 * (1 - g.Stock / Math.Max(1, target)), 0.75, 1.75);
            double factor = (1 + d.Sensitivity * (pressure - 1)) * (1 + rules.DeficitPct / 100.0 * g.Deficit) * depth * (1 + g.CornerPremium);
            double targetPrice = d.Base * Math.Clamp(factor, rules.FloorPct / 100.0, rules.CapPct / 100.0);
            double before = g.Price;
            g.Price += (targetPrice - g.Price) * rules.EasePct / 100.0;
            g.Cause = Cause(w, d, g, before, wars, produced + imports, prevSupplyLong - d.MinDemand, demand, prevDemandLong, target, premiumBefore, holderBefore);
            g.History.Add(g.Price); while (g.History.Count > rules.HistoryKept) g.History.RemoveAt(0);
            g.LastProduction = produced; g.LastConsumption = consumed; g.LastTotal = total; g.Bought = 0; g.Sold = 0; g.TopBuyer = ""; g.TopBought = 0; g.StockRef = g.Stock;
            if (g.Price >= d.Base * rules.SpikePct / 100.0) { w.WorldFlags.Add("price_spike"); w.WorldFlags.Add("price_spike:" + d.Id); }
            if (g.Price <= d.Base * rules.SlumpPct / 100.0) { w.WorldFlags.Add("price_slump"); w.WorldFlags.Add("price_slump:" + d.Id); }
        }
        m.LastTick = w.Turn;
    }

    /// <summary>Why the price moved, in the world's terms: wars, sieges, worlds in revolt, raiders, closed ports, a house buying heavily,
    /// a standing shortage — or the market settling.</summary>
    private string Cause(World w, GoodDef d, GoodState g, double before, int wars, double supplyNow, double supplyNorm, double demandNow, double demandNorm, double targetStock, double premiumBefore = 0, string holderBefore = "")
    {
        double move = before <= 0 ? 0 : (g.Price - before) / before * 100;
        var why = new List<string>();
        // a house whose holding adds a hundredth or more to the price is named, whichever way the price went
        string holder = g.CornerPremium >= 0.01 && w.House(g.CornerHouse) is { } hoarder
            ? $"{(hoarder.Id == w.Protagonist?.HouseId ? "your house" : hoarder.Name)} {(g.Cornered ? "has cornered it and holds" : "holds")} {g.CornerShare * 100:0}% of all there is" : "";
        bool up = g.Price > before + 0.005, down = g.Price < before - 0.005;
        if (up)
        {
            if (wars > 0 && d.WarPct > 0) why.Add(w.Wars.Count > 4 ? "war across the Reach" : wars == 1 ? "a war" : $"{Number(wars)} wars");
            if (supplyNow < supplyNorm * 0.95)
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
            if (g.TopBought >= Math.Max(2, g.StockRef / 10) && w.House(g.TopBuyer) is { } buyer)
                why.Add(buyer.Id == w.Protagonist?.HouseId ? $"your own order of {g.TopBought:0} took {100 * g.TopBought / Math.Max(1, g.StockRef):0}% of what the merchants held" : $"heavy buying by {buyer.Name}");
            if (holder.Length > 0) why.Add(holder);
            if (g.Deficit >= 0.15) why.Add("the Reach burns more than it brings up");
            if (why.Count == 0) why.Add(g.Stock < targetStock * 0.9 ? "the merchants' stocks are thin" : "demand is rising");
        }
        else if (down)
        {
            if (wars == 0 && before > d.Base * 1.05) why.Add("peace");
            if (g.Sold > Math.Max(2, g.StockRef / 10)) why.Add("heavy selling");
            if (supplyNow > supplyNorm * 1.05) why.Add("more is coming up");
            if (premiumBefore >= 0.01 && g.CornerPremium <= 0 && w.House(holderBefore) is { } gone) why.Add($"{(gone.Id == w.Protagonist?.HouseId ? "your house" : gone.Name)} no longer holds a third of all there is");
            else if (holder.Length > 0 && g.CornerPremium < premiumBefore - 0.005) why.Add("the hoard is a smaller share of all there is");
            if (why.Count == 0) why.Add(before > d.Base ? "the market settles" : "the merchants' stocks are full");
            if (holder.Length > 0) why.Add("though " + holder);
        }
        else return holder.Length > 0 ? "steady: " + holder : "steady";
        return $"{(up ? "up" : "down")} {Math.Abs(move):0}% on the year: {string.Join("; ", why)}";
    }
    private static string Number(int n) => n switch { 2 => "two", 3 => "three", 4 => "four", 5 => "five", _ => n.ToString() };
    private bool Yields(Holding h, string good) =>
        (_trade.Holdings.Spec(h.Specialization)?.BaseYield.Get(good) ?? 0) > 0 || h.Buildings.Any(b => (_trade.Holdings.Building(b)?.Yield.Get(good) ?? 0) > 0) || (good == Resource.Materials && h.IsClaim);

    // ---------------------------------------------------------------- orders

    /// <summary>Has the house a market of its own, or the capital? Then it trades at the narrow spread; otherwise the caravaneers take a wider one.</summary>
    public static bool HasMarket(World w, string houseId, HoldingCatalog holdings) =>
        (holdings.ExchangeBuildings.Count > 0 && w.HoldingsOf(houseId).Any(h => h.Buildings.Any(b => holdings.ExchangeBuildings.Contains(b)))) || RegionSystem.CapitalHolder(w)?.Id == houseId;

    private static double Spread(World w, string houseId, TradeRules t) => (HasMarket(w, houseId, t.Holdings) ? t.Market.Rules.SpreadPct : t.Market.Rules.CaravanSpreadPct) / 100.0;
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
        t.Market.Good(good) is { } d ? EdictSystem.Capped(w, d, Math.Max(EdictSystem.Capped(w, d, Of(w, t.Market).Goods[d.Id].Price) * (1 + Spread(w, houseId, t) / 2) * Tariff(w, houseId, t), SellPrice(w, t, houseId, good))) : double.MaxValue;
    /// <summary>The market's price of a good as it may be traded: the year's price, held under an edict's ceiling where one stands on
    /// it. What the Exchange shows as the market's price, and what goods are worth when they are paid in place of credits.</summary>
    public static double PriceOf(World w, MarketCatalog m, string good) =>
        m.Good(good) is { } d ? EdictSystem.Capped(w, d, w.Market?.Good(d.Id)?.Price ?? d.Base) : 0;   // read only: a world with no market yet stands at base
    /// <summary>What the law of trade and its edicts add to a purchase or take off it, as a share of the price ("−18" in the hundred), for
    /// the Exchange's words.</summary>
    public static int TariffPct(World w, TradeRules t, string houseId) => (int)Math.Round((Tariff(w, houseId, t) - 1) * 100);
    /// <summary>The spread the house trades at, in the hundred: its own market's, or the caravaneers'.</summary>
    public static int SpreadPct(World w, TradeRules t, string houseId) => HasMarket(w, houseId, t.Holdings) ? t.Market.Rules.SpreadPct : t.Market.Rules.CaravanSpreadPct;
    public static double SellPrice(World w, TradeRules t, string houseId, string good) =>
        t.Market.Good(good) is { } d ? EdictSystem.Capped(w, d, Of(w, t.Market).Goods[d.Id].Price) * (1 - Spread(w, houseId, t) / 2) : 0;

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

    /// <summary>What selling <paramref name="units"/> would fetch: each unit cheaper than the last by the order's weight; never less than
    /// three-tenths of the quoted price.</summary>
    public static TradeQuote QuoteSell(World w, TradeRules t, string houseId, string good, int units)
    {
        var d = t.Market.Good(good); var house = w.House(houseId);
        if (d == null || house == null) return new TradeQuote(0, 0, "not a thing the exchanges deal in");
        if (units <= 0) return new TradeQuote(0, 0, "nothing offered");
        if (!d.Sell) return new TradeQuote(0, 0, $"{d.Name.ToLowerInvariant()} {(d.Name.EndsWith("s") ? "are" : "is")} not sold on the exchanges" + (d.Id == Resource.Manpower ? ": they will hire crews out to you, and will not buy yours" : ""));
        if (SenateSystem.Embargoed(w, houseId)) return new TradeQuote(0, 0, "the Senate's embargo closes the exchanges to you");
        if (house.Treasury.Get(good) < units) return new TradeQuote(0, 0, $"you hold only {house.Treasury.Get(good)}");
        var g = Of(w, t.Market).Goods[d.Id];
        double unit = SellPrice(w, t, houseId, good); double reference = Math.Max(4, g.StockRef) + Math.Max(0, g.Sold - g.Bought); double already = Math.Max(0, g.Sold - g.Bought);
        double fetched = unit * Math.Max(0.3 * units, units - t.Market.Rules.ImpactPct / 100.0 * (units * already + units * units / 2.0) / (reference + units));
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
        w.WorldCounters[SoldCounter] = w.Counter(SoldCounter) + units;
        return true;
    }

    /// <summary>Last year's order tallies are swept so the World does not carry them forever.</summary>
    public static void Sweep(World w)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("market_buy:")).ToList())
        {
            var parts = k.Split(':'); if (parts.Length > 1 && int.TryParse(parts[1], out var turn) && turn < w.Turn) w.WorldCounters.Remove(k);
        }
    }
}
