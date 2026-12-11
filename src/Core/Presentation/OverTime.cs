using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One line or band of a chart: a name, its colour, and one value a year (null where there is none). An area is stacked on
/// the areas before it; a dashed line is drawn over them.</summary>
public sealed record ChartLine(string Key, string Name, string Color, IReadOnlyList<double?> Values, bool Area = false, bool Dashed = false);
/// <summary>A stretch of years shaded on a chart (a war), with what it was.</summary>
public sealed record ChartBand(int From, int To, string Label);
/// <summary>A year marked on a chart's foot (one of your own big orders).</summary>
public sealed record ChartMark(int Year, string Label);
/// <summary>A chart over the years (docs/ECONOMY_MARKET.md, "Over time"). <see cref="Years"/> are the years drawn, oldest first; the last
/// is this year, drawn from the figures as they stand now (so the chart's last point is the figure on the page) when <see cref="Live"/>.
/// <see cref="Notes"/> is a line for each year, for its tooltip. <see cref="Money"/> values are in the books' hundreds.</summary>
public sealed record ChartData(IReadOnlyList<int> Years, IReadOnlyList<ChartLine> Lines, IReadOnlyList<ChartBand> Bands, IReadOnlyList<ChartMark> Marks,
    IReadOnlyList<string> Notes, string Unit, bool Money, bool Live = true, bool Stacked = false)
{
    public bool Empty => Years.Count == 0 || Lines.All(l => l.Values.All(v => v == null));
}

/// <summary>
/// The charts over time (docs/ECONOMY_MARKET.md, "Over time"; the persona playtest: "There is no price chart, no treasury or income
/// history, no breakdown of income by source over time. The game clearly has the data; it never draws it."): read from the saga's books
/// (<see cref="Annals"/>), with this year added from the figures as they stand, and the Reach's wars as bands. Read only.
/// </summary>
public static class OverTime
{
    // one fixed order of colours for whatever a chart tells apart (validated for the dark window against colour blindness), and gold for yours
    public static readonly string[] Palette = { "#338ced", "#e76624", "#00a888", "#d28e05", "#e24d8b", "#0aac23", "#9887ef" };
    public const string Yours = "#f0c661", Ink = "#ece4d0", Muted = "#9ba1ab", Loss = "#eb6263";
    public static string GoodColor(MarketCatalog m, string good) { int i = m.Goods.ToList().FindIndex(g => g.Id == good); return i < 0 ? Muted : Palette[i % Palette.Length]; }

    /// <summary>The years a chart of these lines covers: from the first kept to this year.</summary>
    private static List<int> YearsOf(World w, IEnumerable<YearLine?> lines)
    {
        int from = lines.Where(l => l != null && l.V.Count > 0).Select(l => l!.From).DefaultIfEmpty(w.Turn).Min();
        from = Math.Max(1, Math.Min(from, w.Turn));
        return Enumerable.Range(from, Math.Max(1, w.Turn - from + 1)).ToList();
    }
    private static List<double?> Values(List<int> years, YearLine? line, double now, double scale = 1, World? w = null)
        => years.Select(y => y == years[^1] && (w == null || y == w.Turn) ? now : line?.At(y) is int v ? v * scale : (double?)null).ToList();

    /// <summary>The Reach's wars over these years, each stretch of war years one band: kept years, and this year as it stands.</summary>
    public static List<ChartBand> Wars(World w, IReadOnlyList<int> years, NationCatalog? nations = null)
    {
        var bands = new List<ChartBand>(); if (years.Count == 0) return bands;
        string? At(int y) => y == w.Turn ? (AnnalsSystem.WarNames(w, y, nations) is { Count: > 0 } now ? string.Join("; ", now) : null) : w.Annals.Wars.TryGetValue(y, out var s) ? s : null;
        int? start = null; var names = new List<string>();
        foreach (var y in years.Append(years[^1] + 1))
        {
            var here = y <= years[^1] ? At(y) : null;
            if (here != null) { start ??= y; foreach (var n in here.Split("; ")) if (!names.Contains(n)) names.Add(n); continue; }
            if (start != null) { bands.Add(new ChartBand(start.Value, y - 1, WarLabel(start.Value, y - 1, names))); start = null; names.Clear(); }
        }
        return bands;
    }
    private static string WarLabel(int from, int to, List<string> names)
    {
        string when = from == to ? $"Year {from}" : $"Years {from} to {to}";
        string what = names.Count <= 3 ? string.Join("; ", names) : string.Join("; ", names.Take(3)) + $"; and {Counted.Of(names.Count - 3, "war")} more";
        return $"{when}: {(names.Count == 1 ? "a war" : Counted.Of(names.Count, "war"))}. {what}";
    }

