using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The year ahead (docs/MONEY.md, "Which year a figure belongs to"): what the turn at the end of this year will add to each of the
/// house's stores or take from it, before anything the head does in the year. It is the standing ledger (worlds, ventures, fleets and
/// their fuel, the loan's instalment, charters and the rest, GDD §17) less what goes out this year only (the next share of what is being
/// built, hastening) and what the household takes each year (tutors, allowances, the household's keep, a relative's own earnings paid
/// over to them), and of manpower no more
/// than the worlds can muster. The top bar's small figures are this; so are "the year ahead" on the House window and the Exchange, the
/// question End Year asks, the warning before ruin, and what the year in brief says the top bar foretold. Its lines add up to its figure
/// for every good (<see cref="Lines"/>). Amounts are in the books' units: hundreds of credits. Read only. Since 2026-12-05 it also counts
/// the house's standing orders on the Exchange (<see cref="Orders"/>, <see cref="StandingOrders"/>): a deficit of helium-3 an order buys
/// is a deficit no more, and the order's price is in the credits.
/// <para>One ledger (docs/MONEY.md, "One ledger", the Paradox player's P1): the credits are also kept to the single credit
/// (<see cref="Exact"/>), as the books are, so what the year then books is what was foretold to the credit; and each good is valued at
/// this year's price (<see cref="PriceOf"/>, <see cref="WorthOf"/>, <see cref="Whole"/>), the same price the ledger's goods, a venture's
/// earnings, the prospectus and the house's wealth are counted at.</para>
/// </summary>
public sealed class YearAhead
{
    /// <summary>One line of the year ahead for one good: what it is, its kind (a ledger line's kind; <see cref="OnceKind"/> for what goes
    /// out this year only, <see cref="KeepKind"/> for the household's costs that come back each year, <see cref="MusterKind"/> for the men
    /// the worlds cannot keep), and by how much. For credits, <see cref="Coin"/> is the single credits beside the hundreds of <see cref="By"/>.</summary>
    public sealed record Line(string What, string Kind, int By, int Coin = 0)
    {
        /// <summary>It goes out this year only: the share of a work, which ends when the work does.</summary>
        public bool Once => Kind == OnceKind;
        /// <summary>It goes out every year until it is changed: tutors, allowances, the household's keep (docs/PERSONA_PLAYTEST.md B3).</summary>
        public bool Yearly => Kind == KeepKind;
        /// <summary>A line of credits to the single credit: its hundreds and its single credits.</summary>
        public long Exact => (long)By * Money.PerUnit + Coin;
    }
    public const string OnceKind = "once", KeepKind = "keep", MusterKind = "muster", OrderKind = StandingOrders.Kind;

    /// <summary>The standing ledger, fleets and their fuel included: what the house clears each year while nothing changes.</summary>
    public Ledger Ledger { get; }
    /// <summary>What goes out beside the standing ledger (<see cref="HouseAccounts.Outgoings"/>): <see cref="Works"/> and <see cref="Keeps"/>.</summary>
    public IReadOnlyList<(string what, Resources cost)> Outgoings { get; }
    /// <summary>What goes out this year only: the shares of what is being built (<see cref="HouseAccounts.Works"/>).</summary>
    public IReadOnlyList<(string what, Resources cost)> Works { get; }
    /// <summary>What goes out each year from the household: tutors, allowances, the keep (<see cref="HouseAccounts.Keeps"/>).</summary>
    public IReadOnlyList<(string what, Resources cost)> Keeps { get; }
    /// <summary>What the steward means to draw on the head's purse toward what they begin, with the head's leave, each with the work it is
    /// for: foretold with the purse (<see cref="PurseBook.Ahead"/>; round 4, the dynast, I9: "the turn besides −4,000" from the purse).</summary>
    public IReadOnlyList<(string what, int draw)> PurseDraws { get; private set; } = Array.Empty<(string, int)>();
    /// <summary>What the house's standing orders on the Exchange will buy and sell at the turn of the year, and what they cost or fetch:
    /// each a line with the good and the credits (<see cref="StandingOrders.Ahead"/>).</summary>
    public IReadOnlyList<(string what, Resources delta)> Orders { get; }
    /// <summary>The year ahead for each good: the standing ledger less this year's outgoings, with the standing orders, manpower kept to
    /// what the worlds can muster. The top bar's small figures.</summary>
    public Resources Net { get; }
    /// <summary>Manpower the year would bring that the worlds cannot keep, or that stands down from more than they can (0 or more).</summary>
    public int Unmustered { get; }
    /// <summary>What the house's worlds can muster.</summary>
    public int Muster { get; }
    /// <summary>The year ahead's credits to the single credit: every line's hundreds and its single credits (a venture's tenth under a
    /// tariff, a fleet's keep under a law of the Reach, a standing order's lot). The top bar's figure for credits, and what the turn books.</summary>
    public long Exact { get; }
    /// <summary>What the standing ledger clears a year to the single credit, the loan's instalment and the fleets included.</summary>
    public long StandingExact => Ledger.Exact;
    private readonly Dictionary<string, double> _prices;
    private readonly Dictionary<string, long> _fetch = new();
    /// <summary>What a unit of a good in store would fetch the house, in single credits: the figure its worth counts the stores at (docs/WEALTH.md,
    /// "Wealth at what it would fetch"; the persona loop, round 2, L-06). The year's goods are valued at this year's price (<see cref="PriceOf"/>);
    /// what is held is counted in the house's worth at this.</summary>
    public long FetchOf(string resource) => _fetch.GetValueOrDefault(resource);

