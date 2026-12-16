using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Repeating trades on the Exchange (docs/QOL_PLAYTEST.md 20; docs/ECONOMY_MARKET.md, "Standing orders"): a house tells the Exchange to
/// buy or sell so many units of a good every year, as Stellaris's market does, so that a deficit of helium-3 need not be bought by hand
/// every year. One order a good a house, to buy or to sell. Each runs at the turn of the year, before the house's people act: so the
/// marshal, who buys fuel when the tanks will not last the year, buys only what the order has left short, and the two never buy the
/// same fuel twice. An order the treasury cannot pay for in full buys as many as it can and says so. RNG-free.
/// </summary>
public static class StandingOrders
{
    public const int Most = 99;
    /// <summary>How often an order that does nothing year after year is said, once it has been said twice.</summary>
    public const int IdleSaidEvery = 5;
    public const string Kind = "order";

    public static IEnumerable<StandingOrder> Of(World w, string houseId) =>
        (w.Market?.Standing ?? new List<StandingOrder>()).Where(o => o.HouseId == houseId).OrderBy(o => o.Good, StringComparer.Ordinal);
    public static StandingOrder? Find(World w, string houseId, string good) => w.Market?.Standing.FirstOrDefault(o => o.HouseId == houseId && o.Good == good);

    /// <summary>What the house's own building sites will want of a good at their next instalments, beyond what its stores hold now: the
    /// sites that are not paused and not a company's, a stalled one's missed share among them.</summary>
    public static int BuildsWant(World w, string houseId, string good)
    {
        var house = w.House(houseId); if (house == null) return 0;
        int due = w.Projects.Where(p => p.OwnerId == houseId && p.CompanyId.Length == 0 && !p.Paused).Sum(p => ProjectSystem.NextInstalment(p).Get(good));
        return Math.Max(0, due - house.Treasury.Get(good));
    }
    /// <summary>How many units the order asks for this year: its units, or for the building sites what they want, up to its units.</summary>
    public static int Asks(World w, StandingOrder o) => o.ForBuilds ? Math.Min(o.Units, BuildsWant(w, o.HouseId, o.Good)) : o.Units;
    public const string NoneWanted = "the stores hold what the building sites will take";
    /// <summary>The order in words: "Buy 4 materials every year", "Buy up to 6 materials a year, as the building sites want".</summary>
    public static string Name(StandingOrder o) => o.ForBuilds ? $"Buy up to {o.Units} {Resource.Label(o.Good).ToLowerInvariant()} a year, as the building sites want"
        : $"{(o.Sell ? "Sell" : "Buy")} {o.Units} {Resource.Label(o.Good).ToLowerInvariant()} every year";

    /// <summary>Why an order cannot be given (units 0 takes the good's order away), or null.</summary>
    public static string? Refusal(World w, TradeRules t, string houseId, string good, bool sell, int units, bool forBuilds = false)
    {
        if (forBuilds && sell) return "an order for the building sites buys; it does not sell";
        var d = t.Market.Good(good); if (d == null || w.House(houseId) == null) return "not a thing the exchanges deal in";
        if (units < 0 || units > Most) return $"from 1 to {Most} units a year";
        if (units == 0) return Find(w, houseId, good) == null ? "there is no standing order for it" : null;
        if (sell && !d.Sell) return $"{d.Name.ToLowerInvariant()} are not sold on the exchanges";
        if (!sell && !d.Buy) return $"{d.Name.ToLowerInvariant()} are not bought on the exchanges";
        if (!sell && d.License.Length > 0 && (t.Policies.IsEmpty || PolicySystem.ReachModifier(w, t.Policies, d.License) <= 0))
            return good == Resource.Isotopes ? "weapons-grade isotopes cannot be bought on any open market" : $"{d.Name.ToLowerInvariant()} need a licence of the Senate";
        return null;
    }

