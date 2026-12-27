using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Closes each year into the saga's books (<see cref="Annals"/>; docs/ECONOMY_MARKET.md, "Over time"), for the charts on the Exchange
/// and the House window's Ledger. As a year turns, before anything of the next is reckoned, it writes down where the year ended: each
/// good's price, the merchants' stock, what the player's house held and ordered of it, and why the price moved; every house's treasury
/// and wealth; the player's house's purse, wealth by part, seats, legitimacy, war score and rank; and the wars that stood. Once the year
/// is booked it adds what the player's house took in, by source, and what it brought up of each good. RNG-free: it reads, and writes only
/// the annals. A save keeps them, and a reloaded game writes the same figures.
/// </summary>
public static class AnnalsSystem
{
    // ---- the keys of the lines
    public static string Good(string good, string what) => $"g:{good}:{what}";
    public static string House(string houseId, string what) => $"h:{houseId}:{what}";
    public const string Price = "price", Stock = "stock", Held = "held", Order = "order", Made = "made", Used = "used";
    public const string Treasury = "treasury", WealthKey = "wealth", Purse = "purse", Seats = "seats", Legitimacy = "legit", WarScore = "war", Rank = "rank", Costs = "costs";
    public static string In(string group) => "in:" + group;
    public static string Out(string good) => "out:" + good;
    public static string Part(string part) => "w:" + part;
    /// <summary>Notes on why a price moved are kept this many years; the figures for the whole game.</summary>
    public const int NotesKept = 60;
    /// <summary>Tallies of money that reaches the player's house outside the ledger, since the books were last closed.</summary>
    public const string OfficesTally = "annals_in:offices", TributeTally = "annals_in:tribute";

    /// <summary>Where the player's income comes from, as the charts stack it: the ledger's kinds of line in six groups, and what costs.</summary>
    public const string Worlds = "worlds", Claims = "claims", Ventures = "ventures", Trade = "trade", Offices = "offices", Tribute = "tribute", Other = "other";
    public static readonly string[] Groups = { Worlds, Claims, Ventures, Trade, Offices, Tribute, Other };
    public static string GroupName(string group) => group switch
    {
        Worlds => "worlds and stations", Claims => "belt claims", Ventures => "ventures and dividends", Trade => "trade, tolls and interest",
        Offices => "offices", Tribute => "tribute", _ => "everything else"
    };
    /// <summary>The group a line of the ledger is counted under.</summary>
    public static string GroupOf(string kind) => kind switch
    {
        "world" or "station" or "province" or "work" or "court" or "rebellion" => Worlds,
        "claim" => Claims,
        "venture" or "dividend" or "charter" or Economy.CharterPaidKind => Ventures,
        "tolls" or "escort" or "interest" or "clients" or "hire" or HouseTradeSystem.LedgerKind or RoadSystem.LedgerKind => Trade,
        _ => Other
    };

    /// <summary>The parts of a house's worth, by the words <see cref="Systems.Wealth.Parts"/> gives them, as short keys.</summary>
    public static string PartKey(string what) =>
        what.StartsWith("credits") ? "credits" : what.StartsWith("goods") ? "goods" : what.StartsWith("worlds") ? "land" : what.StartsWith("what is built") ? "built"
        : what.StartsWith("ventures") ? "ventures" : what.StartsWith("works") ? "works" : what.StartsWith("shares") ? "paper" : what.StartsWith("lent") ? "lent"
        : what.StartsWith("owed") ? "owed" : what.StartsWith("the loan") ? "loan" : "other";
    public static readonly string[] PartKeys = { "credits", "goods", "land", "built", "ventures", "works", "paper", "lent", "owed", "loan", "other" };
    public static string PartName(string key) => key switch
    {
        "credits" => "credits", "goods" => "goods in store", "land" => "worlds and claims", "built" => "buildings", "ventures" => "ventures", "works" => "works half built",
        "paper" => "shares and bonds", "lent" => "lent to houses", "owed" => "owed to houses", "loan" => "the loan", _ => "other"
    };

