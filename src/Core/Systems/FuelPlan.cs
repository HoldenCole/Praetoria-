using Praetoria.Core.State;
using Praetoria.Core.Data;

namespace Praetoria.Core.Systems;

/// <summary>
/// The fuel planner (docs/MILITARY.md, "Fuel"): what each fleet of a house burns a year, how long the tanks last, and what a move or a
/// war would burn. It reads the same rule the year bills by (<see cref="FleetSystem.FuelBillFor"/>): two hulls in port at a world of
/// its house are one share, a hull at rest within two lanes of one is one share, a hull under way or further off two, and the house burns
/// a unit of helium-3 for every <see cref="FleetRules.FuelHullsPerUnit"/> shares, rounded up, once it has two hulls or more. A fleet on the
/// Senate's war beyond is fuelled by the state; the helium-3 the depots laid in at peace is burned first in war (round 1, J-19).
/// </summary>
public static class FuelPlan
{
    /// <summary>One fleet's line: where it is, its hulls, and its shares now, at rest at home, and under way.</summary>
    public sealed record Row(string FleetId, string Name, int Hulls, string State, int Shares, int AtRest, int AtSea, bool Burns);

    /// <summary>The house's plan: the tanks, what comes up a year, the bill now, at rest and at war, and how long the tanks last each way.</summary>
    public sealed record Plan(int InTanks, int PerUnit, int Shares, int BillNow, int SharesAtRest, int BillAtRest, int SharesAtWar, int BillAtWar,
        int BroughtUp, FleetSystem.FuelOutlook Now, FleetSystem.FuelOutlook AtWar, IReadOnlyList<Row> Rows)
    {
        /// <summary>The helium-3 laid in at the house's depots, and what they hold at most (round 1, J-19).</summary>
        public int Depot { get; init; }
        public int DepotHolds { get; init; }
        /// <summary>"4 laid in at 2 depots, of 12 they hold: burned first in war." Empty without a depot.</summary>
        /// Without one, what a depot would do (round 2, I-12: "nothing on the fuel line says a depot exists").
        public string DepotSays => DepotHolds == 0 ? $"No helium depot built: one on a world of yours lays in helium-3 at peace, a unit a year up to {FleetSystem.DepotHolds}, from your own beyond a year's burning or bought while it is cheap, and your fleets burn it first in war."
            : $"{Depot} laid in at {(DepotHolds / FleetSystem.DepotHolds == 1 ? "the depot" : Counted.Of(DepotHolds / FleetSystem.DepotHolds, "depot"))}, of {DepotHolds} {(DepotHolds / FleetSystem.DepotHolds == 1 ? "it holds" : "they hold")}: laid in at peace from your own helium-3 beyond a year's burning, or bought while it is cheap, and burned first in war.";
        /// <summary>"16 shares a year, 12 to the unit, rounded up: 2 units."</summary>
        public string BillSays => Bill(Shares, BillNow, PerUnit, Rows.Where(r => r.Burns).Sum(r => r.Hulls));
        /// <summary>The war estimate in a line: every fleet under way or on campaign beyond two lanes of home.</summary>
        public string WarSays => BillAtWar == 0 ? "A war would burn nothing: a navy under two hulls runs on scraps."
            : $"At war, with every fleet under way or beyond two lanes of home: {SharesAtWar} shares, {BillAtWar} {(BillAtWar == 1 ? "unit" : "units")} a year. "
              + (AtWar.Years < 0 ? (BroughtUp >= BillAtWar ? $"What comes up a year ({BroughtUp}) covers it." : "") : $"The {InTanks} in the tanks" + (Depot > 0 ? $" and {Depot} in the depots" : "") + (BroughtUp > 0 ? $", with {BroughtUp} coming up a year," : "") + $" last {Lasts(AtWar.Years)} of it.");
    }

