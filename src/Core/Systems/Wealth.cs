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
    public static List<(string what, int worth)> Parts(World w, House house, HoldingCatalog holdings, BusinessCatalog ventures, Economy? economy = null)
    {
        var parts = new List<(string, int)>(); void Add(string what, int worth) { if (worth != 0) parts.Add((what, worth)); }
        var t = house.Treasury;
        Add("credits in the treasury", t.Credits);
        double goods = 0; foreach (var r in Resource.All) if (r != Resource.Credits) goods += t.Get(r) * Economy.WorthOf(w, r);
        Add("goods and clout in store, at this year's prices", (int)goods);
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
        return parts;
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
