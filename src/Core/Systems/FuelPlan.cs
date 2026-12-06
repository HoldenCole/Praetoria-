using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// The fuel planner (docs/MILITARY.md, "Fuel"): what each fleet of a house burns a year, how long the tanks last, and what a move or a
/// war would burn. It reads the same rule the year bills by (<see cref="FleetSystem.FuelBillFor"/>): a hull at rest within two lanes of
/// a world of its house is one share, a hull under way or further off two, and the house burns a unit of helium-3 for every
/// <see cref="FleetRules.FuelHullsPerUnit"/> shares, rounded up, once it has two hulls or more. Every figure here is that sum.
/// </summary>
public static class FuelPlan
{
    /// <summary>One fleet's line: where it is, its hulls, and its shares now, at rest at home, and under way.</summary>
    public sealed record Row(string FleetId, string Name, int Hulls, string State, int Shares, int AtRest, int AtSea, bool Burns);

    /// <summary>The house's plan: the tanks, what comes up a year, the bill now, at rest and at war, and how long the tanks last each way.</summary>
    public sealed record Plan(int InTanks, int PerUnit, int Shares, int BillNow, int SharesAtRest, int BillAtRest, int SharesAtWar, int BillAtWar,
        int BroughtUp, FleetSystem.FuelOutlook Now, FleetSystem.FuelOutlook AtWar, IReadOnlyList<Row> Rows)
    {
        /// <summary>"16 shares a year, 12 to the unit, rounded up: 2 units."</summary>
        public string BillSays => Bill(Shares, BillNow, PerUnit, Rows.Where(r => r.Burns).Sum(r => r.Hulls));
        /// <summary>The war estimate in a line: every fleet under way or on campaign beyond two lanes of home.</summary>
        public string WarSays => BillAtWar == 0 ? "A war would burn nothing: a navy under two hulls runs on scraps."
            : $"At war, with every fleet under way or beyond two lanes of home: {SharesAtWar} shares, {BillAtWar} {(BillAtWar == 1 ? "unit" : "units")} a year. "
              + (AtWar.Years < 0 ? (BroughtUp >= BillAtWar ? $"What comes up a year ({BroughtUp}) covers it." : "") : $"The {InTanks} in the tanks" + (BroughtUp > 0 ? $", with {BroughtUp} coming up a year," : "") + $" last {Lasts(AtWar.Years)} of it.");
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
            bool burns = FleetSystem.Burns(f) && !World.Outsider(houseId);
            int weight = FleetSystem.FuelWeight(w, f);
            string state = f.Company.Length > 0 ? "a free company: it fuels itself" : f.Office ? "an office fleet: the state's bunkers fuel it" : f.LaidUp ? "laid up: it burns nothing"
                : f.IsAway ? "abroad" : f.Moving ? "under way" : weight == FleetSystem.FuelAtRest ? "at rest near home" : "lying beyond two lanes of home";
            rows.Add(new Row(f.Id, f.Name, f.Strength, state, burns ? f.Strength * weight : 0, burns ? f.Strength * FleetSystem.FuelAtRest : 0, burns ? f.Strength * FleetSystem.FuelAtSea : 0, burns));
        }
        int hulls = rows.Where(r => r.Burns).Sum(r => r.Hulls);
        int shares = rows.Sum(r => r.Shares), atRest = rows.Sum(r => r.AtRest), atSea = rows.Sum(r => r.AtSea);
        int now = BillOf(shares, hulls, per), rest = BillOf(atRest, hulls, per), war = BillOf(atSea, hulls, per);
        var flow = given ?? FleetSystem.FuelFlow.FromNet(now, netAYear);
        return new Plan(tanks, per, shares, now, atRest, rest, atSea, war, flow.BroughtUp, FleetSystem.Outlook(tanks, now, flow), FleetSystem.Outlook(tanks, war, flow), rows);
    }

    /// <summary>What sending a fleet on a voyage of <paramref name="years"/> would burn, against the house lying as it does now: its hulls
    /// count two shares while under way, and whatever they count where it comes to rest after.</summary>
    public sealed record Voyage(int Years, int BillNow, int BillUnderWay, int BillAfter, int Extra, string Says);

    public static Voyage VoyageOf(World w, FleetRules rules, Fleet f, string destinationId, int years)
    {
        int per = Math.Max(1, rules.FuelHullsPerUnit);
        var burning = w.Fleets.Values.Where(x => x.OwnerId == f.OwnerId && FleetSystem.Burns(x)).ToList();
        int hulls = burning.Sum(x => x.Strength), shares = burning.Sum(x => x.Strength * FleetSystem.FuelWeight(w, x));
        bool counts = FleetSystem.Burns(f) && !World.Outsider(f.OwnerId);
        int mine = counts ? f.Strength * FleetSystem.FuelWeight(w, f) : 0;
        int sea = counts ? f.Strength * FleetSystem.FuelAtSea : 0, after = counts ? f.Strength * FleetSystem.FuelWeightAt(w, f.OwnerId, destinationId, false) : 0;
        int billNow = BillOf(shares, hulls, per), billSea = BillOf(shares - mine + sea, hulls, per), billAfter = BillOf(shares - mine + after, hulls, per);
        int extra = Math.Max(0, years) * (billSea - billNow);
        string says = !counts ? (f.Company.Length > 0 ? "A free company fuels itself: the voyage costs your tanks nothing." : "The voyage costs your tanks nothing.")
            : billSea == billNow
              ? (sea == mine ? $"Its {Counted.Hulls(f.Strength)} {(f.Strength == 1 ? "counts" : "count")} {sea} shares under way as {(f.Strength == 1 ? "it does" : "they do")} where it lies: the house burns {billNow} a year, no more."
                  : $"Under way its {Counted.Hulls(f.Strength)} {Counted.Are(f.Strength)} {sea} shares, not {mine}, and the house still burns {billNow} a year: the voyage costs no more fuel.")
            : $"Under way its {Counted.Hulls(f.Strength)} {Counted.Are(f.Strength)} {sea} shares, not {mine}: the house burns {billSea} a year instead of {billNow}"
              + (years > 0 ? $" for {Counted.Years(years)}, {extra} more in all" : "") + "."
              + (billAfter != billNow ? $" Where it comes to rest the house burns {billAfter} a year." : "");
        return new Voyage(years, billNow, billSea, billAfter, extra, says);
    }
}