    /// <summary>Close the year that has just ended into the books: called as the next begins, before its accrual. <paramref name="seats"/>
    /// counts a house's weight in the Senate.</summary>
    public static void Close(World w, ContentDatabase content, Economy? economy, Func<string, int>? seats = null)
    {
        int year = w.Turn - 1; if (year < 1 || w.InAcademy) return;
        w.Annals ??= new Annals(); var a = w.Annals; var market = content.Market; var holdings = content.Holdings; var ventures = content.Businesses;
        string mine = w.Protagonist?.HouseId ?? "";
        // the goods: the year's price (as the Exchange showed it all year), the merchants' stock and what the house held as the year ended
        if (w.Market != null)
            foreach (var d in market.Goods)
            {
                if (w.Market.Good(d.Id) is not { } g) continue;
                a.Put(Good(d.Id, Price), year, (int)Math.Round(g.Price * Money.PerUnit));
                a.Put(Good(d.Id, Stock), year, (int)Math.Floor(g.Stock));
                a.Put(Good(d.Id, Made), year, (int)Math.Round(g.LastProduction));
                a.Put(Good(d.Id, Used), year, (int)Math.Round(g.LastConsumption));
                if (w.House(mine) is { } h)
                {
                    a.Put(Good(d.Id, Held), year, h.Treasury.Get(d.Id));
                    a.Put(Good(d.Id, Order), year, w.Counter(MarketSystem.BuyKey(year, mine, d.Id)) - w.Counter(MarketSystem.SellKey(year, mine, d.Id)));
                }
                if (!a.Notes.TryGetValue(d.Id, out var notes)) a.Notes[d.Id] = notes = new Dictionary<int, string>();
                notes[year] = g.Cause;
                foreach (var old in notes.Keys.Where(y => y <= year - NotesKept).ToList()) notes.Remove(old);
            }
        // every house of the Reach: its treasury to the credit and its worth
        foreach (var h in TheHouses.Of(w))
        {
            a.Put(House(h.Id, Treasury), year, (int)Math.Clamp(h.Treasury.Total, int.MinValue, int.MaxValue));
            a.Put(House(h.Id, WealthKey), year, Systems.Wealth.Of(w, h, holdings, ventures, economy));
        }
        // the player's house in full
        if (w.House(mine) is { } me && w.Protagonist is { } p)
        {
            a.Put(House(mine, Purse), year, p.Purse);
            var parts = Systems.Wealth.Parts(w, me, holdings, ventures, economy).GroupBy(x => PartKey(x.what)).ToDictionary(x => x.Key, x => x.Sum(y => y.worth));
            foreach (var k in PartKeys) if (parts.ContainsKey(k) || a.Line(House(mine, Part(k))) != null) a.Put(House(mine, Part(k)), year, parts.GetValueOrDefault(k));
            if (seats != null) a.Put(House(mine, Seats), year, seats(mine));
            a.Put(House(mine, Legitimacy), year, me.Legitimacy);
            a.Put(House(mine, WarScore), year, w.Wars.Where(x => x.Involves(mine)).Sum(x => x.Lead(mine)));
            var ranked = TheHouses.Of(w).Select(h => (h.Id, worth: a.Line(House(h.Id, WealthKey))?.At(year) ?? h.Wealth)).OrderByDescending(x => x.worth).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
            a.Put(House(mine, Rank), year, ranked.FindIndex(x => x.Id == mine) + 1);
        }
        // the wars that stood as the year ended, and those that ended in it
        var wars = WarNames(w, year, content.Nations);
        if (wars.Count > 0) a.Wars[year] = string.Join("; ", wars); else a.Wars.Remove(year);
        a.Closed = year;
    }

