using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>What a year of something would be worth to a house at the price the house would really get (docs/PERSONA_PLAYTEST.md, round
/// 1, K-01: "PAYS BACK at the price I would actually get after the spread and my own weight on the market, given my current output").
/// <para><paramref name="Worth"/> is the year at that price, in the books' hundreds; <paramref name="AtMarket"/> the same at the market's
/// price, as the ledger values a line (<see cref="Economy.WorthOf(World, Resources)"/>); <paramref name="Flood"/> says, where it would,
/// that the house's own output would be a large part of all the Reach brings up of a good ("" otherwise); <paramref name="Says"/> how the
/// worth is made, good by good.</para></summary>
public sealed record SaleWorth(double Worth, double AtMarket, string Flood, string Says)
{
    /// <summary>The year to the nearest hundred.</summary>
    public int PerYear => (int)Math.Round(Worth);
    public int MarketPerYear => (int)Math.Round(AtMarket);
    /// <summary>What the house gets of the market's price, good by good, this year: a unit's worth to the house over the market's settled price
    /// (its spread, its own weight, what it would otherwise buy). A year gone by is valued for the house at that year's prices times this, so a
    /// payback over a range is at the price the house would get, as the one-figure payback beside it is (the Paradox player's round 3, bug 13:
    /// PAYS BACK "2 to 4 years" at the market's price against 7 years at the house's in the same row).</summary>
    public IReadOnlyDictionary<string, double> Share { get; init; } = new Dictionary<string, double>();
}

public static class HouseValue
{
    /// <summary>The share of all the Reach brings up of a good, in the hundred, past which the house's own output is said to weigh on the price.</summary>
    public const int FloodPct = 30;

    /// <summary>What <paramref name="added"/>, a year's yield less its keep, is worth to the house a year, given what the house already
    /// makes and burns of each good (<paramref name="houseNet"/>, its ledger's net for the year). A good the house is short of saves what it
    /// would pay for it (its buy price, spread and tariff and all); one it has over is sold, at the price it would get for its whole
    /// surplus sold at once after the spread and its order's weight, less what the surplus fetches without it. Credits are credits; what
    /// the exchanges do not take (clout, men) is worth what the ledger says it is.</summary>
    public static SaleWorth Of(World w, TradeRules t, string houseId, Resources houseNet, Resources added, HoldingCatalog? holdings = null)
    {
        double worth = added.Coin / (double)Money.PerUnit, market = Economy.WorthOf(w, added); var says = new List<string>(); string flood = ""; int coin = 0; var share = new Dictionary<string, double>();
        void Share(string r, double v, int a) { double at = Economy.WorthOf(w, r); if (a != 0 && at > 0) share[r] = v / a / at; }
        bool embargoed = SenateSystem.Embargoed(w, houseId);
        foreach (var r in Resource.All)
        {
            int a = added.Get(r); if (a == 0) continue;
            if (r == Resource.Credits) { worth += a; coin = a; continue; }   // the keep said, so the figures add (round 4, the newcomer: "3 helium-3 at 316", and 100 less than 3 × 316)
            var d = t.Market.Good(r); var g = w.Market?.Good(r);
            if (d == null || g == null || t.Market.Goods.Count == 0) { worth += a * Economy.WorthOf(w, r); continue; }
            int net = houseNet.Get(r);
            double v = 0; int shortBy = Math.Max(0, -net), over = Math.Max(0, net);
            if (a > 0 && r == Resource.Manpower) { var men = Men(w, t, houseId, net, a, holdings); worth += men.worth; says.Add(men.says); Share(r, men.worth, a); continue; }   // K-09
            if (a > 0)
            {
                int saves = Math.Min(a, shortBy), sold = a - saves;
                if (saves > 0) v += saves * (d.Buy && !embargoed ? MarketSystem.BuyPrice(w, t, houseId, r) : Economy.WorthOf(w, r));
                // while an embargo lies on the house, what it has over is kept in store: the exchanges will not buy it (K-08)
                if (sold > 0) v += embargoed && d.Sell ? 0 : d.Sell ? SaleOf(w, t, houseId, r, over + sold) - SaleOf(w, t, houseId, r, over) : sold * Economy.WorthOf(w, r);
                double each = v / a, at = Economy.WorthOf(w, r);
                says.Add(embargoed && d.Sell && sold > 0
                    ? $"{a} {Resource.Label(r)}" + (saves > 0 ? $", {saves} of them in place of what you would buy, at {Money.Show(Economy.WorthOf(w, r))} a unit; the other {sold}" : "") + $" worth nothing to you while the Senate's embargo closes the exchanges to you ({Counted.Years(SenateSystem.EmbargoLeft(w, houseId))} more): kept in store"
                    : $"{a} {Resource.Label(r)} at {Money.Show(each)} a unit{(Math.Abs(each - at) * Money.PerUnit >= 1 ? $" (the market's price is {Money.Show(at)})" : "")}{(saves > 0 && sold == 0 ? ", what you would otherwise buy" : saves > 0 ? $", {saves} of them in place of what you buy" : over > 0 ? $", sold with the {over} you have over" : ", sold")}");
                double reach = Math.Max(1, g.LastProduction);
                int pct = (int)Math.Round((over + sold) * 100.0 / (reach + sold));
                if (sold > 0 && pct >= FloodPct && flood.Length == 0)
                    flood = $"Your own {Resource.Label(r)} would be about {pct} in the hundred of all the Reach brings up: the more of it you bring to market, the further its price falls.";
            }
            else
            {
                int less = -a, fromOver = Math.Min(less, over), bought = less - fromOver;
                if (fromOver > 0) v -= d.Sell ? SaleOf(w, t, houseId, r, over) - SaleOf(w, t, houseId, r, over - fromOver) : fromOver * Economy.WorthOf(w, r);
                if (bought > 0) v -= bought * (d.Buy ? MarketSystem.BuyPrice(w, t, houseId, r) : Economy.WorthOf(w, r));
                says.Add($"{less} {Resource.Label(r)} it burns, at {Money.Show(-v / less)} a unit");
            }
            worth += v; Share(r, v, a);
        }
        // the coin said too, last, so the figures add (round 4, the newcomer: "3 helium-3 at 316 a unit", and the year 100 less than 3 × 316)
        if (coin < 0) says.Add($"less the {Money.Credits(-coin)} it costs a year"); else if (coin > 0) says.Add($"{(says.Count > 0 ? "and " : "")}{Money.Credits(coin)} in coin");
        return new SaleWorth(worth, market, flood, string.Join("; ", says)) { Share = share };
    }

    /// <summary>What <paramref name="a"/> more men a year are worth to the house (the persona loop, round 2, K-09): those its worlds can still
    /// muster at the market's price (held under any edict's ceiling: what it would otherwise pay for men), and those past its muster cap
    /// at what the brokers pay to hire them out (<see cref="HireOut"/>), for that is all they fetch. <paramref name="net"/> is the house's
    /// own year's net of men; the cap is its worlds' (with their cities and works where <paramref name="holdings"/> is given).</summary>
    public static (double worth, string says) Men(World w, TradeRules t, string houseId, int net, int a, HoldingCatalog? holdings = null)
    {
        int held = w.House(houseId)?.Treasury.Manpower ?? 0, cap = holdings != null ? Economy.MusterCap(w, houseId, holdings) : Economy.MusterCap(w, houseId);
        int room = Math.Max(0, cap - held - Math.Max(0, net)), kept = Math.Min(a, room), hired = a - kept;
        double market = HireOut.MarketPrice(w, t.Market), each = HireOut.UnitPrice(w, t.Market, Math.Max(1, hired));
        double worth = kept * market + hired * each;
        string says = hired == 0 ? $"{a} manpower at {Money.Show(market)} a man, the market's price: your worlds can muster {HireOut.Men(room)} more before their cap of {cap}"
            : kept == 0 ? $"{a} manpower past your worlds' muster cap of {cap}, hired out at {Money.Show(each)} a man (the market's {Money.Show(market)}, less the brokers' cut and the men on their hands)"
            : $"{a} manpower: {kept} your worlds can still muster, at the market's {Money.Show(market)} a man; the other {hired} past their cap of {cap}, hired out at {Money.Show(each)} a man";
        return (worth, says);
    }


    /// <summary>What a year's line of a year gone by would have been worth to the house, in the books' hundreds: its credits as they are, and each
    /// good at that year's price times what the house gets of the market's price now (<see cref="SaleWorth.Share"/>). <paramref name="years"/>
    /// 0 is this year, at the settled price.</summary>
    public static double WorthAgo(World w, Resources line, int years, IReadOnlyDictionary<string, double> share)
    {
        double sum = line.Coin / (double)Money.PerUnit;
        foreach (var r in Resource.All)
        {
            int n = line.Get(r); if (n == 0) continue;
            var one = new Resources(); one.Set(r, n);
            sum += MarketSystem.WorthAgo(w, one, years) * (r == Resource.Credits ? 1 : share.GetValueOrDefault(r, 1));
        }
        return sum;
    }

    /// <summary>What <paramref name="units"/> of a good fetch sold in one lot at the start of a year, after the house's spread and the
    /// order's weight, in the books' hundreds (<see cref="MarketSystem.QuoteSell"/> with nothing sold before it).</summary>
    public static double SaleOf(World w, TradeRules t, string houseId, string good, double units)
    {
        if (units <= 0) return 0;
        var g = MarketSystem.Of(w, t.Market).Goods[good]; double unit = MarketSystem.SellPrice(w, t, houseId, good), reference = Math.Max(4, g.StockRef);
        return unit * Math.Max(0.3 * units, units - t.Market.Rules.ImpactPct / 100.0 * (units * units / 2.0) / (reference + units));
    }

    /// <summary>A thing that could be built or founded, at the price the house would get: its year's worth to the house, and its payback
    /// against what it costs at this year's prices.</summary>
    public static BuildYield ForHouse(World w, TradeRules t, string houseId, Resources houseNet, BuildYield at, HoldingCatalog? holdings = null)
    {
        var sale = Of(w, t, houseId, houseNet, at.Net, holdings);
        return at with { Worth = sale.Worth, AtMarket = at.Worth, Flood = sale.Flood, SaleSays = sale.Says };
    }
}