    private YearAhead(House house, HoldingCatalog holdings, World w, Ledger ledger, List<(string what, Resources cost)> works, List<(string what, Resources cost)> keeps, List<(string what, Resources delta)> orders)
    {
        Ledger = ledger; Works = works; Keeps = keeps; Outgoings = works.Concat(keeps).ToList(); Orders = orders;
        var outs = Outgoings;
        var net = new Resources();
        foreach (var r in Resource.All) net.Set(r, ledger.Net.Get(r) - outs.Sum(o => o.cost.Get(r)) + orders.Sum(o => o.delta.Get(r)));
        Muster = Economy.MusterCap(w, house.Id, holdings);
        int settled = Economy.MusterSettle(house.Treasury.Manpower, net.Manpower, Muster) - house.Treasury.Manpower;
        Unmustered = net.Manpower - settled; net.Manpower = settled;
        Net = net;
        Exact = (long)net.Credits * Money.PerUnit + ledger.Coin - outs.Sum(o => (long)o.cost.Coin) + orders.Sum(o => (long)o.delta.Coin);
        _prices = Resource.All.ToDictionary(r => r, r => Economy.WorthOf(w, r));
    }

    /// <summary>The year ahead of a house, or null in a game with no economy (the Academy, a hand-built test world).</summary>
    /// <remarks>With <paramref name="household"/>, what the steward means to begin is among what goes out this year only
    /// (<see cref="HouseholdSystem.StewardAhead"/>, the economic player's E-13), reckoned against the treasury as the works' shares and the
    /// standing orders leave it, as the turn does.</remarks>
    public static YearAhead? For(World w, HoldingCatalog holdings, Economy? economy, FleetSystem? fleets, House house, TradeRules? trade = null, HouseholdSystem? household = null)
    {
        if (economy == null) return null;
        var works = HouseAccounts.Works(w, holdings, house);
        var orders = trade != null ? StandingOrders.Ahead(w, trade, house.Id) : new List<(string, Resources)>(); var draws = new List<(string what, int draw)>();
        if (household != null && house.Id == w.Protagonist?.HouseId)
        {
            var before = new Resources();
            foreach (var (_, cost) in works) foreach (var r in Resource.All) before.Add(r, -cost.Get(r));
            foreach (var (_, delta) in orders) foreach (var r in Resource.All) before.Add(r, delta.Get(r));
            works.AddRange(household.StewardAhead(w, house, before, draws));
        }
        var ya = new YearAhead(house, holdings, w, economy.Compute(w, house.Id, fleets, ahead: true), works, HouseAccounts.Keeps(w, house, economy), orders) { PurseDraws = draws };
        foreach (var r in Resource.All) ya._fetch[r] = Wealth.FetchExact(w, house.Id, r, trade ?? economy.Trade, holdings);   // what the house's worth counts a unit at (L-06)
        return ya;
    }
    /// <summary>The year ahead of the player's house in a running game.</summary>
    public static YearAhead? For(TurnController tc, ContentDatabase content) =>
        tc.World.Protagonist is { } p && tc.World.House(p.HouseId) is { } house ? For(tc.World, content.Holdings, tc.Economy, tc.Fleets, house, content.Trade, tc.Household) : null;