    /// <summary>What <paramref name="units"/> of helium-3 would cost the house to buy on the Exchange now, to the hundredth: the quote the
    /// Ledger's buy button charges, with the house's spread, the law of trade and the lot's own weight (the war player's round 3: "Military
    /// says helium costs 517 on the Exchange now; the Ledger's buy button wants 2,142 for 3"). Where the merchants cannot fill the lot,
    /// the count at the price of the next unit.</summary>
    public static long BuyExact(World w, TradeRules t, string houseId, int units)
    {
        if (units <= 0) return 0;
        var q = MarketSystem.QuoteBuy(w, t, houseId, Resource.Helium3, units);
        return q.Exact > 0 ? q.Exact : units * (long)Math.Ceiling(Math.Min(1e9, MarketSystem.BuyPrice(w, t, houseId, Resource.Helium3)) * Money.PerUnit - 1e-6);
    }
    /// <summary>The planner's price line: three units as the Ledger's button would charge them, the market's price and the base beside,
    /// and the year's bill at rest and at war as bought, each lot at its own weight.</summary>
    public static string PriceSays(World w, TradeRules t, string houseId, Plan plan)
    {
        var d = t.Market.Good(Resource.Helium3); long three = BuyExact(w, t, houseId, 3);
        string market = d == null ? "" : $" (the market's price is {Money.Show(MarketSystem.PriceOf(w, t.Market, Resource.Helium3))}, its base {Money.Show(d.Base)})";
        return $"Bought on the Exchange now, 3 units cost {Money.Exact(three)}, {Money.Exact(three / 3)} a unit with your house's spread{market}: "
            + $"a year at rest would cost {Money.Exact(BuyExact(w, t, houseId, plan.BillAtRest))}, a year at war {Money.Exact(BuyExact(w, t, houseId, plan.BillAtWar))}, if it were all bought, a larger lot dearer a unit as it moves the price.";
    }

    public static string Lasts(int years) => years <= 0 ? "less than a year" : years == 1 ? "a year" : Counted.Years(years);

    /// <summary>"16 shares, 12 to the unit, rounded up: 2 units a year"; under two hulls, nothing.</summary>
    public static string Bill(int shares, int bill, int perUnit, int hulls) =>
        hulls < 2 ? "Under two hulls a navy runs on scraps and burns nothing." :
        $"{shares} {(shares == 1 ? "share" : "shares")}, {perUnit} to the unit, rounded up: {bill} {(bill == 1 ? "unit" : "units")} a year.";

    /// <summary>The bill of a house whose fleets would have the shares given, by the same rule as <see cref="FleetSystem.FuelBillFor"/>.</summary>
    public static int BillOf(int shares, int hulls, int perUnit) => hulls < 2 ? 0 : (shares + perUnit - 1) / Math.Max(1, perUnit);

