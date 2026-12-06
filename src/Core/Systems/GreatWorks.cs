using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Works that do more than yield (docs/BUILDINGS.md, "Works worth a great treasury"; the persona playtest: "nothing that returns better
/// than ten years", "nothing military to spend them on"). A work in works.json may carry an <see cref="WorkDef.Effect"/> and an
/// <see cref="WorkDef.Amount"/>; the house that holds the system's world has what it does:
/// <list type="bullet">
/// <item><b>house_bank</b>: lends to the houses of the Reach at <c>amount</c> in the hundred of what it cost, more the more houses are short
/// of coin or want a loan (<see cref="Borrowing"/>: a build, a war or a dowry that outruns their coin); in a year the Exchange crashes, one
/// bank in three fails (its borrowers default): a fifth of its capital is lost and it lends nothing for <see cref="BankFailYears"/> years.
/// Its card names who would borrow now and at what rate, and what it earned last year (the persona loop, round 2, L-09).</item>
/// <item><b>listed_exchange</b> (only at the capital, one in the Reach): a fee of <c>amount</c> in the hundred on all the Reach traded on
/// its goods exchange last year (what the merchants bought and sold, at the year's prices).</item>
/// <item><b>trade_hub</b> (a system of three lanes or more): narrows the holder's spread by <c>amount</c> points, and the lanes' trade
/// brings <see cref="HubTollPerLane"/> a lane a year.</item>
/// <item><b>muster</b>: the house's worlds may muster <c>amount</c> more men (the manpower cap, <see cref="Economy.MusterCap(World,string,HoldingCatalog?)"/>).</item>
/// <item><b>fortress</b>: the world's walls count <c>amount</c> in the hundred more against a storm (<see cref="FleetSystem.StormOdds"/>).</item>
/// <item><b>fleet_academy</b>: the house's fleets recover <c>amount</c> more readiness a year, and each of its admirals gains a point of
/// tactics a year up to <see cref="AcademyTacticsCap"/>.</item>
/// </list>
/// What the house holds is counted again as each year opens (a world taken takes its works with it) and when a work is finished.
/// RNG-free: a bank's failure is a hash of the year and the house.
/// </summary>
public static class GreatWorks
{
    public const string HouseBank = "house_bank", ListedExchange = "listed_exchange", TradeHub = "trade_hub", Muster = "muster", Fortress = "fortress", FleetAcademy = "fleet_academy";
    public const int BankFailYears = 2, BankFailOneIn = 3, BankLossPct = 20, AcademyTacticsCap = 8, HubLanes = 3, HubTollPerLane = 5, LeastSpread = 2;
    /// <summary>A house that wants coin: fewer than this many hundreds in its treasury.</summary>
    public const int ShortOfCoin = 30;
    public const string TradedKey = "reach_traded";
    public static string SpreadKey(string houseId) => "gw_spread:" + houseId;
    public static string MusterKey(string houseId) => "gw_muster:" + houseId;
    public static string ReadyKey(string houseId) => "gw_ready:" + houseId;
    public static string FortKey(string systemId) => "gw_fort:" + systemId;
    public static string FailedKey(string workId) => "gw_failed:" + workId;
    /// <summary>What a bank brought its house when the year's books were last done, and the year (for its card: L-09).</summary>
    public static string EarnedKey(string workId) => "gw_earned:" + workId;
    public static string EarnedTurnKey(string workId) => "gw_earned_turn:" + workId;

    /// <summary>The works with an effect that stand in systems whose world this house holds.</summary>
    public static IEnumerable<(BodyWork work, WorkDef def)> Of(World w, HoldingCatalog cat, string houseId) =>
        w.BodyWorks.Select(b => (b, d: cat.Work(b.DefId))).Where(x => x.d != null && x.d.Effect.Length > 0 && w.PlanetHolder(x.b.SystemId) == houseId)
            .OrderBy(x => x.b.Id, StringComparer.Ordinal).Select(x => (x.b, x.d!));

    // ---------------------------------------------------------------- what they bring a year

    /// <summary>The share of the Reach's houses short of coin or wanting a loan (<see cref="Borrowing.Borrowers"/>), which sets how much a
    /// bank can lend. With the other houses keeping a reserve (<see cref="NpcPurse"/>) few are short of coin; those that borrow are building,
    /// at war or paying a dowry.</summary>
    public static double Demand(World w)
    {
        var houses = TheHouses.Of(w).ToList(); if (houses.Count == 0) return 0.75;
        var want = Borrowing.Borrowers(w).Select(x => x.HouseId).ToHashSet();
        return 0.75 + 0.5 * houses.Count(h => h.Treasury.Credits < ShortOfCoin || want.Contains(h.Id)) / (double)houses.Count;
    }
    /// <summary>Who would borrow of a bank now, the largest first: the houses that want a loan, none at war with the bank's holder, each at
    /// the rate it bears as the law allows the lender (<see cref="DealingsSystem.OfferRate"/>).</summary>
    public static List<(LoanWant want, int rate)> Borrowers(World w, string holderId) =>
        Borrowing.Borrowers(w, holderId).Select(x => (x, w.House(x.HouseId) is { } h ? DealingsSystem.OfferRate(w, holderId, h) : 0)).Where(x => x.Item2 > 0).ToList();
    /// <summary>Who would borrow now, in words: "House Pike would borrow 3,000 to finish its shipyard, at 20 in the hundred; and 2 more".</summary>
    public static string BorrowersSay(World w, string holderId, int most = 2)
    {
        var list = Borrowers(w, holderId); if (list.Count == 0) return "no house wants a loan now: none is building past its coin, at war or owing a dowry";
        string named = string.Join("; ", list.Take(most).Select(x => $"{Borrowing.Says(x.want)}, at {x.rate} in the hundred"));
        return list.Count > most ? $"{named}; and {Counted.Of(list.Count - most, "house")} more" : named;
    }
    /// <summary>A bank's books are done: what it brought the house this year is kept for its card (called by the economy).</summary>
    public static void Booked(World w, HoldingCatalog cat, string houseId)
    {
        foreach (var (b, d) in Of(w, cat, houseId).Where(x => x.def.Effect == HouseBank).ToList())
        { w.WorldCounters[EarnedKey(b.Id)] = Expected(w, d, b.SystemId, b.Id); w.WorldCounters[EarnedTurnKey(b.Id)] = w.Turn; }
    }
    /// <summary>What a bank earned when the books were last done, and the year; (0, 0) before its first year.</summary>
    public static (int credits, int year) Earned(World w, string workId) => (w.Counter(EarnedKey(workId)), w.Counter(EarnedTurnKey(workId)));
    /// <summary>A standing bank's card: what it earns now, what it earned last year, and who would borrow of it now and at what rate.</summary>
    public static string BankSays(World w, WorkDef d, BodyWork b)
    {
        string holder = w.PlanetHolder(b.SystemId) ?? ""; var (earned, year) = Earned(w, b.Id);
        string now = w.Counter(FailedKey(b.Id)) >= w.Turn ? $"its borrowers defaulted in the crash, and it lends nothing until year {w.Counter(FailedKey(b.Id)) + 1}" : $"about {Money.Credits(Expected(w, d, b.SystemId, b.Id))} a year now";
        return $"Lends to houses at {d.Amount} in the hundred of its cost: {now}"
            + (year > 0 ? $"; it earned {Money.Credits(earned)} in year {year}" : "; it has not yet done a year's lending")
            + $". Would borrow now: {BorrowersSay(w, holder)}.";
    }
    /// <summary>The value of all the Reach traded on its exchanges last year, in the books' hundreds (kept as the market is reckoned).</summary>
    public static int Traded(World w) => w.Counter(TradedKey);
    /// <summary>What a work's effect brings a year in credits (hundreds), where it stands or would stand.</summary>
    public static int Expected(World w, WorkDef d, string systemId, string workId = "")
    {
        switch (d.Effect)
        {
            case HouseBank:
                if (workId.Length > 0 && w.Counter(FailedKey(workId)) >= w.Turn) return 0;
                return (int)Math.Round(d.Cost.Credits * d.Amount / 100.0 * Demand(w));
            case ListedExchange: return (int)Math.Round(Traded(w) * d.Amount / 100.0);
            case TradeHub: return HubTollPerLane * (w.Galaxy?.Neighbors(systemId).Count() ?? 0);
            default: return 0;
        }
    }
    /// <summary>The lines a house's ledger books for its works' effects (their own yield and keep are the system's works' lines).</summary>
    public static IEnumerable<(string source, string kind, Resources delta)> Lines(World w, HoldingCatalog cat, string houseId)
    {
        foreach (var (b, d) in Of(w, cat, houseId))
        {
            int v = Expected(w, d, b.SystemId, b.Id); if (v == 0) continue;
            string src = d.Effect switch { HouseBank => $"{d.Name}: interest on its loans to houses", ListedExchange => $"{d.Name}: its fee on the Reach's trade", _ => $"{d.Name}: the lanes' trade" };
            yield return (src, d.Effect == HouseBank ? "interest" : "tolls", new Resources { Credits = v });
        }
    }

    /// <summary>A work's own refusal, beyond the slots and the coin: an exchange only at the capital, a hub only where lanes meet.</summary>
    public static string? Refusal(World w, WorkDef d, string systemId) => d.Effect switch
    {
        ListedExchange when w.Galaxy?.Capital != systemId => "only at the capital",
        TradeHub when (w.Galaxy?.Neighbors(systemId).Count() ?? 0) < HubLanes => $"needs a system where {HubLanes} lanes meet",
        _ => null
    };

    // ---------------------------------------------------------------- what they change

    /// <summary>Count again what the house's works do: called as each year opens, and when a work is finished.</summary>
    public static void Refresh(World w, HoldingCatalog cat)
    {
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith("gw_spread:") || k.StartsWith("gw_muster:") || k.StartsWith("gw_ready:") || k.StartsWith("gw_fort:")).ToList()) w.WorldCounters.Remove(k);
        foreach (var b in w.BodyWorks.OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            var d = cat.Work(b.DefId); if (d == null || d.Effect.Length == 0) continue; string holder = w.PlanetHolder(b.SystemId) ?? ""; if (holder.Length == 0) continue;
            Apply(w, d, holder, b.SystemId);
        }
    }
    private static void Apply(World w, WorkDef d, string houseId, string systemId)
    {
        void Most(string key, int v) { if (v > w.Counter(key)) w.WorldCounters[key] = v; }
        switch (d.Effect)
        {
            case TradeHub: Most(SpreadKey(houseId), d.Amount); break;
            case Muster: w.WorldCounters[MusterKey(houseId)] = w.Counter(MusterKey(houseId)) + d.Amount; break;
            case FleetAcademy: Most(ReadyKey(houseId), d.Amount); break;
            case Fortress: Most(FortKey(systemId), d.Amount); break;
        }
    }
    /// <summary>A work is finished: what it does is the house's at once.</summary>
    public static void Raised(World w, WorkDef d, string houseId, string systemId) { if (d.Effect.Length > 0) Apply(w, d, houseId, systemId); }

    public static int SpreadCut(World w, string houseId) => w.Counter(SpreadKey(houseId));
    public static int MusterBonus(World w, string houseId) => w.Counter(MusterKey(houseId));
    public static int Readiness(World w, string houseId) => w.Counter(ReadyKey(houseId));
    public static int FortressPct(World w, string systemId) => w.Counter(FortKey(systemId));

    /// <summary>As each year opens: count again what the works do; an academy's admirals learn; in a crash, a bank may fail.</summary>
    public static void Year(World w, HoldingCatalog cat)
    {
        Refresh(w, cat);
        LateSinks.Year(w);   // a renewed world is held at what its renewal raised it to (L-07)
        foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId.Length > 0 && Readiness(w, f.OwnerId) > 0).OrderBy(f => f.Id, StringComparer.Ordinal))
            if (w.Char(f.AdmiralId) is { Alive: true } adm && adm.Skill("tactics") < AcademyTacticsCap) adm.Skills["tactics"] = adm.Skill("tactics") + 1;
        if (!w.WorldFlags.Contains(CompanySystem.CrashFlag)) return;
        foreach (var b in w.BodyWorks.OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            var d = cat.Work(b.DefId); if (d?.Effect != HouseBank || w.Counter(FailedKey(b.Id)) >= w.Turn) continue;
            var house = w.House(w.PlanetHolder(b.SystemId) ?? ""); if (house == null) continue;
            uint h = 2166136261; foreach (var ch in $"{b.Id}:fail:{w.Turn}") h = (h ^ ch) * 16777619;
            if (h % BankFailOneIn != 0) continue;
            int loss = d.Cost.Credits * BankLossPct / 100;
            house.Treasury.Credits -= loss; w.WorldCounters[FailedKey(b.Id)] = w.Turn + BankFailYears - 1;
            w.Log($"In the crash the borrowers of {house.Name}'s {Counted.Bare(d.Name)} default: it loses {Money.Credits(loss)} and lends nothing for {BankFailYears} years.");
            if (house.Id == w.Protagonist?.HouseId) w.Tell("bad", $"The crash: your {Counted.Bare(d.Name)}'s borrowers default. It loses {Money.Credits(loss)}, and lends nothing for {BankFailYears} years.", "house:ledger");
        }
    }

    /// <summary>What a work with an effect does, as a figure for its card.</summary>
    public static string Says(World w, WorkDef d, string systemId)
    {
        switch (d.Effect)
        {
            case HouseBank: return $"lends to houses at {d.Amount}% of its cost: about {Money.Credits(Expected(w, d, systemId))} a year now; would borrow now: {BorrowersSay(w, w.Protagonist?.HouseId ?? "", 1)}; one in {BankFailOneIn} fails in a crash, losing {BankLossPct}% and {BankFailYears} years";
            case ListedExchange: return $"a {d.Amount}% fee on all the Reach trades: {Money.Credits(Expected(w, d, systemId))} a year on last year's trade";
            case TradeHub: return $"your spread {d.Amount} points narrower; the lanes' trade {Money.Credits(Expected(w, d, systemId))} a year";
            case Muster: return $"the manpower your worlds may muster +{d.Amount}";
            case Fortress:
            {
                int before = StormChance(2, 0), after = StormChance(2, d.Amount);
                return $"its walls count {d.Amount}% more: ten hulls at full readiness after two years of siege carry it {after}% of the time, not {before}%";
            }
            case FleetAcademy: return $"your fleets recover {d.Amount} more readiness a year; your admirals gain a point of tactics a year, up to {AcademyTacticsCap}";
            default: return "";
        }
    }
    /// <summary>The storm odds of ten hulls at full readiness against so many years of walls, counted this much more.</summary>
    public static int StormChance(int walls, int fortPct)
    {
        double attack = 10, guard = FleetSystem.StormWallWeight * Math.Max(1, walls) * (1 + fortPct / 100.0);
        return Math.Clamp((int)Math.Round(100 * attack / (attack + guard)), FleetSystem.StormMin, FleetSystem.StormMax);
    }
}