    /// <summary>The Reach's wars in a year, by name: between its houses, and its own beyond it.</summary>
    public static List<string> WarNames(World w, int year, NationCatalog? nations = null)
    {
        string Name(string id, string kept) => w.House(id)?.Name ?? (kept.Length > 0 ? kept : id);
        var names = w.Wars.Where(x => x.Since <= year).Select(x => $"{Name(x.HouseA, x.NameA)} against {Name(x.HouseB, x.NameB)}")
            .Concat(w.PastWars.Where(x => x.EndedYear == year).Select(x => $"{Name(x.HouseA, x.NameA)} against {Name(x.HouseB, x.NameB)}"))
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        foreach (var n in w.Nations.Where(n => n.AtWar).OrderBy(n => n.Id, StringComparer.Ordinal)) names.Insert(0, $"the war with {nations?.Def(n.Id)?.Name ?? n.Id}");
        return names;
    }

    /// <summary>Once the year is booked: what the player's house took in by source (each line at that year's prices, in the books' hundreds),
    /// what it cost to keep, and what it brought up of each good. The money that reached it outside the ledger (an office's stipend, a
    /// nation's tribute) is tallied as it is paid and closed here.</summary>
    /// <remarks>The fleets and their fuel are billed as the year turns, just after this (FleetSystem.Tick): their lines are taken here as
    /// the bill will be, so what it cost to keep has them as the Ledger does (the persona loop, round 2, J-10).</remarks>
    public static void Booked(World w, Economy? economy, FleetSystem? fleets = null)
    {
        int year = w.Turn - 1; if (year < 1 || w.InAcademy || w.Annals == null) return;
        string mine = w.Protagonist?.HouseId ?? ""; if (w.House(mine) == null) return;
        var a = w.Annals; var lines = economy?.Booked is { } lg && economy.BookedTurn == w.Turn ? lg.Lines : (IReadOnlyList<LedgerLine>)Array.Empty<LedgerLine>();
        if (fleets != null) lines = lines.Concat(Economy.FleetLines(w, mine, fleets)).ToList();
        var (income, costs, output) = Sums(w, lines);
        income[Offices] += w.Counter(OfficesTally); income[Tribute] += w.Counter(TributeTally);
        w.WorldCounters.Remove(OfficesTally); w.WorldCounters.Remove(TributeTally);
        foreach (var gname in Groups) if (income[gname] != 0 || a.Line(House(mine, In(gname))) != null) a.Put(House(mine, In(gname)), year, income[gname]);
        a.Put(House(mine, Costs), year, costs);
        foreach (var r in Resource.All) if (r != Resource.Credits && (output.GetValueOrDefault(r) != 0 || a.Line(House(mine, Out(r))) != null)) a.Put(House(mine, Out(r)), year, output.GetValueOrDefault(r));
    }

    /// <summary>A ledger's lines summed as the charts draw them: income by group (each line's worth at this year's prices, where it is a
    /// gain), what costs (the lines that lose, as a positive sum), and each good's output (what the lines bring up of it, goods passed
    /// between houses aside).</summary>
    public static (Dictionary<string, int> income, int costs, Dictionary<string, int> output) Sums(World w, IEnumerable<LedgerLine> lines)
    {
        var income = Groups.ToDictionary(g => g, _ => 0); double cost = 0; var output = new Dictionary<string, int>();
        var worth = Groups.ToDictionary(g => g, _ => 0.0);
        foreach (var l in lines)
        {
            double v = Economy.WorthOf(w, l.Delta);
            if (v > 0) worth[GroupOf(l.Kind)] += v; else cost -= v;
            if (l.Kind == HouseTradeSystem.LedgerKind) continue;
            foreach (var r in Resource.All) if (r != Resource.Credits && l.Delta.Get(r) > 0) output[r] = output.GetValueOrDefault(r) + l.Delta.Get(r);
        }
        foreach (var g in Groups) income[g] = (int)Math.Round(worth[g]);
        return (income, (int)Math.Round(cost), output);
    }

    /// <summary>Tally money that reaches the player's house outside its ledger, for the charts' income by source.</summary>
    public static void Earned(World w, string houseId, string tally, int credits)
    {
        if (credits == 0 || houseId != w.Protagonist?.HouseId) return;
        w.WorldCounters[tally] = w.Counter(tally) + credits;
    }
}
