using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

public sealed record ShareQuote(int Credits, int Levy, double UnitPrice, string? Refusal)
{
    /// <summary>What the order comes to, to the single credit, the levy with it: what a purchase takes from the treasury, or what a sale
    /// puts in it (docs/PERSONA_PLAYTEST.md, round 1, K-10: "buy tooltip '151 a share', paid 800 for 5"). <see cref="Credits"/> is the
    /// same in the books' hundreds, rounded against the house, for the stewards' sums.</summary>
    public long Exact { get; init; }
    /// <summary>A share's price in the order, to the single credit, before the levy: every share of the lot at it, so the lot is it
    /// times the count.</summary>
    public int Unit { get; init; }
    /// <summary>The Exchange levy on the order, to the single credit.</summary>
    public long LevyExact { get; init; }
}

/// <summary>
/// The Exchange (docs/ECONOMY_MARKET.md stages C and D). A company is one or more ventures under a name, with shares, cash and a
/// dividend policy. Its ventures pay the company; the company pays its holders by their shares, a year in arrears, through the ledger.
/// A share's price is read each year from real things, with no scripted events:
/// <list type="bullet">
/// <item>FUNDAMENTALS: what the company earns at this year's goods prices, times a multiple, plus its cash, a share;</item>
/// <item>the SECTOR'S OUTLOOK: war lifts arms and extraction and frightens trade, shipping and the banks; lawless lanes hurt whatever
/// travels; scarce goods lift whoever digs them;</item>
/// <item>CONFIDENCE in the Reach: down with wars at home and abroad, the great crisis and houses in debt, up with years of peace;</item>
/// <item>FLOW: this year's net buying or selling, which fades.</item>
/// </list>
/// Whoever holds more than half directs the company, whoever founded it. RNG-free: a small hash wobble keeps twins apart.
/// </summary>
public sealed partial class CompanySystem
{
    public const string CrashFlag = "market_crash", BoomFlag = "market_boom", DividendCutFlag = "dividend_cut", StakeFlag = "stake_in_mine", FailedFlag = "company_failed",
        TakenFromMeFlag = "takeover_of_mine", TakenByMeFlag = "company_taken", FloatedFlag = "company_floated", GoldenFlag = "golden_share_used", ListedCounter = "companies_listed",
        SharesTradedCounter = "shares_traded", TakeoversCounter = "takeovers";
    private static readonly string[] TickFlags = { CrashFlag, BoomFlag, DividendCutFlag, StakeFlag, FailedFlag, BondsRepaidFlag, BondDefaultFlag, BondsOfferedFlag, "company_broken_up" };
    private static readonly string[] DeedFlags = { TakenFromMeFlag, TakenByMeFlag, FloatedFlag, GoldenFlag, SteadiedFlag, MonopolyFlag, SeizedFlag, SeizedMineFlag };

    private readonly Economy _economy; private readonly BusinessCatalog _ventures; private readonly ExchangeCatalog _exchange; private readonly TradeRules _trade;
    public CompanySystem(Economy economy, BusinessCatalog ventures, ExchangeCatalog exchange, TradeRules trade) { _economy = economy; _ventures = ventures; _exchange = exchange; _trade = trade; }
    public ExchangeCatalog Catalog => _exchange;
    public ExchangeRules Rules => _exchange.Rules;
    public BusinessCatalog Ventures => _ventures;
    public bool Open => !_exchange.IsEmpty;
    /// <summary>The nations beyond the Reach, for naming a war in the cause line.</summary>
    public NationCatalog? Nations { get; init; }
    public OfficeCatalog? Offices { get; set; }
    public const string TreasurerOffice = "treasurer", SteadiedFlag = "market_steadied", BondsRepaidFlag = "bonds_repaid", BondDefaultFlag = "bond_default", BondsOfferedFlag = "bonds_offered", MonopolyFlag = "monopoly_granted", SeizedFlag = "shares_seized", SeizedMineFlag = "shares_seized_mine", BondsSoldCounter = "bonds_sold";
    public const int SteadyTerm = 10, SeizeEvery = 5;

    private static MarketState Market(World w) => w.Market ??= new MarketState();
    private static uint Hash(string key) { uint h = 2166136261; foreach (var ch in key) h = (h ^ ch) * 16777619; return h; }
    /// <summary>A flag a deed raises lasts through the next year's events, then is swept.</summary>
    private static void Sour(World w, string fromId, string toId, int delta) => RegardBook.Move(w, fromId, toId, delta, RegardBook.Exchange);
    private static void Mark(World w, string flag) { w.WorldFlags.Add(flag); w.WorldCounters["mark:" + flag] = w.Turn; }

    // ---------------------------------------------------------------- reading a company

    public static IEnumerable<Business> VenturesOf(World w, Company co) => w.Businesses.Values.Where(b => b.CompanyId == co.Id).OrderBy(b => b.Id, StringComparer.Ordinal);

    /// <summary>What the company earns in a year at this year's prices: its ventures' net, or a chartered company's income as the world moves it.</summary>
    public int Earnings(World w, Company co)
    {
        if (co.Chartered)
        {
            var def = _exchange.Charter(co.CharterId); double f = 1;
            if (def is { Good.Length: > 0 } && _trade.Market.Good(def.Good) is { } g && w.Market?.Good(g.Id) is { } gs) f = Math.Clamp(gs.Price / g.Base, 0.5, 2);
            return (int)Math.Round(co.CharterIncome * f * Outlook(w, co.Sector));
        }
        return VenturesOf(w, co).Sum(b => _economy.VentureEarnings(w, b));
    }

    /// <summary>Book value: its ventures at cost, its cash, half of what is sunk in its building sites; a chartered company, four years' income.</summary>
    public int Book(World w, Company co)
    {
        int v = co.Chartered ? co.CharterIncome * 4 : VenturesOf(w, co).Sum(b => _ventures.Def(b.Kind)?.Value(b.Level) ?? 0);
        v += Math.Max(0, co.Cash);
        foreach (var p in w.Projects.Where(p => p.CompanyId == co.Id)) v += (int)(Economy.WorthOf(w, p.Paid) / 2);
        return v;
    }

    private static int WarsOf(World w) => Math.Min(4, w.Wars.Count + (NationSystem.AtWar(w) != null ? 1 : 0));
    private static double Lawless(World w) => w.Regions.Count == 0 ? 0.2 : w.Regions.Values.Average(r => r.Lawlessness) / 100.0;
    private double Scarcity(World w)
    {
        if (_trade.Market.IsEmpty || w.Market == null) return 0;
        var xs = _trade.Market.Goods.Where(g => g.Sell && w.Market.Good(g.Id) != null).Select(g => Math.Clamp(w.Market.Good(g.Id)!.Price / g.Base - 1, -0.5, 1)).ToList();
        return xs.Count == 0 ? 0 : xs.Average();
    }