    /// <summary>What the standing ledger clears a year of a good, the loan's instalment and the fleets included, before what goes out
    /// this year only.</summary>
    public int Standing(string resource) => Ledger.Net.Get(resource);
    /// <summary>What goes out this year only of a good (0 or more): the shares of the works.</summary>
    public int ThisYearOnly(string resource) => Works.Sum(o => o.cost.Get(resource));
    /// <summary>What the household takes of a good each year (0 or more): tutors, allowances, the keep.</summary>
    public int EachYear(string resource) => Keeps.Sum(o => o.cost.Get(resource));
    /// <summary>Everything that goes out beside the standing ledger (0 or more): <see cref="ThisYearOnly"/> and <see cref="EachYear"/>.</summary>
    public int GoesOut(string resource) => Outgoings.Sum(o => o.cost.Get(resource));
    /// <summary>What the standing orders add of a good (a purchase's good, a sale's credits) or take (a purchase's credits).</summary>
    public int ByOrders(string resource) => Orders.Sum(o => o.delta.Get(resource));
    /// <summary>What the standing orders add or take in credits to the single credit.</summary>
    public long ByOrdersExact => Orders.Sum(o => (long)o.delta.Credits * Money.PerUnit + o.delta.Coin);
    /// <summary>The loan's instalment this year (0 or more), one of the standing ledger's lines.</summary>
    public int Instalment => -Ledger.Lines.Where(l => l.Kind == "loan" && l.Source == "loan instalment").Sum(l => l.Delta.Credits);

    /// <summary>What a unit of a good is worth at this year's prices, in the books' hundreds (<see cref="Economy.WorthOf(World, string)"/>):
    /// the market's price where the market trades it, a fixed weight where it does not. Credits are 1.</summary>
    public double PriceOf(string resource) => _prices.GetValueOrDefault(resource);
    /// <summary>What a unit of a good is worth at this year's price, to the single credit, as the screens write it (<see cref="Economy.UnitExact"/>):
    /// a stock and a year are so many of it, so the figures multiply on the face of them (the Paradox player's round 3, bug 11: "a unit is
    /// worth 148 credits: the 6 held come to 890"; "helium 2 × 763 shown as 1,527").</summary>
    public long UnitOf(string resource) => resource == Resource.Credits ? Money.PerUnit : (long)Math.Round(PriceOf(resource) * Money.PerUnit, MidpointRounding.AwayFromZero);
    /// <summary>What the year ahead of a good comes to at this year's price, in single credits (credits: <see cref="Exact"/>): its count times
    /// the unit's price as shown.</summary>
    public long WorthOf(string resource) => resource == Resource.Credits ? Exact : Net.Get(resource) * UnitOf(resource);
    /// <summary>What a stock of a good comes to at this year's price, in single credits: its count times the unit's price as shown.</summary>
    public long WorthOfStock(string resource, int units) => units * UnitOf(resource);
    /// <summary>The year ahead with every good at this year's price, in single credits: the credits and what the goods come to. Prices
    /// move, and the treasury counts only the credits: this is what the year is worth, not what the treasury will hold.</summary>
    public long Whole => Resource.All.Sum(WorthOf);
    /// <summary>What the goods of the year ahead come to at this year's prices (everything but the credits), in single credits.</summary>
    public long GoodsWorth => Whole - Exact;

