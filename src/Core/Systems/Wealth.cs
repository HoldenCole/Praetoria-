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
    /// ledger"). Goods, men and clout in store count at what they would fetch the house (<see cref="FetchOf"/>; round 2, L-06), and the top
    /// bar's tooltip for a good says that figure beside the year's price the ledger values the year's goods at (<see cref="Presentation.YearAhead.FetchOf"/>).
    /// A part that is nought is left out.</summary>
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
        long goods = 0; foreach (var r in Resource.All) if (r != Resource.Credits) goods += (long)t.Get(r) * FetchExact(w, house.Id, r, economy?.Trade, holdings);   // at what each would fetch (L-06)
        Add(GoodsPart, goods);
        PartsRest(w, house, holdings, ventures, economy, AddH);
        return parts;
    }
    /// <summary>The treasury's part, and the goods', by name.</summary>
    public const string TreasuryPart = "credits in the treasury", GoodsPart = "goods, men and clout in store, at what they would fetch";

    /// <summary>What one unit of a good in a house's store would fetch the house, in the books' hundreds (docs/WEALTH.md, "Wealth at what it
    /// would fetch"; the persona loop, round 2, L-06: "Manpower at its hire-out price, goods at the price less the spread, embargoed goods at
    /// the factors' price, clout at what the market pays. Rank the houses on that"). A good the exchanges take: the price the merchants pay
    /// this house, its spread taken off and under an edict's ceiling; under the Senate's embargo, half of that, which is what the factors
    /// get for a house the exchanges are closed to. Men: what they are hired out for, the market's price less the brokers' cut and the glut (HireOut.UnitPrice). Clout: what
    /// the brokers give for a unit, half the rate where the house has no exchange of its own. Without the exchanges' rules, the market's
    /// price. Every house's worth, its rank and the Ledger's worth read this one figure.</summary>
    public static double FetchOf(World w, string houseId, string good, TradeRules? trade, HoldingCatalog? holdings)
    {
        if (good == Resource.Credits) return 1;
        if (good == Resource.Influence)
            return holdings?.Rates.FirstOrDefault(r => r.Give == Resource.Influence && r.Get == Resource.Credits) is { GiveAmount: > 0 } rate
                ? Commands.ExchangeCommand.Received(w, houseId, rate, holdings, 1) / (double)rate.GiveAmount : Economy.WorthOf(w, good);
        if (good == Resource.Manpower) return HireOut.UnitPrice(w, trade?.Market, 1);   // what the brokers pay a man now, glut and edict's ceiling and all: the figure "Hire out" gives (round 4, the politician: worth "263 a unit" beside a hire of 128)
        if (trade == null || trade.Market.Good(good) is not { } d || w.Market?.Good(good) == null) return Economy.WorthOf(w, good);
        double p = d.Sell ? MarketSystem.SellPrice(w, trade, houseId, good) : Economy.WorthOf(w, good);
        return SenateSystem.Embargoed(w, houseId) ? p / 2 : p;
    }
    /// <summary>The same to the single credit, rounded down, as a sale is paid: what every unit of the store is counted at.</summary>
    public static long FetchExact(World w, string houseId, string good, TradeRules? trade, HoldingCatalog? holdings) =>
        (long)Math.Floor(FetchOf(w, houseId, good, trade, holdings) * Money.PerUnit + 1e-6);
    /// <summary>The rule in words, for every wealth figure's tooltip.</summary>
    public const string FetchRule = "Every house's goods, men and clout in store are counted at what they would fetch it: goods at the merchants' price less its spread (half that under the Senate's embargo, through the factors), men at what they are hired out for, clout at what the brokers give. The houses are ranked on that.";
    /// <summary>What a house's stores are counted at, good by good, in words: for the worth's tooltip.</summary>
    public static string FetchSays(World w, House house, TradeRules? trade, HoldingCatalog? holdings)
    {
        var parts = new List<string>();
        foreach (var r in Resource.All)
        {
            int n = house.Treasury.Get(r); if (r == Resource.Credits || n == 0) continue;
            long each = FetchExact(w, house.Id, r, trade, holdings);
            string how = r == Resource.Manpower ? "hired out" : r == Resource.Influence ? "to the brokers" : SenateSystem.Embargoed(w, house.Id) ? "through the factors, under the embargo" : "sold, less the spread";
            parts.Add($"{n} {Resource.Label(r)} at {Money.Exact(each)} ({how})");
        }
        return parts.Count == 0 ? "" : "Stores at what they would fetch: " + string.Join("; ", parts) + ".";
    }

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
        // not one that is a person's own (docs/WEALTH.md, "A venture of one's own"): what it earns and fetches is theirs (round 4, the
        // newcomer, I14: the house's worth counted a venture settled on the head)
        Add("ventures, at what they are worth on the Exchange", w.BusinessesOf(house.Id).Where(b => b.CompanyId.Length == 0 && VentureSystem.HolderOf(w, b) == null).Sum(b => economy != null ? economy.VentureWorth(w, b) : ventures.Def(b.Kind)?.Value(b.Level) ?? 0));   // the one worth the card shows (K-05)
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