    /// <summary>What the house's fleets would burn: <paramref name="netAYear"/> is the house's helium-3 a year after the fleets have burned
    /// theirs (the top bar's figure), so what comes up is that plus the bill.</summary>
    public static Plan For(World w, FleetRules rules, string houseId, int netAYear) => For(w, rules, houseId, netAYear, null);
    /// <summary>The plan from the year ahead's helium-3 as <see cref="Presentation.AdvisorReports.Helium3Flow"/> splits it: what comes up,
    /// what the standing orders buy or sell, and the rest; the fleets' burn is the plan's own. The panel and the top bar then say one thing.</summary>
    public static Plan For(World w, FleetRules rules, string houseId, FleetSystem.FuelFlow flow) => For(w, rules, houseId, 0, flow);
    private static Plan For(World w, FleetRules rules, string houseId, int netAYear, FleetSystem.FuelFlow? given)
    {
        var house = w.House(houseId); int tanks = house?.Treasury.Helium3 ?? 0, per = Math.Max(1, rules.FuelHullsPerUnit);
        var rows = new List<Row>();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == houseId).OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            bool ration = FleetSystem.OnTheRation(w, f), burns = FleetSystem.Burns(f) && !World.Outsider(houseId) && !ration;
            int weight = FleetSystem.FuelWeight(w, f);
            string state = f.Company.Length > 0 ? "a free company: it fuels itself" : f.Office ? "an office fleet: the state's bunkers fuel it" : f.LaidUp ? "laid up: it burns nothing"
                : ration ? "on the Senate's war beyond: the state's bunkers fuel it" : f.IsAway ? "abroad" : f.Moving ? "under way" : FleetSystem.InPort(w, f) ? "in port: two hulls a share" : weight == FleetSystem.FuelAtRest ? "at rest near home" : "lying beyond two lanes of home";
            rows.Add(new Row(f.Id, f.Name, f.Strength, state, burns ? FleetSystem.Shares(w, f) : 0, burns ? (f.Strength + 1) / 2 : 0, burns ? f.Strength * FleetSystem.FuelAtSea : 0, burns));
        }
        int hulls = rows.Where(r => r.Burns).Sum(r => r.Hulls);
        int shares = rows.Sum(r => r.Shares), atRest = rows.Sum(r => r.AtRest), atSea = rows.Sum(r => r.AtSea);
        int now = BillOf(shares, hulls, per), rest = BillOf(atRest, hulls, per), war = BillOf(atSea, hulls, per);
        var flow = given ?? FleetSystem.FuelFlow.FromNet(now, netAYear); int depot = FleetSystem.DepotStock(w, houseId);
        // in war the depots' helium-3 is burned first (round 1, J-19)
        return new Plan(tanks, per, shares, now, atRest, rest, atSea, war, flow.BroughtUp, FleetSystem.Outlook(tanks, now, flow), FleetSystem.Outlook(tanks + depot, war, flow), rows)
            { Depot = depot, DepotHolds = FleetSystem.Depots(w, houseId) * FleetSystem.DepotHolds };
    }

    /// <summary>What sending a fleet on a voyage of <paramref name="years"/> would burn, against the house lying as it does now: its hulls
    /// count two shares while under way, and whatever they count where it comes to rest after.</summary>
    public sealed record Voyage(int Years, int BillNow, int BillUnderWay, int BillAfter, int Extra, string Says);

    public static Voyage VoyageOf(World w, FleetRules rules, Fleet f, string destinationId, int years) => VoyageOf(w, rules, f, destinationId, years, null);

    /// <summary>The same, at the pace (docs/MILITARY.md, "Several jumps a year"): under way a hull is a share and a share more for each jump
    /// it makes in the year, so <paramref name="jumpsByYear"/> gives the jumps of each year of the voyage; null counts two shares a year.</summary>
    public static Voyage VoyageOf(World w, FleetRules rules, Fleet f, string destinationId, int years, IReadOnlyList<int>? jumpsByYear)
    {
        if (jumpsByYear is { Count: > 0 }) return Paced(w, rules, f, destinationId, jumpsByYear);
        int per = Math.Max(1, rules.FuelHullsPerUnit);
        var burning = Burning(w, f.OwnerId);
        int hulls = burning.Sum(x => x.Strength), shares = burning.Sum(x => FleetSystem.Shares(w, x));
        bool ration = Ration(w, f, destinationId), counts = FleetSystem.Burns(f) && !World.Outsider(f.OwnerId) && !ration;
        int mine = counts ? FleetSystem.Shares(w, f) : 0;
        int sea = counts ? f.Strength * FleetSystem.FuelAtSea : 0, after = counts ? FleetSystem.SharesAt(w, f.OwnerId, destinationId, f.Strength) : 0;
        int billNow = BillOf(shares, hulls, per), billSea = BillOf(shares - mine + sea, hulls, per), billAfter = BillOf(shares - mine + after, hulls, per);
        int extra = Math.Max(0, years) * (billSea - billNow);
        string says = !counts ? Free(f, ration)
            : billSea == billNow
              ? (sea == mine ? $"Its {Counted.Hulls(f.Strength)} {(f.Strength == 1 ? "counts" : "count")} {sea} shares under way as {(f.Strength == 1 ? "it does" : "they do")} where it lies: the house burns {billNow} a year, no more."
                  : $"Under way its {Counted.Hulls(f.Strength)} {Counted.Are(f.Strength)} {sea} shares, not {mine}, and the house still burns {billNow} a year: the voyage costs no more fuel.")
            : $"Under way its {Counted.Hulls(f.Strength)} {Counted.Are(f.Strength)} {sea} shares, not {mine}: the house burns {billSea} a year instead of {billNow}"
              + (years > 0 ? $" for {Counted.Years(years)}, {extra} more in all" : "") + "."
              + (billAfter != billNow ? $" Where it comes to rest the house burns {billAfter} a year." : "");
        return new Voyage(years, billNow, billSea, billAfter, extra, says);
    }

    private static Voyage Paced(World w, FleetRules rules, Fleet f, string destinationId, IReadOnlyList<int> jumpsByYear)
    {
        int per = Math.Max(1, rules.FuelHullsPerUnit), years = jumpsByYear.Count;
        var burning = Burning(w, f.OwnerId);
        int hulls = burning.Sum(x => x.Strength), shares = burning.Sum(x => FleetSystem.Shares(w, x));
        bool ration = Ration(w, f, destinationId), counts = FleetSystem.Burns(f) && !World.Outsider(f.OwnerId) && !ration;
        int mine = counts ? FleetSystem.Shares(w, f) : 0, after = counts ? FleetSystem.SharesAt(w, f.OwnerId, destinationId, f.Strength) : 0;
        int billNow = BillOf(shares, hulls, per), billAfter = BillOf(shares - mine + after, hulls, per);
        int Sea(int jumps) => counts ? f.Strength * (FleetSystem.FuelAtRest + Math.Max(1, jumps)) : 0;
        var bills = jumpsByYear.Select(j => BillOf(shares - mine + Sea(j), hulls, per)).ToList();
        int extra = bills.Sum(b => b - billNow), most = bills.Max(), jumpsAll = jumpsByYear.Sum();
        string says = !counts ? Free(f, ration)
            : extra <= 0 ? $"Under way its {Counted.Hulls(f.Strength)} count a share each and one more for each jump of the year, and the house still burns {billNow} a year: the voyage costs no more fuel."
            : $"Under way its {Counted.Hulls(f.Strength)} count a share each and one more for each jump of the year ({Counted.Jumps(jumpsAll)} in {Counted.Years(years)}): the house burns "
              + (bills.Distinct().Count() == 1 ? $"{most} a year instead of {billNow}" : $"up to {most} a year instead of {billNow}") + $", {extra} more in all."
              + (billAfter != billNow ? $" Where it comes to rest the house burns {billAfter} a year." : "");
        return new Voyage(years, billNow, most, billAfter, extra, says);
    }

    /// <summary>The fleets of a house that burn its helium-3 this year, by the rule the year bills by.</summary>
    private static List<Fleet> Burning(World w, string houseId) => w.Fleets.Values.Where(x => x.OwnerId == houseId && FleetSystem.Burns(x) && !FleetSystem.OnTheRation(w, x)).ToList();
    /// <summary>A voyage on the Senate's ration: the fleet is on it now, or sails for a system beyond the Reach while the Reach's war stands.</summary>
    private static bool Ration(World w, Fleet f, string destinationId) => FleetSystem.OnTheRation(w, f) || (FleetSystem.Burns(f) && FleetSystem.RationAt(w, f.OwnerId, destinationId));
    private static string Free(Fleet f, bool ration) => f.Company.Length > 0 ? "A free company fuels itself: the voyage costs your tanks nothing."
        : ration ? "Sent on the Reach's own war beyond, the fleet is fuelled from the state's bunkers: the voyage costs your tanks nothing." : "The voyage costs your tanks nothing.";
}