    /// <summary>Every line that moves a good in the year ahead, the largest first: the standing ledger's, what goes out this year only, and
    /// for manpower what the worlds cannot keep. They add up to <see cref="Net"/> for that good, and for credits to <see cref="Exact"/>.</summary>
    public IReadOnlyList<Line> Lines(string resource)
    {
        bool credits = resource == Resource.Credits; var list = new List<Line>();
        void Add(string what, string kind, Resources d, int sign) { int by = sign * d.Get(resource), coin = credits ? sign * d.Coin : 0; if (by != 0 || coin != 0) list.Add(new Line(what, kind, by, coin)); }
        foreach (var l in Ledger.Lines) Add(l.Source, l.Kind, l.Delta, 1);
        foreach (var (what, cost) in Works) Add(what, OnceKind, cost, -1);
        foreach (var (what, cost) in Keeps) Add(what, KeepKind, cost, -1);
        foreach (var (what, delta) in Orders) Add(what, OrderKind, delta, 1);
        if (resource == Resource.Manpower && Unmustered != 0) list.Add(new Line("more than your worlds can muster", MusterKind, -Unmustered));
        return list.OrderByDescending(l => Math.Abs(l.Exact)).ThenBy(l => l.What, StringComparer.Ordinal).ToList();
    }

    /// <summary>The lines of a good for a tooltip, at most <paramref name="most"/> of them: the largest each on its own, and the smallest
    /// together as one line with their sum (its count in <see cref="Line.What"/>), so a long ledger still adds up on a screen.</summary>
    public IReadOnlyList<Line> Shown(string resource, int most = 12)
    {
        var all = Lines(resource); if (all.Count <= most) return all;
        var kept = all.Take(most - 1).ToList(); var rest = all.Skip(most - 1).ToList();
        long sum = rest.Sum(l => l.Exact); int by = (int)(sum / Money.PerUnit);   // the hundreds and the single credits of the rest, kept apart as a line keeps them
        kept.Add(new Line(Praetoria.Core.Counted.Of(rest.Count, "smaller", "line"), "rest", resource == Resource.Credits ? by : rest.Sum(l => l.By), resource == Resource.Credits ? (int)(sum - (long)by * Money.PerUnit) : 0));
        return kept;
    }

    /// <summary>The year ahead's helium-3 beside what the fleets burn, split as the one fuel outlook says it (<see cref="FleetSystem.Outlook(int, int, FleetSystem.FuelFlow)"/>):
    /// what comes up (every line that adds it but a deal's and an order's), what the standing orders buy or sell, and the rest (a deal, a
    /// work). The fleets' fuel is left out; the outlook takes it from the bill.</summary>
    public FleetSystem.FuelFlow Helium3Flow()
    {
        int up = 0, orders = 0, other = 0;
        foreach (var l in Lines(Resource.Helium3))
        {
            if (l.Kind == OrderKind) orders += l.By;
            else if (l.Kind == FuelKind) continue;
            else if (l.By > 0 && l.Kind != HouseTradeSystem.LedgerKind) up += l.By;
            else other += l.By;
        }
        return new FleetSystem.FuelFlow(up, orders, other);
    }
    /// <summary>The kind of the standing ledger's line for the fleets' fuel.</summary>
    public const string FuelKind = "fuel";

    /// <summary>A line's figure as the screens write it: credits to the single credit, a good as its count, signed with the true minus.</summary>
    public static string Says(string resource, Line l) => resource == Resource.Credits ? Money.SignedExact(l.Exact) : Money.SignedOf(resource, l.By);
    /// <summary>The year ahead of a good as the screens write it: credits to the single credit, a good as its count.</summary>
    public string Says(string resource) => resource == Resource.Credits ? Money.SignedExact(Exact) : Money.SignedOf(resource, Net.Get(resource));
    /// <summary>For a good's tooltip: what a unit, the stock and the year ahead of it come to at this year's price (docs/MONEY.md, "One
    /// ledger": goods valued at the market beside their units). Empty for credits.</summary>
    public string WorthSays(string resource, int held)
    {
        if (resource == Resource.Credits || PriceOf(resource) <= 0) return "";
        long unit = WorthOfStock(resource, 1), stock = WorthOfStock(resource, held), year = WorthOf(resource);
        long fetch = FetchOf(resource);
        return $"\nAt this year's price a unit is worth {Money.Exact(unit)} credits: the {Money.Of(resource, held)} held come to {Money.Exact(stock)}"
            + (Net.Get(resource) != 0 ? $", and the year ahead's {Money.SignedOf(resource, Net.Get(resource))} to {Money.SignedExact(year)}." : ".")
            + (held != 0 && fetch != unit ? $" In the house's worth they count at what they would fetch, {Money.Exact(fetch)} a unit: {Money.Exact(held * fetch)}." : "");
    }
}