    /// <summary>How a sector looks at the state of the Reach this year, about 0.6..1.5.</summary>
    public double Outlook(World w, string sector)
    {
        var s = _exchange.Sector(sector); if (s == null) return 1;
        double o = 1 + s.WarPct * WarsOf(w) / 100.0 + s.LawlessPct * (Lawless(w) - 0.2) / 100.0 * 5 + s.ScarcityPct * Scarcity(w) / 100.0;
        return Math.Clamp(o, 0.6, 1.5);
    }

    /// <summary>What confidence in the Reach is heading toward, and why.</summary>
    public (double target, List<string> why) ConfidenceTarget(World w)
    {
        var r = Rules; var why = new List<string>(); double c = 1; var m = Market(w);
        int wars = Math.Min(4, w.Wars.Count); if (wars > 0) { c += r.WarHomePct * wars / 100.0; why.Add(wars == 1 ? "a war between houses" : $"{wars} wars between houses"); }
        if (NationSystem.AtWar(w) is { } n) { c += r.WarAbroadPct / 100.0; why.Add($"the war with {Nations?.Def(n.Id)?.Name ?? "a nation beyond the Reach"}"); }
        int stage = w.Counter(GreatCrisisSystem.StageCounter) + 1;
        if (w.WorldCounters.ContainsKey(GreatCrisisSystem.StageCounter) && stage > 0 && !w.WorldFlags.Contains(GreatCrisisSystem.ResolvedFlag)) { c += r.CrisisPct * Math.Min(4, stage) / 100.0; why.Add("the crisis of the age"); }
        var houses = w.Houses.Values.Where(h => !World.Outsider(h.Id)).ToList();
        double debt = houses.Count == 0 ? 0 : houses.Count(h => h.Debt > 0 || h.Treasury.Credits < 0) / (double)houses.Count;
        if (debt > 0.2) { c += r.DebtPct * debt / 100.0; why.Add("houses in debt"); }
        if (m.PeaceYears > 0) { c += Math.Min(r.PeaceCapPct, r.PeacePct * m.PeaceYears) / 100.0; if (m.PeaceYears >= 3) why.Add($"{m.PeaceYears} years of peace"); }
        if (RushSystem.Shaken(w) is > 0 and var shaken) { c -= shaken; why.Add("a rush that broke"); }
        if (m.SteadiedTurn >= 0 && w.Turn - m.SteadiedTurn <= 1) { c += r.SteadyPct / 100.0; why.Add("the Treasurer's hand under the market"); }
        return (Math.Clamp(c, r.ConfidenceFloorPct / 100.0, r.ConfidenceCapPct / 100.0), why);
    }

    /// <summary>What a share ought to fetch on this year's facts, before flow.</summary>
    public double Fundamental(World w, Company co) => Math.Max(0.05, Math.Max(Book(w, co) * Rules.BookFloorPct / 100.0, EarnedWorth(w, co)) / Math.Max(1, co.Shares));
    /// <summary>What its earnings, its cash and its works under way make it worth, before the floor of its book.</summary>
    private double EarnedWorth(World w, Company co)
    {
        var r = Rules; double conf = Market(w).Confidence;
        double worth = Math.Max(0, Earnings(w, co)) * r.Multiple * (co.Chartered ? 1 : Outlook(w, co.Sector)) * conf + Math.Max(0, co.Cash);
        foreach (var p in w.Projects.Where(p => p.CompanyId == co.Id)) worth += Economy.WorthOf(w, p.Paid) / 2;
        return worth;
    }
    /// <summary>Whether a share stands on the floor of the company's book: it earns too little for its earnings and cash to be worth more
    /// than that, so its price holds whatever it earns (round 4, the politician, D5: "11 every year, whatever it earns").</summary>
    public bool AtBook(World w, Company co) => Book(w, co) * Rules.BookFloorPct / 100.0 >= EarnedWorth(w, co);
    /// <summary>The cause of a price that holds on the floor of its book.</summary>
    public const string SteadyAtBook = "steady, held at its book: it earns too little to be priced above what its ventures would fetch";

    public static int StakePct(Company co, string holder) => co.Shares <= 0 ? 0 : co.HeldBy(holder) * 100 / co.Shares;
    public static int Value(Company co, string holder) => (int)Math.Round(co.HeldBy(holder) * co.Price);
    public static int Cap(Company co) => (int)Math.Round(co.Shares * co.Price);
    /// <summary>What a house's paper would fetch: every share it holds at the Exchange's price.</summary>
    public static int PaperOf(World w, string houseId) => w.Companies.Sum(co => Value(co, houseId));
    public static IEnumerable<Company> ControlledBy(World w, string houseId) => w.Companies.Where(c => c.ControllerId == houseId).OrderBy(c => c.Id, StringComparer.Ordinal);

    private int LevyPct(World w) => _trade.Policies.IsEmpty ? 0 : Math.Max(0, PolicySystem.ReachModifier(w, _trade.Policies, "exchange_levy_pct"));
    private static void PayLevy(World w, string payerId, long levy)
    {
        if (levy <= 0) return;
        var chair = RegionSystem.CapitalHolder(w); if (chair != null && chair.Id != payerId) chair.Treasury.AddCoin((int)levy);   // to the single credit, as it was taken
    }

    /// <summary>What a holder is paid as the year turns of the dividend a company declared, to the single credit: its share of the
    /// declared sum by the shares it holds now. The one figure the ledger books and the Exchange foretells (docs/PERSONA_PLAYTEST.md,
    /// round 1, K-12).</summary>
    public static long DividendDue(Company co, string holder) =>
        co.Shares <= 0 || co.LastDividend <= 0 ? 0 : (long)co.LastDividend * Money.PerUnit * co.HeldBy(holder) / co.Shares;
    /// <summary>What a war bond pays a year, to the single credit: its yield of its face (6% of 2,000 is 120).</summary>
    public static long Coupon(Bond b) => (long)b.Face * Money.PerUnit * b.YieldPct / 100;
    /// <summary>What a war bond is repaid when its war ends, in the books' hundreds: its face in full, and a tenth over if the nation was
    /// subdued.</summary>
    public static int RepaidOf(Bond b, bool subdued) => subdued ? b.Face * 110 / 100 : b.Face;

    /// <summary>A change of the float, written in the company's own record with its year: every share that leaves or joins the float
    /// is said, and who moved it (docs/PERSONA_PLAYTEST.md, round 1, K-11).</summary>
    public static void NoteFloat(World w, Company co, string what)
    {
        co.FloatLog.Add($"Year {w.Turn}: {what}");
        while (co.FloatLog.Count > Company.FloatLogKept) co.FloatLog.RemoveAt(0);
    }
    private static string SharesSaid(int n) => n == 1 ? "1 share" : $"{n} shares";

    // ---------------------------------------------------------------- founding

    private string NameFor(World w, House house, string sector)
    {
        string noun = _exchange.Sector(sector)?.Noun ?? "Company"; string stem = house.Name.Replace("House ", "");
        string name = $"The {stem} {noun}"; int n = 2;
        while (w.Companies.Any(c => c.Name == name)) name = $"The {stem} {noun} ({n++})";
        return name;
    }

