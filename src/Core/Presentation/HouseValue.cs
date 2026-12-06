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
    public static SaleWorth Of(World w, TradeRules t, string houseId, Resources houseNet, Resources added)
    {
        double worth = added.Coin / (double)Money.PerUnit, market = Economy.WorthOf(w, added); var says = new List<string>(); string flood = "";
        foreach (var r in Resource.All)
        {
            int a = added.Get(r); if (a == 0) continue;
            if (r == Resource.Credits) { worth += a; continue; }
            var d = t.Market.Good(r); var g = w.Market?.Good(r);
            if (d == null || g == null || t.Market.Goods.Count == 0) { worth += a * Economy.WorthOf(w, r); continue; }
            int net = houseNet.Get(r);
            double v = 0; int shortBy = Math.Max(0, -net), over = Math.Max(0, net);
            if (a > 0)
            {
                int saves = Math.Min(a, shortBy), sold = a - saves;
                if (saves > 0) v += saves * (d.Buy && !SenateSystem.Embargoed(w, houseId) ? MarketSystem.BuyPrice(w, t, houseId, r) : Economy.WorthOf(w, r));
                if (sold > 0) v += d.Sell && !SenateSystem.Embargoed(w, houseId) ? SaleOf(w, t, houseId, r, over + sold) - SaleOf(w, t, houseId, r, over) : sold * Economy.WorthOf(w, r);
                double each = v / a, at = Economy.WorthOf(w, r);
                says.Add($"{a} {Resource.Label(r)} at {Money.Show(each)} a unit{(Math.Abs(each - at) * Money.PerUnit >= 1 ? $" (the market's price is {Money.Show(at)})" : "")}{(saves > 0 && sold == 0 ? ", what you would otherwise buy" : saves > 0 ? $", {saves} of them in place of what you buy" : over > 0 ? $", sold with the {over} you have over" : ", sold")}");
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
            worth += v;
        }
        return new SaleWorth(worth, market, flood, string.Join("; ", says));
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
    public static BuildYield ForHouse(World w, TradeRules t, string houseId, Resources houseNet, BuildYield at)
    {
        var sale = Of(w, t, houseId, houseNet, at.Net);
        return at with { Worth = sale.Worth, AtMarket = at.Worth, Flood = sale.Flood, SaleSays = sale.Says };
    }
}
