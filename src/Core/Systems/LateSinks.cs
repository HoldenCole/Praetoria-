using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a rich house can do with its coin late in the game (docs/WEALTH.md, "To spend on, late"; the persona loop, round 2, L-07: "By the end
/// I held 21,456 credits and had nothing I wanted to buy"; "51,620 in the treasury and nothing to buy with it"). Each is on the House window's
/// "To spend on" tab with its price, what it gives and a confirm, and each is priced so that a rich house in year XV can afford two or three
/// a decade:
/// <list type="bullet">
/// <item><b>Buy a world</b> (<see cref="ForSale"/>): a world or a station of a house that holds two worlds or more and is short of coin, or
/// whose head thinks well of you, at about <see cref="YieldYears"/> years of what it brings in (never under what it is worth); the payback is
/// shown, and the seller's head thinks <see cref="SoldRegard"/> the better of you for a fair price.</item>
/// <item><b>Endow the Republic</b> (<see cref="Endowments"/>): a gift to the Reach at three sizes: legitimacy, weight in the Senate for some
/// years, and the estates' regard. Under an Imperium it is a gift to the throne, and the regard of the one on it takes the estates' place.</item>
/// <item><b>Lend to the Senate</b> (<see cref="Crisis"/>): in a crisis at home (a crash, the chair at war with a house, the Reach's purse
/// nearly empty) the chair sells bonds of the Reach at a modest rate, paid from the Reach's treasury and repaid after <see cref="LoanYears"/>
/// years; they are listed under what is owed to you. In a war abroad the war bonds on the Exchange are the same paper.</item>
/// <item><b>Renew a world</b> (<see cref="RenewCost"/>): a great work of renewal on one of your worlds, raising its prosperity by
/// <see cref="RenewBy"/> at once and for good: it never falls below what the renewal raised it to (<see cref="GreatWorks.Year"/>).</item>
/// </list>
/// A share in another house's company is bought on the Exchange's Shares tab, and the tab lists the companies with shares on the float.
/// RNG-free.
/// </summary>
public static partial class LateSinks
{
    // ---------------------------------------------------------------- buying a world

    public const int YieldYears = 10, SoldRegard = 5, FriendlyAt = 20;

    /// <summary>What a world or station brings its holder a year, in the books' hundreds at the year's prices: its own line and its system's works.</summary>
    public static double YearYield(World w, Holding h, Economy? eco) => Math.Max(0, eco?.HoldingNet(w, h) ?? 0);

    /// <summary>The asking price of a world or station, in the books' hundreds: about <see cref="YieldYears"/> years of what it brings in, and
    /// never less than what it is worth in its holder's wealth.</summary>
    public static int Price(World w, Holding h, Economy? eco, HoldingCatalog? cat) =>
        Math.Max(Patronage.Worth(h, cat), (int)Math.Ceiling(YieldYears * YearYield(w, h, eco) - 1e-9));

    /// <summary>Years until what it brings in has paid its price back, or 0 where it brings in nothing.</summary>
    public static int Payback(World w, Holding h, Economy? eco, HoldingCatalog? cat) { double y = YearYield(w, h, eco); return y <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(Price(w, h, eco, cat) / y - 1e-9)); }

    /// <summary>Why a house would sell: short of coin, or its head thinks well of the buyer; null when it would not.</summary>
    public static string? WhySell(World w, House seller, House buyer, Economy? eco)
    {
        if (eco != null && seller.Treasury.Credits < NpcPurse.Reserve(w, seller, eco, null)) return "it is short of coin";
        int regard = DealingsSystem.RegardOf(w, seller, buyer);
        return regard >= FriendlyAt ? $"its head thinks {regard:+0;−0;0} of you" : null;
    }

    /// <summary>The worlds and stations other houses would sell this house: from each house at peace with it that holds two worlds or more
    /// and would sell, its least peopled world (never the capital, never its seat) and its stations.</summary>
    public static List<(House seller, Holding h, string why)> ForSale(World w, House buyer, Economy? eco) =>
        Diagnostics.ReadCache.Get("late_for_sale:" + buyer.Id + ":" + (eco != null), () => ForSaleNow(w, buyer, eco));   // each house's reserve is a ledger: once a render
    private static List<(House seller, Holding h, string why)> ForSaleNow(World w, House buyer, Economy? eco)
    {
        var list = new List<(House, Holding, string)>(); string capital = w.Galaxy?.Capital ?? "";
        foreach (var s in TheHouses.Of(w).Where(s => s.Id != buyer.Id && !w.AtWar(s.Id, buyer.Id) && !FeudSystem.Between(w, s.Id, buyer.Id) && s.Bloc != RegionSystem.FreeholdsBloc && Economy.HeadOf(w, s) != null).OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            var worlds = w.HoldingsOf(s.Id).Where(h => h.IsPlanet).ToList(); if (worlds.Count < 2) continue;
            if (WhySell(w, s, buyer, eco) is not { } why) continue;
            var seat = WarLedger.SeatOf(w, s.Id);
            if (worlds.Where(h => h.SystemId != capital && h.Id != seat?.Id && !h.InRebellion && !w.Sieges.ContainsKey(h.Id)).OrderBy(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault() is { } world) list.Add((s, world, why));
            foreach (var st in w.HoldingsOf(s.Id).Where(h => !h.IsPlanet && !h.IsClaim && !w.Sieges.ContainsKey(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal)) list.Add((s, st, why));
        }
        return list;
    }

    public static string? BuyRefusal(World w, Character? me, Holding? h, Economy? eco, HoldingCatalog? cat)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house buys a world in its name";
        if (h == null || ForSale(w, mine, eco).All(x => x.h.Id != h.Id)) return "it is not for sale";
        int price = Price(w, h, eco, cat);
        return mine.Treasury.Credits >= price ? null : $"needs {Money.Credits(price)} and the house has {Money.Held(mine.Treasury)}";
    }
    /// <summary>The sale in words: price, what it brings in, the payback, and what the seller's head thinks of it.</summary>
    public static string BuySays(World w, House seller, Holding h, Economy? eco, HoldingCatalog? cat)
    {
        int price = Price(w, h, eco, cat), back = Payback(w, h, eco, cat); double y = YearYield(w, h, eco);
        return $"{h.Name} of {seller.Name} for {Money.Credits(price)}: it brings in about {Money.Credits((int)Math.Round(y))} a year, so it pays its price back in {(back > 0 ? Counted.Years(back) : "no time you can count, as it brings in nothing")}."
            + $" {Economy.HeadOf(w, seller)?.Name ?? "Its head"} thinks {SoldRegard} the better of you for a fair price. What is built on it and in its system goes with it; you name its governor.";
    }
    public static void Buy(World w, House buyer, House seller, Holding h, int price)
    {
        buyer.Treasury.Credits -= price; seller.Treasury.Credits += price;
        string oldGovernor = h.GovernorId; h.FormerOwnerId = seller.Id; h.OwnerId = buyer.Id; h.GovernorId = ""; Vacancies.Taken(w, h, oldGovernor);
        h.HeldUnderId = ""; h.HeldUnderUntil = 0; w.HoldingsChanged(); w.ProvincesChanged();
        if (Economy.HeadOf(w, seller) is { } sh && Economy.HeadOf(w, buyer) is { } bh) RegardBook.Move(w, sh.Id, bh.Id, SoldRegard, RegardBook.Trade);
        w.WorldCounters[BoughtKey] = w.Counter(BoughtKey) + 1;
        w.Log($"{buyer.Name} bought {h.Name} of {seller.Name} for {Money.Credits(price)}.");
        if (buyer.Id == w.Protagonist?.HouseId) w.Tell("good", $"{h.Name} is yours, bought of {seller.Name} for {Money.Credits(price)}.{(h.IsPlanet ? " Name a governor of your house for it." : "")}", "galaxy:" + h.SystemId, h.Id);
    }
    public const string BoughtKey = "worlds_bought";

    // ---------------------------------------------------------------- endowing the Republic

    public const string Small = "small", Middle = "middle", Great = "great";
    public static readonly string[] Sizes = { Small, Middle, Great };
    public const int EndowYears = 5;
    /// <summary>A size's price (the books' hundreds), legitimacy, weight in the Senate for <see cref="EndowYears"/> years, and the estates' (or the emperor's) regard.</summary>
    public static (int price, int legitimacy, int weight, int regard) Endowment(string size) => size switch
    {
        Small => (30, 2, 0, 5),
        Middle => (80, 4, 1, 10),
        Great => (200, 8, 2, 15),
        _ => (0, 0, 0, 0)
    };
    /// <summary>The one on the throne, in a word: "the Empress", "the Emperor", or "the throne" while it stands empty.</summary>
    public static string Sovereign(World w) => ImperialCourt.Monarch(w) is { } m ? "the " + Pronoun.Monarch(m) : "the throne";
    public static string EndowName(World w, string size) => w.IsImperium
        ? size switch { Small => "a gift of games to the throne", Middle => "a library for the throne", _ => ImperialCourt.Monarch(w) is { } m ? $"a public work in the {Pronoun.Monarch(m)}'s name" : "a public work in the throne's name" }
        : size switch { Small => "games for the people of the capital", Middle => "a library for the Reach", _ => "a public work at the capital" };
    public static string EndowKey(string houseId) => "endowed:" + houseId;
    public static string EndowWeightKey(string houseId) => "endowed_weight:" + houseId;
    public static string EndowUntilKey(string houseId) => "endowed_until:" + houseId;
    /// <summary>The weight in the Senate an endowment still gives a house.</summary>
    public static int Weight(World w, string houseId) => w.Counter(EndowUntilKey(houseId)) >= w.Turn ? w.Counter(EndowWeightKey(houseId)) : 0;

    public static string? EndowRefusal(World w, Character? me, string size, PolicyCatalog? policies)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house gives in its name";
        if (!Sizes.Contains(size)) return "not a gift that is offered";
        if (w.IsImperium && ThroneSystem.Emperor(w) is { } emp && emp.Id == mine.Id) return "the throne is yours: there is no one above you to give to";
        if (w.Counter(EndowKey(mine.Id)) == w.Turn) return "your house has given this year already";
        int price = Endowment(size).price;
        return mine.Treasury.Credits >= price ? null : $"needs {Money.Credits(price)} and the house has {Money.Held(mine.Treasury)}";
    }
    public static string EndowSays(World w, string size)
    {
        var (price, legit, weight, regard) = Endowment(size); string name = EndowName(w, size);
        return $"{char.ToUpperInvariant(name[0]) + name[1..]}, for {Money.Credits(price)}: legitimacy +{legit}"
            + (weight > 0 ? $", weight in the Senate +{weight} for {Counted.Years(EndowYears)}" : "")
            + (w.IsImperium ? $", and {(ImperialCourt.Monarch(w) is { } m ? ImperialCourt.StyledThen(w, m) : "the throne")} thinks {regard} the better of you." : $", and every estate thinks {regard} the better of your laws, wearing off a little a year.")
            + " One gift a year, of whichever size.";   // the three sizes share the year's one gift (round 3: "Each gift says 'Once a year'")
    }
    public static void Endow(World w, House mine, string size, PolicyCatalog? policies)
    {
        var (price, legit, weight, regard) = Endowment(size); string name = EndowName(w, size);
        mine.Treasury.Credits -= price; w.WorldCounters[EndowKey(mine.Id)] = w.Turn;
        LegitimacyBook.Move(w, mine, legit, LegitimacyBook.Senate, w.IsImperium ? "A gift to the throne" : "An endowment of the Reach");
        if (weight > 0) { w.WorldCounters[EndowWeightKey(mine.Id)] = Math.Max(Weight(w, mine.Id), weight); w.WorldCounters[EndowUntilKey(mine.Id)] = w.Turn + EndowYears; }
        if (w.IsImperium) { if (ThroneSystem.Emperor(w) is { } emp && Economy.HeadOf(w, emp) is { } e && Economy.HeadOf(w, mine) is { } me) RegardBook.Move(w, e.Id, me.Id, regard, RegardBook.Throne); }
        else foreach (var e in policies?.Estates ?? Array.Empty<EstateDef>()) { string key = "estate_offset:" + e.Id; w.WorldCounters[key] = Math.Clamp(w.Counter(key) + regard, -100, 100); }
        w.WorldCounters[EndowedCounter] = w.Counter(EndowedCounter) + price;
        w.Log($"{mine.Name} paid for {name}, {Money.Credits(price)}.");
    }
    public const string EndowedCounter = "endowed_in_all";

    // ---------------------------------------------------------------- lending to the Senate

    public const int LoanFace = 50, LoanPct = 5, LoanYears = 6, LoansMost = 4, PurseLow = 20;
    /// <summary>The crisis that has the chair borrowing, in words, or null: the Exchange crashed, the chair at war with a house, or the
    /// Reach's purse nearly empty. A war abroad is the war bonds' (<see cref="CompanySystem.BondRefusal"/>).</summary>
    public static string? Crisis(World w)
    {
        var chair = RegionSystem.CapitalHolder(w); if (chair == null) return null;
        if (w.WorldFlags.Contains(CompanySystem.CrashFlag)) return "the Exchange has crashed";
        if (w.Wars.FirstOrDefault(x => x.Involves(chair.Id)) is { } war) return $"{chair.Name}, which holds the chair, is at war with {w.House(war.HouseA == chair.Id ? war.HouseB : war.HouseA)?.Name ?? "a house"}";
        if (chair.Treasury.Credits < PurseLow) return $"the Reach's purse holds {Money.Held(chair.Treasury)}";
        return null;
    }
    public static int SenateLoans(World w, string houseId) => w.Bonds.Count(b => b.HolderId == houseId && b.NationId.Length == 0);
    public static string? LendRefusal(World w, Character? me)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house lends in its name";
        var chair = RegionSystem.CapitalHolder(w); if (chair == null) return "no house holds the chair to borrow";
        if (chair.Id == mine.Id) return "the chair does not lend to itself";
        if (w.AtWar(chair.Id, mine.Id)) return $"you are at war with {chair.Name}, which holds the chair";
        if (Crisis(w) == null) return "the Reach borrows only in a crisis at home: a crash, the chair at war with a house, or its purse nearly empty";
        if (SenateLoans(w, mine.Id) >= LoansMost) return $"no house may lend the Reach more than {LoansMost} times over";
        return mine.Treasury.Credits >= LoanFace ? null : $"needs {Money.Credits(LoanFace)} and the house has {Money.Held(mine.Treasury)}";
    }
    public static string LendSays(World w) =>
        $"Lend the Reach {Money.Credits(LoanFace)}{(Crisis(w) is { } why ? $", as {why}" : "")}: it pays {LoanPct} in the hundred a year ({Money.Credits(LoanFace * LoanPct / 100)}) from its treasury, "
        + $"and repays the sum in {Counted.Years(LoanYears)}. It is listed under what is owed to you. A Reach that cannot pay it back in full defaults, and the Exchange remembers.";
    public static void Lend(World w, House mine)
    {
        var chair = RegionSystem.CapitalHolder(w)!; int k = w.Counter(CompanySystem.BondsSoldCounter) + 1; w.WorldCounters[CompanySystem.BondsSoldCounter] = k;
        mine.Treasury.Credits -= LoanFace; chair.Treasury.Credits += LoanFace;
        w.Bonds.Add(new Bond { Id = $"bond_{k}", HolderId = mine.Id, NationId = "", Face = LoanFace, YieldPct = LoanPct, Bought = w.Turn });
        w.Log($"{mine.Name} lent the Reach {Money.Credits(LoanFace)} at {LoanPct}% a year for {Counted.Years(LoanYears)}.");
    }
    /// <summary>Is a bond a loan to the Senate in a crisis, still running its term (it is repaid when the term is out, not when a war ends)?</summary>
    public static bool Running(World w, Bond b) => b.NationId.Length == 0 && w.Turn < b.Bought + LoanYears;

    // ---------------------------------------------------------------- renewing a world

    public const int RenewBy = 10, RenewMost = 3;
    public static string RenewedKey(string holdingId) => "renewed:" + holdingId;
    public static string FloorKey(string holdingId) => "renewed_floor:" + holdingId;
    /// <summary>How many times a world has been renewed, and the prosperity it never falls below.</summary>
    public static int Renewed(World w, string holdingId) => w.Counter(RenewedKey(holdingId));
    public static int Floor(World w, string holdingId) => w.Counter(FloorKey(holdingId));
    /// <summary>What the next renewal of a world costs, in the books' hundreds: dearer each time.</summary>
    public static int RenewCost(World w, Holding h) => 50 + 30 * Renewed(w, h.Id);
    public static string? RenewRefusal(World w, Character? me, Holding? h)
    {
        var mine = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || mine == null) return "no house";
        if (Economy.HeadOf(w, mine)?.Id != me.Id) return "only the head of a house renews its worlds";
        if (h == null || !h.IsPlanet || h.OwnerId != mine.Id) return "choose one of your worlds";
        if (h.InRebellion) return "it is in revolt";
        if (w.Sieges.ContainsKey(h.Id)) return "it is besieged";
        if (Renewed(w, h.Id) >= RenewMost) return $"it has been renewed {Counted.Times(RenewMost)} already";
        if (h.Prosperity >= 100) return "it is as prosperous as a world can be";
        int cost = RenewCost(w, h);
        return mine.Treasury.Credits >= cost ? null : $"needs {Money.Credits(cost)} and the house has {Money.Held(mine.Treasury)}";
    }
    public static string RenewSays(World w, Holding h)
    {
        int to = Math.Min(100, h.Prosperity + RenewBy);
        return $"A great work of renewal on {h.Name}: its roads, harbours and water raised anew, for {Money.Credits(RenewCost(w, h))}. Its prosperity goes from {h.Prosperity} to {to} at once,"
            + $" and never falls below {Math.Max(to, Floor(w, h.Id))} again, whoever holds it. A world may be renewed {Counted.Times(RenewMost)}, each dearer than the last.";
    }
    public static void Renew(World w, House mine, Holding h)
    {
        int cost = RenewCost(w, h); mine.Treasury.Credits -= cost;
        h.Prosperity = Math.Min(100, h.Prosperity + RenewBy);
        w.WorldCounters[RenewedKey(h.Id)] = Renewed(w, h.Id) + 1; w.WorldCounters[FloorKey(h.Id)] = Math.Max(Floor(w, h.Id), h.Prosperity);
        w.Log($"{mine.Name} renewed {h.Name} for {Money.Credits(cost)}: its prosperity rose to {h.Prosperity}, and stayed.");
    }
    /// <summary>As each year opens: a renewed world's prosperity is held at what the renewal raised it to, and a house with a hall
    /// at what the hall holds its legitimacy to.</summary>
    public static void Year(World w)
    {
        HallYear(w);
        foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal))
            if (Floor(w, h.Id) is > 0 and var floor && h.Prosperity < floor) h.Prosperity = floor;
    }
}