    public string? IncorporateRefusal(World w, string houseId, Business? b, string companyId)
    {
        var house = w.House(houseId); if (!Open || house == null || b == null) return "no such venture";
        if (b.OwnerId != houseId) return "not your venture";
        if (b.CompanyId.Length > 0) return "already held by a company";
        if (VentureSystem.ConsentRefusal(w, b) is { } unwilling) return unwilling;
        if (_ventures.Def(b.Kind) == null) return "no such venture";
        if (companyId.Length > 0)
        {
            var co = w.Company(companyId); if (co == null || co.Chartered) return "no such company";
            return co.ControllerId == houseId ? null : "you do not direct that company";
        }
        if (w.Companies.Count(c => !c.Chartered) >= Rules.MaxCompanies) return "the Exchange lists as many companies as it will bear";
        if (_economy.VentureValue(w, b) <= 0) return "worth nothing";
        return house.Treasury.Influence >= Rules.IncorporateInfluence ? null : $"needs {Rules.IncorporateInfluence} clout for the charter (the house has {house.Treasury.Influence})";   // clout, as it is charged (round 2, K-07: "Incorporate 2 influence" took 2 clout)
    }

    /// <summary>What incorporating a venture moves, in words, for the confirmation (docs/PERSONA_PLAYTEST.md, round 1, K-11: "moved the
    /// venture's helium-3 into the company without a word; the standing order then sold my own stock down"): what it yields goes to the
    /// company, not the house's stores, and a standing order to sell that good would then sell from the stores.</summary>
    public string IncorporateSays(World w, House house, Business b)
    {
        var line = _economy.VentureLine(w, b);
        var goods = Resource.All.Where(r => r != Resource.Credits && line.Get(r) > 0).ToList();
        string yields = string.Join(", ", goods.Select(r => $"{line.Get(r)} {Resource.Label(r)}"));
        var says = new List<string> { $"What the {b.Name} yields goes to the company from now on{(yields.Length > 0 ? $": its {yields} a year no longer reach{(goods.Count == 1 && line.Get(goods[0]) == 1 ? "es" : "")} your stores" : "")}, and the house is paid by the dividend." };
        foreach (var so in StandingOrders.Of(w, house.Id).Where(o => o.Sell && goods.Contains(o.Good)).OrderBy(o => o.Good, StringComparer.Ordinal))
            says.Add($"Your standing order sells {so.Units} {Resource.Label(so.Good)} every year: without this venture's {line.Get(so.Good)} it will sell what is in your stores. Change it on the Goods tab.");
        return string.Join(" ", says);
    }

    /// <summary>A venture becomes a company: a hundred shares, all the founder's, priced at what the venture is worth.</summary>
    public Company Incorporate(World w, House house, Business b)
    {
        var def = _ventures.Def(b.Kind)!; int n = w.Counter(ListedCounter) + 1; w.WorldCounters[ListedCounter] = n;
        house.Treasury.Influence -= Rules.IncorporateInfluence;
        var co = new Company { Id = $"co_{n}", Name = NameFor(w, house, def.Sector), FounderId = house.Id, ControllerId = house.Id, Sector = def.Sector, Shares = Rules.Shares, Founded = w.Turn };
        co.Holders[house.Id] = co.Shares; co.Holders[Company.Public] = 0;
        w.Companies.Add(co); b.CompanyId = co.Id;
        co.LastEarnings = Earnings(w, co); co.Price = Fundamental(w, co); co.History.Add(co.Price); co.Cause = "newly listed";
        w.Log($"{house.Name} incorporated the {b.Name} as {co.Name}: {co.Shares} shared at {Money.Show(co.Price)} credits.");
        return co;
    }

    /// <summary>A venture is folded into a company its owner directs: new shares are issued to the owner for what it is worth.</summary>
    public void Fold(World w, Company co, Business b)
    {
        int issued = Math.Max(1, (int)Math.Round(_economy.VentureWorth(w, b) / Math.Max(0.05, co.Price)));
        b.CompanyId = co.Id; co.Shares += issued; co.Holders[b.OwnerId] = co.HeldBy(b.OwnerId) + issued;
        w.Log($"The {b.Name} was folded into {co.Name}; {issued} new shares went to {w.House(b.OwnerId)?.Name}.");
        Recontrol(w, co);
    }

    // ---------------------------------------------------------------- trading

    private bool Barred(World w, string houseId) => SenateSystem.Embargoed(w, houseId);

    public ShareQuote QuoteBuy(World w, string houseId, Company? co, int n)
    {
        var house = w.House(houseId); if (co == null || house == null) return new ShareQuote(0, 0, 0, "no such company");
        if (n <= 0) return new ShareQuote(0, 0, 0, "nothing ordered");
        if (Barred(w, houseId)) return new ShareQuote(0, 0, 0, "the Senate's embargo closes the Exchange to you");
        int floated = co.HeldBy(Company.Public);
        if (floated < n) return new ShareQuote(0, 0, 0, floated == 0 ? "no shares on the float: its holders are not selling" : $"only {floated} on the float");
        int cap = co.Shares * Rules.BuyCapPct / 100, already = co.BoughtThisTurn.GetValueOrDefault(houseId);
        if (already + n > cap) return new ShareQuote(0, 0, 0, $"no house may buy more than {cap} shares of it in a year{(already > 0 ? $" (you have bought {already})" : "")}");
        if (co.Chartered && co.MonopolyOf.Length == 0 && (co.HeldBy(houseId) + n) * 4 > co.Shares) return new ShareQuote(0, 0, 0, "its charter lets no house hold more than a quarter");
        if (co.ControllerId.Length > 0 && co.ControllerId != houseId && w.AtWar(houseId, co.ControllerId)) return new ShareQuote(0, 0, 0, "you are at war with the house that directs it");
        double cost = co.Price * (n + Rules.ImpactPct / 100.0 * (n * (double)already + n * n / 2.0) / Math.Max(1, co.Shares));
        // every share of the lot at one price, to the single credit and rounded up; the levy on the whole, rounded up
        int unit = Math.Max(1, (int)Math.Ceiling(cost * Money.PerUnit / n - 1e-6)); long gross = (long)unit * n, levy = (gross * LevyPct(w) + 99) / 100, total = gross + levy;
        int credits = (int)((total + Money.PerUnit - 1) / Money.PerUnit), levyHundreds = credits - (int)((gross + Money.PerUnit - 1) / Money.PerUnit);
        return new ShareQuote(credits, levy > 0 ? Math.Max(1, levyHundreds) : 0, unit / (double)Money.PerUnit, house.Treasury.Total < total ? $"needs {Money.Exact(total)} credits" : null) { Exact = total, Unit = unit, LevyExact = levy };
    }