    public const string NoneHeld = "none held to sell";
    /// <summary>When a sale finds what the house's worlds and ventures bring in: they come into the stores as the next year opens, after the
    /// orders have run, so they are sold the year after (round 4, the politician, C11: "would sell nothing: none held to sell", given all the same).</summary>
    public const string ComesLater = "What your worlds and ventures bring in comes into the stores as the next year opens, after the orders have run, so this order sells it as that year ends.";
    /// <summary>Give, change or (units 0) take away a house's standing order for a good.</summary>
    public static void Set(World w, MarketCatalog cat, string houseId, string good, bool sell, int units, bool forBuilds = false)
    {
        var market = MarketSystem.Of(w, cat); var o = Find(w, houseId, good);
        if (units <= 0) { if (o != null) market.Standing.Remove(o); return; }
        if (o == null) { o = new StandingOrder { HouseId = houseId, Good = good, Since = w.Turn }; market.Standing.Add(o); }
        o.Sell = sell; o.Units = Math.Min(Most, units); o.ForBuilds = forBuilds && !sell;
    }

    /// <summary>What an order would do if the year turned now: how many units, and what they come to in single credits (a cost for a
    /// purchase, what is fetched for a sale). A purchase the merchants or the treasury cannot meet in full is cut to what they can, and
    /// the reason given is what stops the next unit: "the merchants hold only 3" when 3 are bought of 4, and the treasury's want when not
    /// even one can be paid for, not the stock that was never the bar (docs/PERSONA_PLAYTEST.md B7: "0 of 4: the merchants hold only 3").</summary>
    public static (int units, long exact, string? why) Preview(World w, TradeRules t, StandingOrder o)
    {
        var house = w.House(o.HouseId); if (house == null) return (0, 0, "no house");
        if (o.Sell)
        {
            int n = Math.Min(o.Units, house.Treasury.Get(o.Good)); if (n <= 0) return (0, 0, NoneHeld);
            var q = MarketSystem.QuoteSell(w, t, o.HouseId, o.Good, n);
            return q.Refusal != null ? (0, 0, q.Refusal) : (n, q.Exact, n < o.Units ? $"only {n} held" : null);
        }
        int ask = Asks(w, o); if (ask <= 0) return (0, 0, NoneWanted);
        var full = MarketSystem.QuoteBuy(w, t, o.HouseId, o.Good, ask); if (full.Refusal == null) return (ask, full.Exact, null);
        string? why = full.Refusal;
        for (int n = ask - 1; n >= 1; n--)
        {
            var q = MarketSystem.QuoteBuy(w, t, o.HouseId, o.Good, n);
            if (q.Refusal == null) return (n, q.Exact, why);
            why = q.Refusal;   // what stops this many, so that what is said is what stops the next unit after those bought
        }
        return (0, 0, why);
    }

    /// <summary>What an order would do at this year's price, in a sentence (docs/PERSONA_PLAYTEST.md, round 1, K-22: "'it would cost
    /// nothing (0 of 1: needs 1,102 credits)'. It would cost 1,102"): a purchase the treasury alone stops is said at its whole price, with
    /// what the house can pay for now; one the merchants or the law stop says how many of them could be had, and why.</summary>
    public static string PreviewSays(World w, TradeRules t, StandingOrder o)
    {
        var (units, exact, why) = Preview(w, t, o); string verb = o.Sell ? "fetch" : "cost"; int ask = o.Sell ? o.Units : Asks(w, o);
        if (!o.Sell && o.ForBuilds && ask <= 0) return $"It would buy nothing now: {NoneWanted}.";
        string sites = o.ForBuilds ? $"The building sites want {Counted.Of(ask, "unit")} more than the stores hold. " : "";
        if (units >= ask) return $"{sites}At this year's price {(o.ForBuilds ? "they" : "it")} would {verb} {Money.Exact(exact)}.";
        if (!o.Sell && MarketSystem.QuoteBuy(w, t, o.HouseId, o.Good, ask) is { Exact: > 0 } full)   // a price there is: only the treasury stands in the way
            return sites + (units > 0 ? $"At this year's price all {ask} would cost {Money.Exact(full.Exact)}; the house can pay for {units} of them now, {Money.Exact(exact)}."
                             : $"At this year's price it would cost {Money.Exact(full.Exact)}; the house cannot pay it now.");
        return sites + (units > 0 ? $"At this year's price {units} of {ask} would {verb} {Money.Exact(exact)}: {why}."
                         : $"At this year's price it would {(o.Sell ? "sell" : "buy")} nothing: {why}." + (o.Sell && why == NoneHeld ? " " + ComesLater : ""));
    }

