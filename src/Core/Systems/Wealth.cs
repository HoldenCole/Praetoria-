using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// House wealth (GDD §17): one number for what a house is worth — banked resources at exchange weights, land by kind,
/// prosperity and what is built on it, ventures at their book value, less debt. Ranked across the Reach each turn so
/// "the richest house" is a fact content, AI and the court can read. RNG-free.
/// </summary>
public static class Wealth
{
    public const int PlanetValue = 30, StationValue = 12, ClaimValue = 8;

    /// <summary>What a house is worth: the sum of <see cref="Parts"/>.</summary>
    public static int Of(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy = null) =>
        Parts(w, house, holdings, ventures, economy).Sum(p => p.worth);

    /// <summary>What a house is worth, part by part, in the books' hundreds; the parts add up to <see cref="Of"/> (docs/MONEY.md, "One
    /// ledger"). Goods in store count at this year's prices (<see cref="Economy.WorthOf(World, string)"/>), the price the ledger's goods,
    /// a venture's earnings and the top bar's tooltips count them at (influence at four, as nothing trades it): before 2026-12-05 a hoard
    /// counted at two-thirds of it, and the stores and the house's worth gave two prices for one unit. A part that is nought is left out.</summary>
    /// <remarks>Since the round of the persona loop's E-08 each part is the exact part (<see cref="PartsExact"/>) to the nearest hundred, one
    /// rounding rule for every part ("goods worth 2,593 shown as 2,500" was a part cut down where the stores line kept it whole).</remarks>
    public static List<(string what, int worth)> Parts(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy = null) =>
        PartsExact(w, house, holdings, ventures, economy).Select(p => (p.what, (int)Math.Round(p.credits / (double)Money.PerUnit, MidpointRounding.AwayFromZero)))
            .Where(p => p.Item2 != 0).ToList();

    /// <summary>What a house is worth to the single credit: the sum of <see cref="PartsExact"/>. The player's own house is shown at this
    /// figure on every screen (the economic and political players' E-08: "18,100 Wealth" in the header while the page said "worth now 17,100").</summary>
    public static long Exact(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy = null) =>
        PartsExact(w, house, holdings, ventures, economy).Sum(p => p.credits);

    /// <summary>A house's rank among the houses with its own worth taken as it stands now (<see cref="Exact"/>) and the others' as the year
    /// opened (<see cref="House.Wealth"/>, the last reckoning): the rank beside the figure the player is shown.</summary>
    public static int RankNow(World w, string houseId, long exactNow) =>
        1 + TheHouses.Of(w).Count(h => h.Id != houseId && (long)h.Wealth * Money.PerUnit > exactNow);

    /// <summary>What a house is worth, part by part, to the single credit: the treasury as the top bar holds it, each good in store at this
    /// year's price (to the credit, good by good, as the ledger's stores are valued), and the rest at their worth in the books' hundreds.
    /// The parts add up to <see cref="Exact"/>; each to the nearest hundred is a part of <see cref="Parts"/>.</summary>
    public static List<(string what, long credits)> PartsExact(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy = null)
    {
        var parts = new List<(string, long)>(); void Add(string what, long worth) { if (worth != 0) parts.Add((what, worth)); }
        void AddH(string what, int hundreds) => Add(what, (long)hundreds * Money.PerUnit);
        var t = house.Treasury;
        Add(TreasuryPart, t.Total);
        long goods = 0; foreach (var r in Resource.All) if (r != Resource.Credits) goods += (long)Math.Round(t.Get(r) * Economy.WorthOf(w, r) * Money.PerUnit);
        Add(GoodsPart, goods);
        PartsRest(w, house, holdings, ventures, economy, AddH);
        return parts;
    }
    /// <summary>The treasury's part, and the goods', by name.</summary>
    public const string TreasuryPart = "credits in the treasury", GoodsPart = "goods and clout in store, at the market's price (a sale fetches the price less its spread)";