    public ShareQuote QuoteSell(World w, string houseId, Company? co, int n)
    {
        var house = w.House(houseId); if (co == null || house == null) return new ShareQuote(0, 0, 0, "no such company");
        if (n <= 0) return new ShareQuote(0, 0, 0, "nothing offered");
        if (Barred(w, houseId)) return new ShareQuote(0, 0, 0, "the Senate's embargo closes the Exchange to you");
        if (co.HeldBy(houseId) < n) return new ShareQuote(0, 0, 0, $"you hold only {co.HeldBy(houseId)}");
        double fetched = co.Price * Math.Max(0.3 * n, n - Rules.ImpactPct / 100.0 * (n * n / 2.0) / Math.Max(1, co.Shares)) * 0.98;
        // every share of the lot at one price, to the single credit and rounded down; the levy on the whole taken out of it
        int unit = Math.Max(0, (int)Math.Floor(fetched * Money.PerUnit / n + 1e-6)); long gross = (long)unit * n, levy = (gross * LevyPct(w) + 99) / 100, net = Math.Max(0, gross - levy);
        return new ShareQuote((int)(net / Money.PerUnit), (int)((levy + Money.PerUnit - 1) / Money.PerUnit), unit / (double)Money.PerUnit, null) { Exact = net, Unit = unit, LevyExact = levy };
    }

    /// <summary>Would this order pass control from a founder who still has their one refusal?</summary>
    public bool GoldenShareStands(World w, Company co, string buyerId, int n)
    {
        if (co.Chartered || co.GoldenShareUsed || co.FounderId.Length == 0 || co.FounderId == buyerId || co.ControllerId != co.FounderId) return false;
        var founder = w.House(co.FounderId); if (founder == null || co.HeldBy(co.FounderId) == 0) return false;
        if ((co.HeldBy(buyerId) + n) * 2 <= co.Shares) return false;
        return founder.Treasury.Influence >= Rules.GoldenInfluence;
    }

    public bool Buy(World w, string houseId, Company co, int n)
    {
        var q = QuoteBuy(w, houseId, co, n); if (q.Refusal != null) return false; var house = w.House(houseId)!;
        if (GoldenShareStands(w, co, houseId, n))
        {
            // the founder's one refusal: the board turns the order away this year, and the founder pays for it in standing
            var founder = w.House(co.FounderId)!; co.GoldenShareUsed = true; founder.Treasury.Influence -= Rules.GoldenInfluence;
            var a = Economy.HeadOf(w, founder); var b = Economy.HeadOf(w, house); if (a != null && b != null) Sour(w, a.Id, b.Id, -15);
            co.BoughtThisTurn[houseId] = co.Shares;   // and no more of it this year
            if (founder.Id == w.Protagonist?.HouseId || houseId == w.Protagonist?.HouseId) Mark(w, GoldenFlag);
            w.Log($"{founder.Name} invoked its founder's share in {co.Name}: the board refused {house.Name}'s order. It could not do so twice.");
            return false;
        }
        house.Treasury.AddCoin((int)-q.Exact); PayLevy(w, houseId, q.LevyExact);   // to the single credit the plate showed
        co.Holders[Company.Public] = co.HeldBy(Company.Public) - n; co.Holders[houseId] = co.HeldBy(houseId) + n;
        NoteFloat(w, co, $"{house.Name} bought {SharesSaid(n)} off the float at {Money.Exact(q.Unit)} a share.");
        co.BoughtThisTurn[houseId] = co.BoughtThisTurn.GetValueOrDefault(houseId) + n; co.Flow += n;
        w.WorldCounters[SharesTradedCounter] = w.Counter(SharesTradedCounter) + n;
        Recontrol(w, co);
        return true;
    }

    public bool Sell(World w, string houseId, Company co, int n)
    {
        var q = QuoteSell(w, houseId, co, n); if (q.Refusal != null) return false; var house = w.House(houseId)!;
        house.Treasury.AddCoin((int)q.Exact); PayLevy(w, houseId, q.LevyExact);   // to the single credit the plate showed
        co.Holders[houseId] = co.HeldBy(houseId) - n; if (co.Holders[houseId] <= 0) co.Holders.Remove(houseId);
        co.Holders[Company.Public] = co.HeldBy(Company.Public) + n; co.Flow -= n;
        NoteFloat(w, co, $"{house.Name} sold {SharesSaid(n)} to the float at {Money.Exact(q.Unit)} a share.");
        w.WorldCounters[SharesTradedCounter] = w.Counter(SharesTradedCounter) + n;
        Recontrol(w, co);
        return true;
    }

    // ---------------------------------------------------------------- the board