    /// <summary>What a house's standing orders will add and take in the year ahead, one line each: the good in, the credits out (a
    /// purchase), or the other way (a sale): the credits as the lot is paid, in the books' hundreds with the single credits beside them
    /// in <see cref="Resources.Coin"/> (negative for a purchase), so the forecast is the lot to the credit.</summary>
    public static List<(string what, Resources delta)> Ahead(World w, TradeRules t, string houseId)
    {
        var list = new List<(string, Resources)>();
        foreach (var o in Of(w, houseId))
        {
            var (n, exact, _) = Preview(w, t, o); if (n <= 0) continue;
            var d = new Resources(); d.Set(o.Good, o.Sell ? -n : n);
            // to the single credit, as the lot is paid (docs/MONEY.md, "One ledger"): the hundreds, and the single credits beside them
            int sign = o.Sell ? 1 : -1; d.Credits = sign * (int)(exact / Money.PerUnit); d.Coin = sign * (int)(exact % Money.PerUnit);
            list.Add(($"standing order: {(o.Sell ? "sell" : "buy")} {n} {Resource.Label(o.Good)}", d));
        }
        return list;
    }

    /// <summary>The year turns: every standing order is carried out, in the order of the houses and the goods.</summary>
    public static void Run(World w, TradeRules t)
    {
        if (w.Market == null || w.Market.Standing.Count == 0) return;
        string? mine = w.Protagonist?.HouseId;
        foreach (var o in w.Market.Standing.OrderBy(o => o.HouseId, StringComparer.Ordinal).ThenBy(o => o.Good, StringComparer.Ordinal).ToList())
        {
            if (w.House(o.HouseId) == null) { w.Market.Standing.Remove(o); continue; }
            var (n, exact, why) = Preview(w, t, o); string good = Resource.Label(o.Good); int ask = o.Sell ? o.Units : Asks(w, o);
            if (!o.Sell && o.ForBuilds && ask <= 0)   // the sites want nothing the stores do not hold: a quiet year for it, not an idle one
            { o.LastTurn = w.Turn; o.LastUnits = 0; o.LastExact = 0; o.Idle = 0; o.LastSays = $"Nothing wanted in year {w.Turn}: {NoneWanted}."; continue; }
            bool done = n > 0 && (o.Sell ? MarketSystem.Sell(w, t, o.HouseId, o.Good, n) : MarketSystem.Buy(w, t, o.HouseId, o.Good, n));
            o.LastTurn = w.Turn; o.LastUnits = done ? n : 0; o.LastExact = done ? exact : 0; o.Idle = done ? 0 : o.Idle + 1;
            o.LastSays = !done ? $"Nothing {(o.Sell ? "sold" : "bought")} in year {w.Turn}: {why ?? "the exchanges would not deal"}."
                    + (o.Idle >= 2 ? $" It has {(o.Sell ? "sold" : "bought")} nothing for {Counted.Word(o.Idle)} years." : "")
                : n < ask ? $"{(o.Sell ? "Sold" : "Bought")} {n} of {ask} in year {w.Turn}, for {Money.Exact(exact)}: {why}."
                : $"{(o.Sell ? "Sold" : "Bought")} {n} in year {w.Turn}{(o.ForBuilds ? " for the building sites" : "")}, for {Money.Exact(exact)}.";
            // said only when it fell short: an order that does what it was told is quiet (docs/WEB_CLIENT.md, "Quiet by default"); one
            // that has done nothing two years running says it may be stopped, and after that is said only every fifth year (round 4,
            // the newcomer, R3: "Sell 3 helium-3 every year: nothing sold, none held to sell" every year, with no word that it could be stopped)
            bool tell = done ? n < ask : o.Idle <= 2 || o.Idle % IdleSaidEvery == 0;
            if (o.HouseId == mine && tell)
                w.Tell("warn", $"Your standing order to {(o.ForBuilds ? $"buy up to {o.Units} {good} a year for the building sites" : $"{(o.Sell ? "sell" : "buy")} {o.Units} {good} a year")}: {char.ToLowerInvariant(o.LastSays[0])}{o.LastSays[1..]}"
                    + (!done && o.Idle >= 2 ? " “Stop it” on the Exchange ends the order." : ""), "exchange:goods:" + o.Good);
        }
    }
}