    private static void PartsRest(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy, Action<string, int> Add)
    {
        int land = 0, built = 0;
        foreach (var h in w.HoldingsOf(house.Id))
        {
            land += h.IsPlanet ? PlanetValue + h.Prosperity / 5 : h.IsClaim ? ClaimValue : StationValue;
            foreach (var b in h.Buildings) { var d = holdings.Building(b); if (d != null) built += d.Cost.Credits + d.Cost.Materials; }
        }
        Add("worlds, stations and claims", land); Add("what is built on them, at what it cost", built);
        // ventures at what they would fetch (six years' earnings, half their book at least); one inside a company counts through its shares
        Add("ventures, at what they are worth on the Exchange", w.BusinessesOf(house.Id).Where(b => b.CompanyId.Length == 0).Sum(b => economy != null ? economy.VentureWorth(w, b) : ventures.Def(b.Kind)?.Value(b.Level) ?? 0));   // the one worth the card shows (K-05)
        Add("works half built, at half what is sunk in them", w.ProjectsOf(house.Id).Where(p => p.CompanyId.Length == 0).Sum(p => (int)(Economy.WorthOf(w, p.Paid) / 2)));
        Add("shares and bonds", PaperOf(w, house.Id));
        // what one house has lent another (docs/WEALTH.md, "Dealings between houses"): the lender's to come, the borrower's to pay
        Add("lent to other houses", w.HouseLoans.Where(l => l.LenderId == house.Id).Sum(l => (int)((DealingsSystem.OwedExact(l) + Money.PerUnit / 2) / Money.PerUnit)));   // to the nearest hundred, odd coin and all
        Add("owed to other houses", -w.HouseLoans.Where(l => l.BorrowerId == house.Id && l.LenderId != house.Id).Sum(l => (int)((DealingsSystem.OwedExact(l) + Money.PerUnit / 2) / Money.PerUnit)));
        Add("the loan", -house.Debt);
    }

    /// <summary>Another house's worth as the player may know it (the persona loop's E-09: "the Wealth column is blank", "four diamonds rather
    /// than a number"): to the hundred as the year opened while the house has a spymaster at work, else about it, to two figures. Null for a
    /// nation beyond the Reach, which is not ranked. The player's own house is shown exact (<see cref="Exact"/>), not by this.</summary>
    public static (int value, bool exact)? Known(World w, House viewer, House other)
    {
        if (w.Foreign(other.Id)) return null;
        if (viewer.Duty(HouseholdSystem.Spymaster) != null) return (other.Wealth, true);
        int v = other.Wealth, mag = 1; while (Math.Abs(v) / mag >= 100) mag *= 10;
        return ((int)Math.Round(v / (double)mag, MidpointRounding.AwayFromZero) * mag, false);
    }

    /// <summary>What a house's paper is worth: its shares at the Exchange's price and its bonds at face (docs/ECONOMY_MARKET.md stage C).</summary>
    public static int PaperOf(World w, string houseId) => CompanySystem.PaperOf(w, houseId) + w.Bonds.Where(b => b.HolderId == houseId).Sum(b => b.Face);

    /// <summary>Every house by wealth, richest first; ties by id. The houses are <see cref="TheHouses"/>, as every screen counts them.</summary>
    public static IReadOnlyList<(House house, int wealth)> Ranked(World w) =>
        TheHouses.Of(w).Select(h => (house: h, wealth: h.Wealth)).OrderByDescending(x => x.wealth).ThenBy(x => x.house.Id, StringComparer.Ordinal).ToList();

    public static int RankOf(World w, string houseId) { var r = Ranked(w); for (int i = 0; i < r.Count; i++) if (r[i].house.Id == houseId) return i + 1; return r.Count; }

    public static readonly string[] Tiers = { "destitute", "poor", "comfortable", "rich", "opulent" };
    public static string Tier(int wealth) => wealth < 0 ? "destitute" : wealth < 40 ? "poor" : wealth < 100 ? "comfortable" : wealth < 200 ? "rich" : "opulent";
    public static int TierIndex(string tier) => Math.Max(0, Array.IndexOf(Tiers, tier));

    /// <summary>A house's tier among its peers (GDD §17 "gated behind wealth"): destitute below zero, else by rank — the top sixth opulent,
    /// the next quarter rich, the middle comfortable, the bottom quarter poor. Relative, so a rich age does not make every house opulent.</summary>
    public static string TierFor(World w, string houseId)
    {
        var house = w.House(houseId); if (house == null) return "poor";
        if (house.Wealth < 0) return "destitute";
        var ranked = Ranked(w); int n = Math.Max(1, ranked.Count); int rank = RankOf(w, houseId);
        double p = (rank - 1) / (double)n;
        return p < 0.16 ? "opulent" : p < 0.40 ? "rich" : p < 0.75 ? "comfortable" : "poor";
    }
}