    /// <summary>A house other than the director that holds this share of a company (in the hundred) has a say on its board: no new shares
    /// are floated without it, and it is paid its share of every dividend.</summary>
    public const int BlockPct = 20;
    /// <summary>The house, not the director, that holds a fifth or more of a company, the largest first.</summary>
    public static House? Blocker(World w, Company co) =>
        co.Holders.Where(kv => kv.Key != co.ControllerId && kv.Key != Company.Public && kv.Value * 100 >= BlockPct * Math.Max(1, co.Shares)).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => w.House(kv.Key)).FirstOrDefault(h => h != null);
    public string? FloatRefusal(World w, string houseId, Company? co, int n)
    {
        if (co == null || co.Chartered) return "no such company";
        if (co.ControllerId != houseId) return "you do not direct it";
        if (n <= 0) return "nothing offered";
        if (co.LastFloat == w.Turn) return "it has floated shares this year already";
        if (Blocker(w, co) is { } fifth) return $"{fifth.Name} holds a fifth of it and will not see its share thinned";   // docs/ECONOMY_MARKET.md, "Buying into another house's company"
        int max = Math.Max(1, co.Shares * Rules.FloatMaxPct / 100); if (n > max) return $"no more than {max} new shares a year";
        return co.Price < 0.1 ? "nobody would buy them" : null;
    }
    public int FloatProceeds(Company co, int n) => (int)Math.Floor(co.Price * n * (100 - Rules.FloatDiscountPct) / 100.0);

    /// <summary>New shares are sold to the public at a discount. The coin goes into the company, not its director's purse.</summary>
    public int Float(World w, Company co, int n)
    {
        int cash = FloatProceeds(co, n); co.Cash += cash; co.Shares += n; co.Holders[Company.Public] = co.HeldBy(Company.Public) + n; co.LastFloat = w.Turn; co.Flow -= n / 2.0; co.FloatedSince += n;
        var by = w.House(co.ControllerId);
        if (co.ControllerId != w.Protagonist?.HouseId && co.HeldBy(Company.Public) == n) { Mark(w, FloatedFlag); w.WorldCounters[FloatedTurnKey(co.Id)] = w.Turn; }
        NoteFloat(w, co, $"{(by != null ? by.Name : "Its board")} floated {SharesSaid(n)} new and raised {Money.Credits(cash)} for the company.");
        w.Log($"{co.Name} floated {n} new shares and raised {Money.Credits(cash)}{(by != null ? $"; {by.Name} now held {StakePct(co, by.Id)}%" : "")}.");
        Recontrol(w, co);
        return cash;
    }

    public string? BuybackRefusal(World w, string houseId, Company? co, int n)
    {
        if (co == null || co.Chartered) return "no such company";
        if (co.ControllerId != houseId) return "you do not direct it";
        if (n <= 0 || co.HeldBy(Company.Public) < n) return co?.HeldBy(Company.Public) == 0 ? "no shares on the float" : $"only {co!.HeldBy(Company.Public)} on the float";
        int cost = BuybackCost(co, n);
        return co.Cash >= cost ? null : $"the company needs {Money.Credits(cost)} in hand (it has {Money.Show(co.Cash)})";
    }
    public int BuybackCost(Company co, int n) => (int)Math.Ceiling(co.Price * (n + Rules.ImpactPct / 100.0 * n * n / 2.0 / Math.Max(1, co.Shares)));

    /// <summary>The company buys its own shares off the float with its own cash and cancels them: every holder's share grows.</summary>
    public void Buyback(World w, Company co, int n)
    {
        int cost = BuybackCost(co, n); co.Cash -= cost; co.Holders[Company.Public] = co.HeldBy(Company.Public) - n; co.Shares -= n; co.Flow += n / 2.0; co.BoughtBackSince += n;
        NoteFloat(w, co, $"The company bought back {SharesSaid(n)} off the float for {Money.Credits(cost)} of its cash and cancelled them.");
        w.Log($"{co.Name} bought back {n} of its shares and cancelled them.");
        Recontrol(w, co);
    }

    /// <summary>What a company keeps in hand whatever it pays out: the board says so beside its cash (1,000 in hand, of which 1,000 is the
    /// reserve, is nothing to spare).</summary>
    public const int Reserve = 10;
    /// <summary>What a company could pay out now: its cash above the reserve.</summary>
    public static int Spare(Company co) => Math.Max(0, co.Cash - Reserve);
    /// <summary>The turn a company of another house first floated shares to the public, for the prospectus (K-16).</summary>
    public static string FloatedTurnKey(string companyId) => "floated_turn:" + companyId;
    public string? SpecialRefusal(World w, string houseId, Company? co)
    {
        if (co == null || co.Chartered) return "no such company";
        if (co.ControllerId != houseId) return "you do not direct it";
        return co.Cash > Reserve ? null : $"it has no cash to spare: it keeps {Money.Credits(Reserve)} in hand as its reserve, and has {Money.Show(Math.Max(0, co.Cash))}";
    }

    /// <summary>The cash the company is sitting on, above a small reserve, is paid out to every holder by their shares, at once.</summary>
    public void SpecialDividend(World w, Company co)
    {
        int pot = co.Cash - Reserve; if (pot <= 0) return; co.Cash -= pot; co.SpecialSince += pot;
        foreach (var kv in co.Holders.Where(kv => kv.Key != Company.Public).OrderBy(kv => kv.Key, StringComparer.Ordinal)) PayHolder(w, kv.Key, pot * kv.Value / Math.Max(1, co.Shares));
        w.Log($"{co.Name} paid a special dividend of {Money.Credits(pot)}.");
    }

    public string? PrivateRefusal(World w, string houseId, Company? co)
    {
        if (co == null || co.Chartered) return "no such company";
        if (co.ControllerId != houseId) return "you do not direct it";
        return co.HeldBy(houseId) >= co.Shares ? null : "you must hold every share first";
    }

    /// <summary>Its sole holder winds the company up: the ventures and the cash are the house's again.</summary>
    public void TakePrivate(World w, Company co)
    {
        var house = w.House(co.ControllerId); if (house == null) return;
        foreach (var b in VenturesOf(w, co).ToList()) { b.CompanyId = ""; b.OwnerId = house.Id; }
        foreach (var p in w.Projects.Where(p => p.CompanyId == co.Id)) { p.CompanyId = ""; p.OwnerId = house.Id; }
        house.Treasury.Credits += Math.Max(0, co.Cash); w.Companies.Remove(co);
        w.Log($"{house.Name} wound up {co.Name} and took its ventures back in hand.");
    }

    /// <summary>Who directs it: the holder of more than half; failing that the largest holding house (the sitting director on a tie).</summary>
    public void Recontrol(World w, Company co)
    {
        if (co.Chartered) { co.ControllerId = co.MonopolyOf; return; }
        // a house votes its own shares, and those of its people who stand with its head (docs/WEALTH.md "A venture of one's own")
        var houses = co.Holders.Where(kv => kv.Key != Company.Public && kv.Value > 0 && w.House(kv.Key) != null).Select(kv => new KeyValuePair<string, int>(kv.Key, VotesOf(w, co, kv.Key)))
            .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key == co.ControllerId ? 0 : 1).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        if (houses.Count == 0) return;
        int sitting = co.HeldBy(co.ControllerId) > 0 ? VotesOf(w, co, co.ControllerId) : 0;
        string now = houses.FirstOrDefault(kv => kv.Value * 2 > co.Shares).Key ?? (sitting * 2 > co.Shares || (sitting > 0 && sitting >= houses[0].Value) ? co.ControllerId : houses[0].Key);
        if (now == co.ControllerId) return;
        string was = co.ControllerId; co.ControllerId = now;
        foreach (var b in VenturesOf(w, co)) b.OwnerId = now;
        foreach (var p in w.Projects.Where(p => p.CompanyId == co.Id)) p.OwnerId = now;
        var mine = w.Protagonist?.HouseId;
        if (was == mine && mine != null) Mark(w, TakenFromMeFlag); else if (now == mine && mine != null) Mark(w, TakenByMeFlag);
        w.WorldCounters[TakeoversCounter] = w.Counter(TakeoversCounter) + 1;
        var a = w.House(now); var old = w.House(was);
        if (a != null && old != null) { var ha = Economy.HeadOf(w, a); var ho = Economy.HeadOf(w, old); if (ha != null && ho != null) Sour(w, ho.Id, ha.Id, -20); }
        w.Log($"{a?.Name ?? "A new board"} took control of {co.Name}{(old != null ? $" from {old.Name}" : "")} with {StakePct(co, now)}% of its shares.");
    }

    /// <summary>The company is wound up: its ventures are broken up on the open market and what is left is shared out by holding.</summary>
    public void Liquidate(World w, Company co, string why)
    {
        int pot = co.Cash;
        foreach (var b in VenturesOf(w, co).ToList()) { pot += Math.Max((_ventures.Def(b.Kind)?.Value(b.Level) ?? 0) * Economy.SalvagePct / 100, _economy.VentureWorth(w, b) * VentureSystem.MarketPct / 100); w.Businesses.Remove(b.Id); }
        foreach (var p in w.Projects.Where(p => p.CompanyId == co.Id).ToList()) { pot += (int)(Economy.WorthOf(w, p.Paid) / 2); w.Projects.Remove(p); }
        if (co.Chartered) pot = Math.Max(pot, (int)(Cap(co) * 0.6));
        if (pot > 0) foreach (var kv in co.Holders.Where(kv => kv.Key != Company.Public).OrderBy(kv => kv.Key, StringComparer.Ordinal)) {
            int share = pot * kv.Value / Math.Max(1, co.Shares); PayHolder(w, kv.Key, share);
            if (!IsPerson(kv.Key)) Presentation.TurnStages.Note(w, w.House(kv.Key), $"Your share of {co.Name}, wound up", share);   // named in the year's accounts
        }
        if (w.Protagonist is { } pc && co.HeldBy(pc.HouseId) > 0) w.WorldFlags.Add(FailedFlag);
        w.Companies.Remove(co);
        w.Log($"{co.Name} was wound up: {why}.{(pot > 0 ? $" Its holders share {Money.Credits(pot)}." : " Its holders got nothing.")}");
    }

    // ---------------------------------------------------------------- the Reach's hand (stage D)

    /// <summary>The Reach's purse stands behind the Exchange: the chair pays, every company in the red is made whole, and confidence is held up for two years.</summary>
    public void Rescue(World w, string how)
    {
        var m = Market(w); var chair = RegionSystem.CapitalHolder(w); int cost = Rules.SteadyCost;
        foreach (var co in w.Companies.Where(c => c.Cash < 0).OrderBy(c => c.Id, StringComparer.Ordinal)) { cost += -co.Cash; co.Cash = 0; }
        if (chair != null) chair.Treasury.Credits -= cost;
        m.SteadiedTurn = w.Turn; m.Confidence = Math.Min(Rules.ConfidenceCapPct / 100.0, m.Confidence + Rules.SteadyPct / 200.0);
        Mark(w, SteadiedFlag);
        w.Log($"{char.ToUpperInvariant(how[0])}{how[1..]}: {Money.Credits(cost)} from {(chair != null ? chair.Name : "the Reach")}. Confidence steadied at {m.Confidence * 100:0}.");
    }

    public string? SteadyRefusal(World w, string houseId)
    {
        var m = Market(w);
        if (Offices == null || Offices.Def(TreasurerOffice) == null || !OfficeSystem.Holds(w, houseId, TreasurerOffice)) return "only the Treasurer may open the Reach's purse";
        if (m.SteadiedTurn >= 0 && w.Turn - m.SteadiedTurn < SteadyTerm) return $"the purse was opened {Counted.Years(w.Turn - m.SteadiedTurn)} ago: once a term";
        bool falling = m.Confidence < 0.95 || (m.IndexHistory.Count >= 2 && m.Index < m.IndexHistory[^2] * 0.97) || w.WorldFlags.Contains(CrashFlag);
        if (!falling) return "the market is not falling";
        var chair = RegionSystem.CapitalHolder(w);
        return chair == null || chair.Treasury.Credits < Rules.SteadyCost ? $"the Reach's purse does not hold {Money.Credits(Rules.SteadyCost)}" : null;
    }

    // ---- war bonds: credits lent to the chair for a war beyond the Reach, a coupon a year, repaid when it ends

    public int BondYield(World w)
    {
        var n = NationSystem.AtWar(w); if (n == null) return Rules.BondYieldPct;
        return Rules.BondYieldPct + Rules.BondWarYieldPct * Math.Clamp(n.ScoreNation - n.ScoreReach, 0, 3);   // the worse the war goes, the more the Reach must pay to borrow
    }
    public string? BondRefusal(World w, string houseId)
    {
        var house = w.House(houseId); var n = NationSystem.AtWar(w); var chair = RegionSystem.CapitalHolder(w);
        if (house == null || !Open) return "no bonds are sold";
        if (n == null) return "the Reach is not at war beyond its borders";
        if (chair == null) return "no house holds the chair to borrow";
        if (chair.Id == houseId) return "the chair does not lend to itself";
        if (w.Bonds.Count(b => b.HolderId == houseId && b.NationId == n.Id) >= Rules.BondCap) return $"no house may hold more than {Rules.BondCap} bonds of one war";
        return house.Treasury.Credits >= Rules.BondFace ? null : $"needs {Money.Credits(Rules.BondFace)}";
    }
    public void BuyBond(World w, string houseId)
    {
        var house = w.House(houseId)!; var n = NationSystem.AtWar(w)!; var chair = RegionSystem.CapitalHolder(w)!; int k = w.Counter(BondsSoldCounter) + 1; w.WorldCounters[BondsSoldCounter] = k;
        house.Treasury.Credits -= Rules.BondFace; chair.Treasury.Credits += Rules.BondFace;
        w.Bonds.Add(new Bond { Id = $"bond_{k}", HolderId = houseId, NationId = n.Id, Face = Rules.BondFace, YieldPct = BondYield(w), Bought = w.Turn });
        w.Log($"{house.Name} lent {Money.Credits(Rules.BondFace)} to the Reach for the war with {Nations?.Def(n.Id)?.Name ?? "the nation"} at {BondYield(w)}% a year.");
    }

    /// <summary>A war abroad that has ended is settled: its bonds are repaid from the chair's purse, with a tenth over if the nation was
    /// subdued and at a discount if not. What the purse cannot pay is defaulted on, and the Exchange remembers.</summary>
    private void SettleBonds(World w)
    {
        var mine = w.Protagonist?.HouseId; var chair = RegionSystem.CapitalHolder(w); bool defaulted = false;
        w.BondsRepaid.RemoveAll(b => b.Repaid < w.Turn);   // a repaid bond is listed for the year it was repaid in, and no longer
        foreach (var gone in w.Bonds.Where(b => w.House(b.HolderId) == null).ToList()) w.Bonds.Remove(gone);
        foreach (var b in w.Bonds.OrderBy(b => b.Id, StringComparer.Ordinal).ToList())
        {
            if (LateSinks.Running(w, b)) continue;   // a loan to the Senate in a crisis runs its term (L-07)
            var n = w.Nations.FirstOrDefault(x => x.Id == b.NationId); if (n is { AtWar: true }) continue;
            int due = RepaidOf(b, n != null && n.SubduedUntil > w.Turn);
            int paid = chair == null ? 0 : Math.Min(due, Math.Max(0, chair.Treasury.Credits));
            if (chair != null) chair.Treasury.Credits -= paid;
            var holder = w.House(b.HolderId)!;
            using (Praetoria.Core.Diagnostics.Perf.Time("book:bonds")) holder.Treasury.Credits += paid;   // a line of its own in the year's accounts (K-13)
            w.Bonds.Remove(b); b.Repaid = w.Turn; b.RepaidSum = paid; w.BondsRepaid.Add(b);
            if (paid < due) defaulted = true;
            if (b.HolderId == mine)
            {
                w.WorldFlags.Add(BondsRepaidFlag);
                w.Log($"The Reach repaid {holder.Name}'s {(b.NationId.Length == 0 ? "loan to the Senate" : "war bond")} of {Money.Credits(b.Face)}: {Money.Credits(paid)}{(paid < due ? $" of the {Money.Show(due)} it owed" : due > b.Face ? ", a tenth over for a nation subdued" : ", in full")}.");
            }
        }
        if (defaulted) { w.WorldFlags.Add(BondDefaultFlag); var m = Market(w); m.Confidence = Math.Max(Rules.ConfidenceFloorPct / 100.0, m.Confidence - 0.06); w.Log("The Reach could not repay its war bonds in full. The Exchange took note."); }
        if (NationSystem.AtWar(w) != null && mine != null && BondRefusal(w, mine) == null) w.WorldFlags.Add(BondsOfferedFlag);
    }

    // ---- the Imperium: monopolies by grant, seizure by edict

    public string? GrantRefusal(World w, string houseId, Company? co, string granteeId)
    {
        if (!w.IsImperium) return "the Republic grants no monopolies";
        if (ThroneSystem.Emperor(w)?.Id != houseId) return "only the throne grants a monopoly";
        if (co == null || !co.Chartered) return "only a chartered company may be granted";
        if (w.House(granteeId) == null || World.Outsider(granteeId)) return "no such house";
        return co.MonopolyOf == granteeId ? "it holds the grant already" : null;
    }
    /// <summary>The throne grants a great company's monopoly to a house: it directs the company, takes a rent off the top of its
    /// earnings and may hold it past the quarter. The house it is taken from does not forget.</summary>
    public void Grant(World w, Company co, string granteeId)
    {
        var emperor = ThroneSystem.Emperor(w); var eh = emperor != null ? Economy.HeadOf(w, emperor) : null; var was = w.House(co.MonopolyOf); var now = w.House(granteeId)!;
        if (eh != null && was != null && Economy.HeadOf(w, was) is { } wh && wh.Id != eh.Id) Sour(w, wh.Id, eh.Id, -20);
        if (eh != null && Economy.HeadOf(w, now) is { } nh && nh.Id != eh.Id) Sour(w, nh.Id, eh.Id, 20);
        co.MonopolyOf = granteeId; co.ControllerId = granteeId;
        if (granteeId == w.Protagonist?.HouseId || was?.Id == w.Protagonist?.HouseId) Mark(w, MonopolyFlag);
        w.Log($"The throne granted the monopoly of {co.Name} to {now.Name}{(was != null ? $", taking it from {was.Name}" : "")}.");
    }

    public string? SeizeRefusal(World w, string houseId, string targetId, PolicyCatalog policies)
    {
        if (!w.IsImperium) return "the Republic seizes no one's shares";
        var emperor = ThroneSystem.Emperor(w); if (emperor?.Id != houseId) return "only the throne proscribes";
        if (PolicySystem.Option(w, policies, houseId, "imperial_edict")?.Id != "proscriptions") return "the Imperial Edict must stand at proscriptions";
        if (targetId == houseId || w.House(targetId) == null) return "no such house";
        if (PaperOf(w, targetId) <= 0) return "it holds no shares";
        int last = w.Counter("seized_turn"); return w.WorldCounters.ContainsKey("seized_turn") && w.Turn - last < SeizeEvery ? "the last proscription is too fresh" : null;
    }
    /// <summary>A proscription: every share the house holds passes to the throne. The Exchange does not like it.</summary>
    public void Seize(World w, string targetId)
    {
        var emperor = ThroneSystem.Emperor(w)!; var target = w.House(targetId)!; int taken = 0;
        foreach (var co in w.Companies.OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            int n = co.HeldBy(targetId); if (n <= 0) continue;
            co.Holders.Remove(targetId); co.Holders[emperor.Id] = co.HeldBy(emperor.Id) + n; taken += (int)Math.Round(n * co.Price);
            if (co.MonopolyOf == targetId) { co.MonopolyOf = ""; co.ControllerId = ""; }
            Recontrol(w, co);
        }
        var eh = Economy.HeadOf(w, emperor); var th = Economy.HeadOf(w, target); if (eh != null && th != null) Sour(w, th.Id, eh.Id, -40);
        var m = Market(w); m.Confidence = Math.Max(Rules.ConfidenceFloorPct / 100.0, m.Confidence - 0.05); w.WorldCounters["seized_turn"] = w.Turn;
        Mark(w, targetId == w.Protagonist?.HouseId ? SeizedMineFlag : SeizedFlag);
        w.Log($"By edict of the throne, the shares of {target.Name} were forfeit: paper worth {Money.Credits(taken)} passed to {emperor.Name}.");
    }

    // ---------------------------------------------------------------- the yearly reckoning

    /// <summary>The great companies of the Reach are listed when the Exchange opens: every share on the float.</summary>
    public void Seed(World w)
    {
        if (!Open || w.WorldFlags.Contains("exchange_open")) return;
        w.WorldFlags.Add("exchange_open");
        foreach (var def in _exchange.Chartered)
        {
            if (w.Company(def.Id) != null) continue;
            var co = new Company { Id = def.Id, CharterId = def.Id, Name = def.NameIn(w.IsImperium), Chartered = true, CharterIncome = def.Income, Sector = def.Sector, Shares = Rules.Shares, Founded = w.Turn, PayoutPct = 75 };
            co.Holders[Company.Public] = co.Shares; w.Companies.Add(co);
            co.LastEarnings = Earnings(w, co); co.Price = Fundamental(w, co); co.History.Add(co.Price); co.Cause = "chartered by the Senate";
        }
    }

    public void Tick(World w)
    {
        if (!Open) return; Seed(w);
        var m = Market(w); var r = Rules; var mine = w.Protagonist?.HouseId; m.LastExchangeTick = w.Turn;
        foreach (var f in TickFlags) w.WorldFlags.Remove(f);
        foreach (var f in DeedFlags) if (w.WorldFlags.Contains(f) && w.Counter("mark:" + f) < w.Turn - 1) { w.WorldFlags.Remove(f); w.WorldCounters.Remove("mark:" + f); }
        m.PeaceYears = WarsOf(w) == 0 ? m.PeaceYears + 1 : 0;
        var (target, why) = ConfidenceTarget(w); double confWas = m.Confidence;
        m.Confidence += (target - m.Confidence) * r.ConfidenceEasePct / 100.0;
        m.Movers.Clear();
        string moved = m.Confidence > confWas + 0.005 ? "rises to" : m.Confidence < confWas - 0.005 ? "falls to" : "holds at";
        m.Movers.Add($"Confidence {moved} {m.Confidence * 100:0}{(why.Count > 0 ? ": " + string.Join(", ", why) : "")}.");

        double capBefore = 0, capAfter = 0; (Company? co, double pct) best = (null, 0), worst = (null, 0);
        foreach (var co in w.Companies.OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
        {
            // shares of a house that is no more go to the float
            SettleTheDead(w, co);   // a person's own shares outlive them only in someone else's name
            foreach (var gone in co.Holders.Keys.Where(k => k != Company.Public && !IsPerson(k) && w.House(k) == null).ToList()) { co.Holders[Company.Public] = co.HeldBy(Company.Public) + co.Holders[gone]; co.Holders.Remove(gone); }
            if (!co.Chartered && co.Holders.All(kv => kv.Key == Company.Public || IsPerson(kv.Key) || kv.Value <= 0)) { Liquidate(w, co, "no house holds a share of it"); continue; }
            Recontrol(w, co);
            int earnings = Earnings(w, co), earnedWas = co.LastEarnings; co.LastEarnings = earnings;
            // a monopoly's grantee takes its rent off the top
            if (co.Chartered && co.MonopolyOf.Length > 0 && earnings > 0 && w.House(co.MonopolyOf) is { } grantee) { int rent = earnings * r.MonopolyRentPct / 100; grantee.Treasury.Credits += rent; Presentation.TurnStages.Note(w, grantee, $"The rent of a monopoly, from {co.Name}", rent); earnings -= rent; }
            co.Cash += earnings;
            int paidWas = co.LastDividend; int pay = earnings > 0 && co.Cash > 0 ? Math.Min(co.Cash, earnings * co.PayoutPct / 100) : 0;
            co.Cash -= pay; co.LastDividend = pay;   // declared now; paid to whoever holds the shares at the next reckoning of the ledgers
            if (co.Chartered) co.Cash = Math.Clamp(co.Cash, 0, co.CharterIncome / 2);   // a great company keeps a reserve and no more
            if (pay == 0 && paidWas > 0 && mine != null && co.HeldBy(mine) > 0) w.WorldFlags.Add(DividendCutFlag);
            if (!co.Chartered && co.Cash <= r.FailCash) { Liquidate(w, co, "it could not pay its way"); continue; }

            double before = co.Price; capBefore += before * co.Shares;
            double outlook = co.Chartered ? 1 : Outlook(w, co.Sector), fundamental = Fundamental(w, co);
            double flow = r.FlowPct / 100.0 * co.Flow / Math.Max(1, co.Shares);
            double wobble = ((Hash(co.Id + ":" + w.Turn) % 2001) / 1000.0 - 1) * r.WobblePct / 100.0;
            double want = Math.Max(0.05, fundamental * (1 + Math.Clamp(flow, -0.4, 0.4)) * (1 + wobble));
            co.Price = Math.Max(0.05, co.Price + (want - co.Price) * r.EasePct / 100.0);
            co.Flow *= 1 - r.FlowDecayPct / 100.0; if (Math.Abs(co.Flow) < 0.5) co.Flow = 0;
            co.BoughtThisTurn.Clear();
            co.History.Add(co.Price); while (co.History.Count > r.HistoryKept) co.History.RemoveAt(0);
            capAfter += co.Price * co.Shares;
            double pct = before > 0 ? (co.Price / before - 1) * 100 : 0;
            co.Cause = CauseOf(w, co, pct, flow, outlook, earnings, earnedWas, m.Confidence - confWas, AtBook(w, co));
            // the year's books, for the company's accounts on the Exchange (docs/ECONOMY_MARKET.md, "Over time")
            co.Accounts.Add(new CompanyYear { Year = w.Turn, Earnings = co.LastEarnings, Dividend = pay + co.SpecialSince, Cash = co.Cash, Price = (int)Math.Round(co.Price * Money.PerUnit), Shares = co.Shares,
                Floated = co.FloatedSince, BoughtBack = co.BoughtBackSince, DirectorPct = co.Shares > 0 ? co.HeldBy(co.ControllerId) * 100 / co.Shares : 0, FloatPct = co.Shares > 0 ? co.HeldBy(Company.Public) * 100 / co.Shares : 0 });
            co.FloatedSince = 0; co.BoughtBackSince = 0; co.SpecialSince = 0;
            if (best.co == null || pct > best.pct) best = (co, pct); if (worst.co == null || pct < worst.pct) worst = (co, pct);
            // a rival with a tenth of a company you direct is public knowledge
            if (mine != null && co.ControllerId == mine && co.Holders.Any(kv => kv.Key != mine && kv.Key != Company.Public && !IsPerson(kv.Key) && kv.Value * 100 >= co.Shares * r.PublicStakePct)) w.WorldFlags.Add(StakeFlag);
        }
        SettleBonds(w);
        double indexWas = m.Index;
        if (capBefore > 0) m.Index = Math.Max(1, m.Index * capAfter / capBefore);
        m.IndexHistory.Add(m.Index); while (m.IndexHistory.Count > r.HistoryKept) m.IndexHistory.RemoveAt(0);
        double move = indexWas > 0 ? (m.Index / indexWas - 1) * 100 : 0;
        if (move <= -r.CrashPct) { w.WorldFlags.Add(CrashFlag); w.Log($"The Exchange fell {-move:0}% in a year. Houses that must sell, sell into it."); }
        else if (move >= r.CrashPct) { w.WorldFlags.Add(BoomFlag); w.Log($"The Exchange rose {move:0}% in a year."); }
        if (best.co != null && best.pct >= 3) m.Movers.Add($"{best.co.Name} up {best.pct:0}%: {best.co.Cause}.");
        if (worst.co != null && worst.co != best.co && worst.pct <= -3) m.Movers.Add($"{worst.co.Name} down {-worst.pct:0}%: {worst.co.Cause}.");
        foreach (var s in _exchange.Sectors) { double o = Outlook(w, s.Id); if (Math.Abs(o - 1) >= 0.08) m.Movers.Add($"{s.Name} {(o > 1 ? "is favoured" : "is out of favour")} ({(o - 1) * 100:+0;−0;0}%): {SectorWhy(w, s, o > 1)}."); }
    }

    private string SectorWhy(World w, SectorDef s, bool up)
    {
        int wars = WarsOf(w); double war = s.WarPct * wars, law = s.LawlessPct * (Lawless(w) - 0.2) * 5, scar = s.ScarcityPct * Scarcity(w);
        double top = new[] { war, law, scar }.OrderByDescending(x => up ? x : -x).First();
        if (top == war && wars > 0) return up ? "war fills its order books" : "war closes its routes";
        if (top == law) return up ? "the lanes are quieter" : "raiders on the lanes";
        return up ? "goods are dear" : "goods are cheap";
    }

    private static string CauseOf(World w, Company co, double pct, double flow, double outlook, int earnings, int earnedWas, double confMove, bool atBook = false)
    {
        if (Math.Abs(pct) < 2) return atBook ? SteadyAtBook : "steady";
        bool up = pct > 0; var reasons = new List<(double weight, string text)>
        {
            (flow * (up ? 1 : -1), up ? "heavy buying" : "heavy selling"),
            ((outlook - 1) * (up ? 1 : -1), up ? "its trade is in favour" : "its trade is out of favour"),
            (confMove * 2 * (up ? 1 : -1), up ? "confidence is returning" : "confidence is failing"),
            (earnedWas != 0 ? (earnings - earnedWas) / (double)Math.Max(1, Math.Abs(earnedWas)) * (up ? 1 : -1) : 0, up ? "it is earning more" : "it is earning less")
        };
        var top = reasons.OrderByDescending(x => x.weight).First();
        return top.weight > 0.01 ? top.text : up ? "the price is catching up with what it earns" : "the price is coming back to what it earns";
    }
}