    // ---------------------------------------------------------------- the Exchange: a good over time

    /// <summary>A good's price for the whole game, in the books' hundreds a unit, with the wars, your big orders marked, and why it moved
    /// each year. The last point is this year's price, as the goods table shows it.</summary>
    public static ChartData Price(World w, ContentDatabase c, string good)
    {
        var a = w.Annals; var d = c.Market.Good(good); var g = w.Market?.Good(good); string mine = w.Protagonist?.HouseId ?? "";
        var line = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Price)); var years = YearsOf(w, new[] { line });
        double now = d == null ? 0 : MarketSystem.PriceOf(w, c.Market, good);
        var prices = Values(years, line, now, 1.0 / Money.PerUnit, w);
        var notes = years.Select(y => y == w.Turn ? Capital(g?.Cause ?? "") : a.Notes.TryGetValue(good, out var n) && n.TryGetValue(y, out var s) ? Capital(s) : "").ToList();
        var marks = new List<ChartMark>(); var orders = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Order)); var stocks = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Stock));
        foreach (var y in years)
        {
            int order = y == w.Turn ? w.Counter(MarketSystem.BuyKey(y, mine, good)) - w.Counter(MarketSystem.SellKey(y, mine, good)) : orders?.At(y) ?? 0;
            int stock = y == w.Turn ? (int)(g?.Stock ?? 0) : stocks?.At(y) ?? 0;
            if (Math.Abs(order) >= Math.Max(3, stock / 10)) marks.Add(new ChartMark(y, order > 0 ? $"You bought {order} in year {y}" : $"You sold {-order} in year {y}"));
        }
        return new ChartData(years, new[] { new ChartLine("price", d?.Name ?? good, GoodColor(c.Market, good), prices) }, Wars(w, years, c.Nations), marks, notes, "credits a unit", true);
    }

    /// <summary>The merchants' stock of a good and what your house held of it, a figure a year; the last is now.</summary>
    public static ChartData Stores(World w, ContentDatabase c, string good)
    {
        var a = w.Annals; var g = w.Market?.Good(good); var house = w.House(w.Protagonist?.HouseId ?? "");
        var stock = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Stock)); var held = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Held)); var years = YearsOf(w, new[] { stock, held });
        var lines = new List<ChartLine>
        {
            new("stock", "The merchants' stock", Muted, Values(years, stock, Math.Floor(g?.Stock ?? 0), 1, w), Dashed: true),
            new("held", "Your house holds", Yours, Values(years, held, house?.Treasury.Get(good) ?? 0, 1, w))
        };
        var used = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Used)); var made = a.Line(AnnalsSystem.Good(good, AnnalsSystem.Made));
        var notes = years.Select(y => y == w.Turn ? $"The Reach brings up {Math.Round(g?.LastProduction ?? 0)} a year and uses {Math.Round(g?.LastConsumption ?? 0)}." : made?.At(y) is int m && used?.At(y) is int u ? $"The Reach brought up {m} and used {u}." : "").ToList();
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), notes, "units", false);
    }

    /// <summary>Several goods' prices against their usual price (100 is usual), so goods of every price share one axis.</summary>
    public static ChartData Compare(World w, ContentDatabase c, IEnumerable<string> goods)
    {
        var a = w.Annals; var ids = goods.Where(x => c.Market.Good(x) != null).ToList();
        var years = YearsOf(w, ids.Select(x => a.Line(AnnalsSystem.Good(x, AnnalsSystem.Price))));
        var lines = ids.Select(x =>
        {
            var d = c.Market.Good(x)!; var line = a.Line(AnnalsSystem.Good(x, AnnalsSystem.Price));
            return new ChartLine(x, d.Name, GoodColor(c.Market, x), Values(years, line, 100 * MarketSystem.PriceOf(w, c.Market, x) / d.Base, 100.0 / Money.PerUnit / d.Base, w));
        }).ToList();
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), years.Select(_ => "").ToList(), "in the hundred of its usual price", false);
    }

    // ---------------------------------------------------------------- the House: the ledger over time

    /// <summary>The treasury as each year ended, to the credit, and the head's own purse; the last point is now, as the top bar shows it.</summary>
    public static ChartData Treasury(World w, ContentDatabase c)
    {
        var a = w.Annals; var p = w.Protagonist; var house = w.House(p?.HouseId ?? ""); string id = house?.Id ?? "";
        var t = a.Line(AnnalsSystem.House(id, AnnalsSystem.Treasury)); var purse = a.Line(AnnalsSystem.House(id, AnnalsSystem.Purse)); var years = YearsOf(w, new[] { t, purse });
        var lines = new List<ChartLine>
        {
            new("treasury", "The treasury", Yours, Values(years, t, (house?.Treasury.Total ?? 0) / (double)Money.PerUnit, 1.0 / Money.PerUnit, w)),
            new("purse", "Your own purse", Palette[0], Values(years, purse, p?.Purse ?? 0, 1, w))
        };
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), years.Select(y => y == w.Turn ? "Now, as the top bar shows it." : $"As year {y} ended.").ToList(), "credits", true);
    }

    /// <summary>What the house took in each year by source (worlds, claims, ventures, trade, offices, tribute, the rest), each line of its
    /// ledger at that year's prices, stacked; and what it cost to keep, as a line. This year is the ledger as it stands: what the turn at
    /// the year's end will book. What it costs to keep is the ledger's lines that lose with the fleets and their fuel among them, as the
    /// Ledger's own lines have them (the persona loop, round 2, J-10: "'What it costs to keep 0' while the fleet cost 75").</summary>
    public static ChartData Income(World w, ContentDatabase c, Economy? economy, FleetSystem? fleets = null)
    {
        var a = w.Annals; var house = w.House(w.Protagonist?.HouseId ?? ""); string id = house?.Id ?? "";
        var keyed = AnnalsSystem.Groups.ToDictionary(g => g, g => a.Line(AnnalsSystem.House(id, AnnalsSystem.In(g)))); var costs = a.Line(AnnalsSystem.House(id, AnnalsSystem.Costs));
        var years = YearsOf(w, keyed.Values.Append(costs));
        var (income, cost, _) = house != null && economy != null ? AnnalsSystem.Sums(w, economy.Compute(w, house.Id, fleets).Lines) : (AnnalsSystem.Groups.ToDictionary(g => g, _ => 0), 0, new Dictionary<string, int>());
        income[AnnalsSystem.Offices] += w.Counter(AnnalsSystem.OfficesTally); income[AnnalsSystem.Tribute] += w.Counter(AnnalsSystem.TributeTally);
        var lines = new List<ChartLine>();
        for (int i = 0; i < AnnalsSystem.Groups.Length; i++)
        {
            string g = AnnalsSystem.Groups[i]; var vals = Values(years, keyed[g], income[g], 1, w);
            if (vals.All(v => v is null or 0)) continue;   // a source the house has never had is not drawn
            lines.Add(new ChartLine(g, Sentence(AnnalsSystem.GroupName(g)), Palette[i % Palette.Length], vals.Select(v => v ?? 0).Select(v => (double?)v).ToList(), Area: true));
        }
        lines.Add(new ChartLine("costs", "What it costs to keep", Loss, Values(years, costs, cost, 1, w), Dashed: true));
        var notes = years.Select(y => y == w.Turn ? "This year, as the ledger stands: what the turn at its end will book, at this year's prices." : $"Booked as year {y} turned, at that year's prices.").ToList();
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), notes, "credits a year", true, Stacked: true);
    }

    /// <summary>What the house's ledger brought up of each good each year (its claims, worlds and ventures), in units; this year as the ledger stands.</summary>
    public static ChartData Output(World w, ContentDatabase c, Economy? economy)
    {
        var a = w.Annals; var house = w.House(w.Protagonist?.HouseId ?? ""); string id = house?.Id ?? "";
        var goods = c.Market.Goods.Select(g => g.Id).Where(r => r != Resource.Credits).ToList();
        var keyed = goods.ToDictionary(r => r, r => a.Line(AnnalsSystem.House(id, AnnalsSystem.Out(r))));
        var years = YearsOf(w, keyed.Values);
        var (_, _, output) = house != null && economy != null ? AnnalsSystem.Sums(w, economy.Compute(w, house.Id).Lines) : (new Dictionary<string, int>(), 0, new Dictionary<string, int>());
        var lines = goods.Select(r => new ChartLine(r, c.Market.Good(r)?.Name ?? Resource.Label(r), GoodColor(c.Market, r), Values(years, keyed[r], output.GetValueOrDefault(r), 1, w)))
            .Where(l => l.Values.Any(v => v is > 0)).ToList();
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), years.Select(y => y == w.Turn ? "This year, as the ledger stands." : $"Brought up in year {y}.").ToList(), "units a year", false);
    }

    /// <summary>What the house was worth each year, part by part (credits, goods, land, what is built, ventures, paper, what it has lent),
    /// stacked, with its worth less its debts as a line; the last point is its worth now, as the Ledger gives it: to the single credit, the
    /// parts as <see cref="Wealth.PartsExact"/> has them (the persona loop, round 2, J-10: "9,087 header, 9,100 chart, 9,200 against the
    /// richest houses").</summary>
    public static ChartData Worth(World w, ContentDatabase c, Economy? economy)
    {
        var a = w.Annals; var house = w.House(w.Protagonist?.HouseId ?? ""); string id = house?.Id ?? "";
        var parts = house == null ? new Dictionary<string, double>() : Wealth.PartsExact(w, house, c.Holdings, c.Businesses, economy).GroupBy(x => AnnalsSystem.PartKey(x.what)).ToDictionary(x => x.Key, x => x.Sum(y => y.credits) / (double)Money.PerUnit);
        var keyed = AnnalsSystem.PartKeys.ToDictionary(k => k, k => a.Line(AnnalsSystem.House(id, AnnalsSystem.Part(k))));
        var years = YearsOf(w, keyed.Values);
        string[] stacked = { "credits", "goods", "land", "built", "ventures", "paper", "lent" };
        var lines = new List<ChartLine>();
        for (int i = 0; i < stacked.Length; i++)
        {
            var vals = Values(years, keyed[stacked[i]], Math.Max(0, parts.GetValueOrDefault(stacked[i])), 1, w).Select(v => (double?)Math.Max(0, v ?? 0)).ToList();
            if (vals.All(v => v is null or 0)) continue;
            lines.Add(new ChartLine(stacked[i], Sentence(AnnalsSystem.PartName(stacked[i])), Palette[i % Palette.Length], vals, Area: true));
        }
        // the rest (works half built, anything else) folds into one band; debts make the line of what it is worth in all fall below the stack
        var restKeys = new[] { "works", "other" };
        var rest = years.Select(y => (double?)restKeys.Sum(k => y == w.Turn ? Math.Max(0, parts.GetValueOrDefault(k)) : Math.Max(0, (double)(keyed[k]?.At(y) ?? 0)))).ToList();
        if (rest.Any(v => v > 0)) lines.Add(new ChartLine("rest", "Works half built, and the rest", Palette[stacked.Length % Palette.Length], rest, Area: true));
        var all = years.Select(y => (double?)AnnalsSystem.PartKeys.Sum(k => y == w.Turn ? parts.GetValueOrDefault(k) : (double)(keyed[k]?.At(y) ?? 0))).ToList();
        lines.Add(new ChartLine("worth", "Worth in all, less debts", Ink, all, Dashed: true));
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), years.Select(y => y == w.Turn ? "Now: the house's worth as the Ledger gives it." : $"As year {y} ended.").ToList(), "credits", true, Stacked: true);
    }

    /// <summary>Your house's own worth now, to the single credit, and its rank with the others' as the year opened: the one figure the
    /// Ledger's header, its table, the worth chart and this chart all give (J-10).</summary>
    public static (long Exact, int Rank) WorthNow(World w, ContentDatabase c, Economy? economy)
    {
        var house = w.House(w.Protagonist?.HouseId ?? ""); if (house == null) return (0, 0);
        long exact = Wealth.Exact(w, house, c.Holdings, c.Businesses, economy);
        return (exact, Wealth.RankNow(w, house.Id, exact));
    }

    /// <summary>Your house's wealth against the richest other houses', each year; this year as the Ledger's table ranks them: your own
    /// worth as it stands now, to the single credit, and the others' as the year opened (<see cref="WorthNow"/>).</summary>
    public static ChartData Ranking(World w, ContentDatabase c, int others = 3, Economy? economy = null)
    {
        var a = w.Annals; string mine = w.Protagonist?.HouseId ?? ""; var (exact, rankNow) = WorthNow(w, c, economy);
        var rivals = TheHouses.Of(w).Where(h => h.Id != mine).OrderByDescending(h => h.Wealth).ThenBy(h => h.Id, StringComparer.Ordinal).Take(others).ToList();
        var houses = new[] { w.House(mine) }.Where(h => h != null).Select(h => h!).Concat(rivals).ToList();
        var years = YearsOf(w, houses.Select(h => a.Line(AnnalsSystem.House(h.Id, AnnalsSystem.WealthKey))));
        var lines = houses.Select(h => new ChartLine(h.Id, h.Id == mine ? "Your house" : h.Name, h.Id == mine ? Yours : h.AccentColor, Values(years, a.Line(AnnalsSystem.House(h.Id, AnnalsSystem.WealthKey)), h.Id == mine ? exact / (double)Money.PerUnit : h.Wealth, 1, w))).ToList();
        var rank = a.Line(AnnalsSystem.House(mine, AnnalsSystem.Rank));
        var notes = years.Select(y => y == w.Turn ? $"As the table ranks them: your house is {Ordinal(rankNow)} of {TheHouses.Count(w)}." : rank?.At(y) is int r ? $"Your house was {Counted.Richest(r)} as year {y} ended." : "").ToList();
        return new ChartData(years, lines, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), notes, "credits", true);
    }

    /// <summary>One figure of the house's standing each year (seats in the Senate, legitimacy, the war score); the last is now.</summary>
    public static ChartData Standing(World w, ContentDatabase c, string what, double now)
    {
        var a = w.Annals; string id = w.Protagonist?.HouseId ?? ""; var line = a.Line(AnnalsSystem.House(id, what)); var years = YearsOf(w, new[] { line });
        string name = what switch { AnnalsSystem.Seats => "Seats in the Senate", AnnalsSystem.Legitimacy => "Legitimacy", _ => "War score" };
        string unit = what switch { AnnalsSystem.Seats => "seats", AnnalsSystem.Legitimacy => "legitimacy", _ => "your lead in your wars" };
        var color = what switch { AnnalsSystem.Seats => Palette[0], AnnalsSystem.Legitimacy => Yours, _ => Palette[1] };
        return new ChartData(years, new[] { new ChartLine(what, name, color, Values(years, line, now, 1, w)) }, Wars(w, years, c.Nations), Array.Empty<ChartMark>(),
            years.Select(y => y == w.Turn ? "Now." : $"As year {y} ended.").ToList(), unit, false);
    }

    /// <summary>The war score as the charts count it: your lead in each of your house's wars, added up (nought at peace).</summary>
    public static int WarScoreNow(World w) { string id = w.Protagonist?.HouseId ?? ""; return w.Wars.Where(x => x.Involves(id)).Sum(x => x.Lead(id)); }

    // ---------------------------------------------------------------- the Exchange: a company over time

    /// <summary>A company's share price by year, from its books (or its recent prices, for a company older than its books), in the books'
    /// hundreds a share; the last point is its price now.</summary>
    public static ChartData SharePrice(World w, ContentDatabase c, Company co)
    {
        List<int> years; List<double?> vals;
        if (co.Accounts.Count > 0)
        {
            int from = co.Accounts[0].Year; years = Enumerable.Range(from, Math.Max(1, w.Turn - from + 1)).ToList();
            var by = co.Accounts.GroupBy(x => x.Year).ToDictionary(x => x.Key, x => x.Last());
            vals = years.Select(y => y == w.Turn ? co.Price : by.TryGetValue(y, out var r) ? r.Price / (double)Money.PerUnit : (double?)null).ToList();
        }
        else
        {
            int n = Math.Max(1, co.History.Count); years = Enumerable.Range(Math.Max(1, w.Turn - n + 1), Math.Min(n, w.Turn)).ToList();
            var hist = co.History.Skip(Math.Max(0, co.History.Count - years.Count)).ToList();
            vals = years.Select((y, i) => (double?)(i < hist.Count ? hist[i] : co.Price)).ToList(); if (vals.Count > 0) vals[^1] = co.Price;
        }
        var notes = years.Select(y => y == w.Turn ? Capital(co.Cause) : co.Accounts.LastOrDefault(x => x.Year == y) is { } r ? $"Earned {Money.Show(r.Earnings)}, paid out {Money.Show(r.Dividend)}, kept {Money.Show(r.Cash)} in cash." : "").ToList();
        return new ChartData(years, new[] { new ChartLine("price", co.Name, Palette[0], vals) }, Wars(w, years, c.Nations), Array.Empty<ChartMark>(), notes, "credits a share", true);
    }

    private static string Sentence(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..] + (s.EndsWith('.') ? "" : ".");
    public static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
