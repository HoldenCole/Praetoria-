using Praetoria.Core.Diagnostics;
using Praetoria.Core.State;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The year's turn besides, broken into its lines (docs/QOL_PLAYTEST.md, the map's playtest: last year's accounts said "the year's turn
/// besides +1,675" and nothing of what it was). As the year turns, the player's treasury is read before and after each part of the turn
/// (the household and the court, the other houses, the Senate, the fleets, the building sites and the rest), and what the top bar foretold
/// is laid against the part that pays it (the standing ledger against the year's income, the shares of what is building against the
/// building sites, the tutors against schooling, and so on). Each line of the turn besides is a part's change less what was foretold of
/// it; what fell outside every part is the last line, so the lines add up to the turn besides to the single credit.
/// <para>One ledger (docs/MONEY.md, "One ledger", the Paradox player's P1): each thing the top bar foretells is booked in a part of its
/// own (<see cref="Foretold"/>: the standing ledger, the fleets' keep, the standing orders, the shares of the works, the household's keep,
/// the tutors, the allowances and the seat, a relative's own earnings), so what the year booked of it can be laid beside what was
/// foretold of it, item by item (<see cref="Items"/>). Where the system that pays one of them does other things in the same step (the
/// household's step also pays the court's wages), the payment is a named block of its own ("book:keep"), told to the watch inside the
/// step's block.</para>
/// <para>The parts are the turn's own named blocks (<see cref="Perf.Time"/>), told to a watch while one is set: no line of the turn is
/// changed to do it. Credits only, in single credits. The counters are written over, never removed (see
/// <see cref="YearInBrief.ForetoldAtKey"/>).</para>
/// </summary>
public static partial class TurnStages
{
    /// <summary>The parts of the turn, in the order they are said, with the words for each. The first <see cref="Foretold"/> are what the
    /// top bar foretells; the rest are what no forecast sees.</summary>
    public static readonly (string key, string says, string what)[] Parts =
    {
        ("income", "The standing ledger", "What the worlds, ventures, charters and the loan brought or took when the year turned, against what the standing ledger said as you ended the year. Each line that came out otherwise is named with why: a law, a war, an embargo, a world won or lost, a venture enlarged."),
        ("upkeep", "The fleets' keep", "What the fleets cost as the year turned, against what the standing ledger said as you ended the year. Each fleet that cost otherwise is named with why: a hull lost or launched, a fleet laid up or recommissioned, a law on their keep."),
        ("orders", "Your standing orders on the Exchange", "What your standing orders bought and sold at the turn of the year, against what the top bar said they would: prices that moved, a treasury that could not pay for all of it."),
        ("sites", "Building sites", "The year's shares of what is being built, against what the top bar said: a site that stalled or started again, one finished or abandoned."),
        ("keep", "The household's keep, stipends and wages", "The keep of those taken in, the stipends of the council and the wages of the court, against what the top bar said: one taken in or gone, a post filled or left, a keep the treasury could not pay."),
        ("tutors", "Tutors", "What the tutors were paid, against what the top bar said: a tutor engaged or let go."),
        ("allowances", "Allowances and your seat", "The allowances to the family and the keep of your seat, against what the top bar said: one come of age, married out or dead, or an allowance the treasury could not pay."),
        ("holders", "A relative's own venture", "A relative's own venture's earnings paid over to them, against what the top bar said."),
        ("stakes", "Founders' stakes", "What the house paid those of its people who founded its ventures, their share of what each earns, against what the top bar said."),
        ("steward", "Your steward's works", "What the steward began or enlarged at the turn of the year, against what the top bar said they meant to: a treasury that moved before they came to it, a work begun by your own hand first."),
        ("household", "What your council did besides", "What the marshal bought for the fleets and what the council did that the top bar does not foretell, each named."),
        ("ambitions", "Your people's own pursuits", "What the people of the house did with what they want."),
        ("houses", "The other houses", "What the other houses did at the turn of the year that touched your treasury: a purchase, a payment, a sale."),
        ("senate", "The Senate, edicts and the law", "What the Senate's motions, the edicts and the law of single worlds took or gave."),
        ("offices", "Offices, commands and the courts", "Stipends and pay of office, commands, triumphs, charges, the courts' rulings and the magistrates."),
        ("life", "Lives, the throne and feuds", "Physicians, the throne's hold, emergency powers and blood between houses."),
        ("wealth", "Dealings between houses, and gifts", "Loans and trade deals between houses, and what your people gave the house from their own purses."),
        ("education", "Schooling", "What schooling cost besides the tutors."),
        ("family", "Marriages, births and deaths", "Dowries, weddings, funerals, inheritances and the family's own doings."),
        ("fleets", "Battles and raids", "Battles, conquests, raiders and the nations beyond the Reach."),
        ("market", "The market and the Exchange", "The year's prices, ventures' offers, the companies' dividends and their cash."),
        ("bonds", "War bonds repaid", "The war bonds the Reach repaid when its war abroad ended: the face of each, and a tenth over for a nation subdued."),
    };
    /// <summary>How many of <see cref="Parts"/>, from the first, are things the top bar foretells.</summary>
    public const int Foretold = 10;
    /// <summary>The part of the turn the steward's works are booked in.</summary>
    public const string StewardPart = "steward";
    public const string Rest = "rest";
    public const string RestSays = "Everything else at the turn", RestWhat = "What the turn did outside the parts above: the regions, the crisis, the year's own reports and the rest.";
    /// <summary>A named block inside a step that pays one thing the top bar foretells (docs/MONEY.md, "One ledger").</summary>
    public const string BookPrefix = "book:";

    /// <summary>The part of the turn a named block belongs to.</summary>
    public static string PartOf(string block) => block switch
    {
        "begin:_economy.Accrue" => "income",
        "begin:_fleets.Tick" => "upkeep",
        "end:orders" => "orders",
        "begin:ProjectSystem.Tick" or "end:sites" => "sites",
        "book:keep" or "book:wages" => "keep",
        "book:tutors" => "tutors",
        "book:allowances" or "book:seat" => "allowances",
        "book:holders" => "holders",
        "book:stakes" => "stakes",
        "book:steward" => StewardPart,
        "book:freepay" => "upkeep",
        "end:battles" => "fleets",
        "book:bonds" => "bonds",
        "end:household" => "household",
        "end:ambitions" => "ambitions",
        "end:npc" => "houses",
        "end:lapse" or "end:edicts" or "end:locallaw" or "end:senate" or "end:policy" => "senate",
        "end:service" or "end:caesar" or "end:charges" or "end:polities" or "end:ladder" or "end:opposition" => "offices",
        "end:life" or "end:throne" or "end:emergency" or "end:feud" => "life",
        "end:wealth" => "wealth",
        "end:education" => "education",
        "end:courtship" or "end:dynasty" or "end:family" or "end:disown" or "end:houses" => "family",
        "end:battles" or "begin:_fleets.ResolveBattles" or "begin:PirateSystem.AfterBattles" or "begin:_fleets.ResolveConquests" or "begin:_fleets.UpdateIntel" or "begin:_pirates.Tick" or "begin:_nations.BeforeBattles" or "begin:_nations.Tick" => "fleets",
        "begin:_market.Tick" or "begin:_companies.Tick" or "begin:_ventures.Tick" => "market",
        _ => Rest
    };

    private static string Key(string part) => "year_stage:" + part;
    private static string ForetoldKey(string part) => "year_stage_foretold:" + part;
    private static string LastKey(string part) => "year_last:stage:" + part;
    private static string LastForetoldKey(string part) => "year_last:stage_foretold:" + part;
    private static string UnpaidKey(string part) => "year_stage_unpaid:" + part;
    private static string LastUnpaidKey(string part) => "year_last:stage_unpaid:" + part;
    private const string AtKey = "year_stage_at", LastKeptKey = "year_last:stage:kept";

    private sealed class Watch { public World W = null!; public string HouseId = "", HeadId = ""; public long Last, LastPurse; public readonly List<string> Open = new(); }
    private static string PurseKey(string part) => "year_purse:" + part;
    private static string PurseForetoldKey(string part) => "year_purse_foretold:" + part;
    private static string LastPurseKey(string part) => "year_last:purse:" + part;
    private static string LastPurseForetoldKey(string part) => "year_last:purse_foretold:" + part;
    /// <summary>The keys of every part, the rest among them.</summary>
    public static IEnumerable<string> Keys => Parts.Select(p => p.key).Append(Rest);
    [ThreadStatic] private static Watch? _on;

    /// <summary>The part of the year ahead each of its outgoings is paid in: what goes out this year only in the building sites, the
    /// household's in the step that pays each.</summary>
    public static string ForetoldPartOf(string what) =>
        what.StartsWith("building ", StringComparison.Ordinal) || what.StartsWith("hastening ", StringComparison.Ordinal) || what.StartsWith("a gang hastening ", StringComparison.Ordinal) ? "sites"
        : what == "tutors" ? "tutors"
        : what == "the household's keep and stipends" || what == HouseholdKeepLead || what.StartsWith(StipendsLead, StringComparison.Ordinal) || what.StartsWith(CourtWagesLead, StringComparison.Ordinal) ? "keep"
        : what == "allowances to the family" || what.StartsWith("the keep of the ", StringComparison.Ordinal) ? "allowances"
        : what.StartsWith("the earnings of the ", StringComparison.Ordinal) ? "holders"
        : what.StartsWith(FounderStakeLead, StringComparison.Ordinal) ? "stakes"
        : what.StartsWith("the pay of ", StringComparison.Ordinal) ? "upkeep"
        : what.StartsWith(Systems.HouseholdSystem.StewardLead, StringComparison.Ordinal) ? StewardPart
        : Rest;

    /// <summary>How the household's keep, the council's stipends and the court's wages are named among the year's outgoings
    /// (<see cref="HouseAccounts.Keeps"/>): three lines, so the stipend of a post on the council card is the line the book shows (J-03).</summary>
    public const string HouseholdKeepLead = "the keep of those taken in", StipendsLead = "the stipends of the council", CourtWagesLead = "the wages of the court";
    /// <summary>How a founder's stake is named among the year's outgoings (<see cref="HouseAccounts.Keeps"/>).</summary>
    public const string FounderStakeLead = "the founder's stake in the ";

    /// <summary>What the year ahead foretells of each part, in single credits: the standing ledger's fleets and fuel in the fleets' keep and
    /// the rest of it in the year's income; what goes out beside it in the part that pays it; the orders in theirs. They add up to
    /// <see cref="YearAhead.Exact"/>.</summary>
    public static Dictionary<string, long> ForetoldOf(YearAhead ahead)
    {
        var by = new Dictionary<string, long>(StringComparer.Ordinal);
        void Lay(string part, long credits) { if (credits != 0) by[part] = by.GetValueOrDefault(part) + credits; }
        foreach (var l in ahead.Ledger.Lines) Lay(l.Kind is "fleet" or "fuel" ? "upkeep" : "income", (long)l.Delta.Credits * Money.PerUnit + l.Delta.Coin);
        // single credits the ledger keeps with no line of their own are the year's income's
        Lay("income", ahead.Ledger.Coin - ahead.Ledger.Lines.Sum(l => (long)l.Delta.Coin));
        foreach (var (what, cost) in ahead.Outgoings) Lay(ForetoldPartOf(what), -((long)cost.Credits * Money.PerUnit + cost.Coin));
        foreach (var (_, delta) in ahead.Orders) Lay("orders", (long)delta.Credits * Money.PerUnit + delta.Coin);
        return by;
    }

    /// <summary>Called as the head ends the year, after what the top bar foretold is kept: the year's parts begin at nought, what was
    /// foretold is laid against them, and the watch is set.</summary>
    public static void Begin(World w, YearAhead? ahead, Systems.Economy? economy = null, Systems.FleetSystem? fleets = null)
    {
        if (w.Protagonist == null || w.House(w.Protagonist.HouseId) == null) return;
        foreach (var (key, _, _) in Parts) { w.WorldCounters[Key(key)] = 0; w.WorldCounters[ForetoldKey(key)] = 0; w.WorldCounters[UnpaidKey(key)] = 0; }
        w.WorldCounters[Key(Rest)] = 0; w.WorldCounters[ForetoldKey(Rest)] = 0;
        foreach (var key in Keys) w.WorldCounters[PurseKey(key)] = 0;   // what the purse foretold of each part is kept by PurseBook.MarkActed, just before
        if (ahead != null) foreach (var (part, credits) in ForetoldOf(ahead)) w.WorldCounters[ForetoldKey(part)] = (int)Math.Clamp(credits, int.MinValue, int.MaxValue);
        // the book keeps last year's named sums while this year's are made; what the top bar foretold beside the standing ledger is
        // kept by name, so each item it foretold can say what was in it (docs/MONEY.md, "Every credit named")
        w.Book.RemoveAll(b => b.Turn < w.Turn - 1 || (b.Turn == w.Turn && b.Account != PurseForetold_ && b.Account != YearInBrief.AheadOpenAccount));
        w.WorldCounters[AtKey] = w.Turn;
        ForetellWho(w, w.House(w.Protagonist.HouseId)!);   // whom the allowances and the keep were foretold for, person by person
        if (ahead != null)
        {
            foreach (var (what, cost) in ahead.Outgoings) Keep(w, Foretold_, ForetoldPartOf(what), what, -((long)cost.Credits * Money.PerUnit + cost.Coin));
            foreach (var (what, delta) in ahead.Orders) Keep(w, Foretold_, "orders", what, (long)delta.Credits * Money.PerUnit + delta.Coin);
            // the standing ledger's own lines, each by name, and what each stood on, so the year can say which came out otherwise and why
            // (the persona loop, round 2, J-01: "split 'The standing ledger as the year turned' into what fell short, with amounts")
            BookCauses.Foretell(w, ahead.Ledger, economy, fleets);
        }
        Resume(w);
    }

    /// <summary>Something the top bar foretold that the treasury could not pay when the year came to it: an allowance, a keep, a tutor's
    /// fee, a share of a work that stalled, a relative's earnings paid over only in part. Told by the system that pays it, while the year
    /// is watched; the item says it (<see cref="Item.Unpaid"/>), so a shortfall is not taken for a forecast that was wrong.</summary>
    public static void Unpaid(World w, string part, Resources cost) => Unpaid(w, part, (long)cost.Credits * Money.PerUnit + cost.Coin);
    /// <inheritdoc cref="Unpaid(World, string, Resources)"/>
    public static void Unpaid(World w, string part, long credits)
    {
        if (credits <= 0 || _on is not { } on || !ReferenceEquals(on.W, w)) return;
        w.WorldCounters[UnpaidKey(part)] = (int)Math.Clamp(w.Counter(UnpaidKey(part)) + credits, int.MinValue, int.MaxValue);
    }

    /// <summary>The watch is set again (as the next year opens, the second half of the turn).</summary>
    public static void Resume(World w)
    {
        var house = w.Protagonist != null ? w.House(w.Protagonist.HouseId) : null;
        int at = w.WorldCounters.TryGetValue(AtKey, out int a) ? a : int.MinValue;
        if (house == null || (at != w.Turn && at != w.Turn - 1)) { _on = null; Perf.Watch = null; return; }
        _on = new Watch { W = w, HouseId = house.Id, Last = house.Treasury.Total, HeadId = w.ProtagonistId, LastPurse = w.Protagonist?.Purse ?? 0 };
        Perf.Watch = Told;
    }

    /// <summary>The watch is taken off (at the end of the first half of the turn); what moved since the last part is the rest's.</summary>
    public static void Pause(World w)
    {
        if (_on is { } on && ReferenceEquals(on.W, w)) Credit(on, Rest);
        _on = null; Perf.Watch = null;
    }

    /// <summary>Called as the year opens, before the year's accounts are kept: the watch is taken off and the parts are kept as last
    /// year's.</summary>
    public static void End(World w)
    {
        NameWho(w);
        Pause(w);
        bool kept = w.WorldCounters.ContainsKey(AtKey) && w.Counter(AtKey) == w.Turn - 1;
        foreach (var part in Parts.Select(p => p.key).Append(Rest))
        {
            w.WorldCounters[LastKey(part)] = kept ? w.Counter(Key(part)) : 0;
            w.WorldCounters[LastForetoldKey(part)] = kept ? w.Counter(ForetoldKey(part)) : 0;
            w.WorldCounters[LastUnpaidKey(part)] = kept ? w.Counter(UnpaidKey(part)) : 0;
            w.WorldCounters[LastPurseKey(part)] = kept ? w.Counter(PurseKey(part)) : 0;
            w.WorldCounters[LastPurseForetoldKey(part)] = kept ? w.Counter(PurseForetoldKey(part)) : 0;
        }
        w.WorldCounters[LastKeptKey] = kept ? 1 : 0;
    }

    /// <summary>A block opens or closes. A step's block is credited with what moved while it was open; a "book:" block inside it is
    /// credited with what moved inside it, and the step with the rest.</summary>
    private static void Told(string block, bool opens)
    {
        if (_on is not { } on) return;
        bool book = block.StartsWith(BookPrefix, StringComparison.Ordinal);
        if (opens)
        {
            if (on.Open.Count == 0) Credit(on, Rest);
            else if (book) Credit(on, Outer(on));
            on.Open.Add(block);
        }
        else if (on.Open.Count > 0)
        {
            on.Open.RemoveAt(on.Open.Count - 1);
            if (book) Credit(on, PartOf(block));
            else if (on.Open.Count == 0) Credit(on, PartOf(block));
        }
    }
    /// <summary>The part what moves now is credited to: the innermost "book:" block open, else the outermost step.</summary>
    private static string Outer(Watch on)
    {
        for (int i = on.Open.Count - 1; i >= 0; i--) if (on.Open[i].StartsWith(BookPrefix, StringComparison.Ordinal)) return PartOf(on.Open[i]);
        return PartOf(on.Open[0]);
    }
    private static void Credit(Watch on, string part)
    {
        var house = on.W.House(on.HouseId); if (house == null) return;
        long now = house.Treasury.Total, by = now - on.Last; on.Last = now;
        if (by != 0) on.W.WorldCounters[Key(part)] = (int)Math.Clamp(on.W.Counter(Key(part)) + by, int.MinValue, int.MaxValue);
        // the head's purse, part by part, as the treasury is (docs/MONEY.md, "One ledger": the purse with it)
        long purse = on.W.Char(on.HeadId)?.Purse ?? 0, pb = purse - on.LastPurse; on.LastPurse = purse;
        if (pb != 0) on.W.WorldCounters[PurseKey(part)] = (int)Math.Clamp(on.W.Counter(PurseKey(part)) + pb, int.MinValue, int.MaxValue);
    }

    // ---------------- every credit named (docs/MONEY.md, "Every credit named") ----------------

    public const string TreasuryAccount = "treasury", PurseAccount = "purse";
    private const string Foretold_ = "foretold", Did_ = "did";

    /// <summary>What was done in a part the top bar foretells, by name, as it was done, in single credits: "Lucia Varro began a Power Plant
    /// on Sorrow", −1,200. It is said beside the item (<see cref="Item.Did"/>) and moves no sum: the part's booking is the treasury's own.</summary>
    public static void Did(World w, House? house, string part, string what, long credits)
    {
        if (credits == 0 || house == null || _on is not { } on || !ReferenceEquals(on.W, w) || on.HouseId != house.Id) return;
        Keep(w, Did_, part, what, credits);
    }

    /// <summary>A sum the year's turn moves in a house's treasury that no forecast sees, named by the system that moves it as it moves it,
    /// in the books' hundreds: "By order of the court, from House Thalen", 10. Kept only for the player's house and only while the year's turn
    /// is watched; what the head does in the year is their own acts, and what the top bar foretold is laid against its item, so neither is
    /// named here. Last year's turn besides then opens into these lines and, for each part of the turn, what is left of it besides them.</summary>
    public static void Note(World w, House? house, string what, long units) => NoteExact(w, house, what, units * Money.PerUnit);
    /// <inheritdoc cref="Note(World, House?, string, long)"/>
    public static void NoteExact(World w, House? house, string what, long credits)
    {
        if (credits == 0 || house == null || _on is not { } on || !ReferenceEquals(on.W, w) || on.HouseId != house.Id) return;
        Keep(w, TreasuryAccount, on.Open.Count == 0 ? Rest : Outer(on), what, credits);
    }
    /// <summary>The same for the head's own purse, in the books' hundreds: "Left to you by Vera Serval", 9.</summary>
    public static void NotePurse(World w, Character? who, string what, long units)
    {
        if (units == 0 || who == null || _on is not { } on || !ReferenceEquals(on.W, w) || on.HeadId != who.Id) return;
        Keep(w, PurseAccount, on.Open.Count == 0 ? Rest : Outer(on), what, units);
    }
    /// <summary>Whether the year's turn of this house is being watched now: a system may skip naming what will not be kept.</summary>
    public static bool Watching(World w, string houseId) => _on is { } on && ReferenceEquals(on.W, w) && on.HouseId == houseId;
    private static void Keep(World w, string account, string part, string what, long by)
    {
        if (by == 0) return;
        int year = w.Counter(AtKey);
        var e = w.Book.FirstOrDefault(b => b.Turn == year && b.Account == account && b.Part == part && b.What == what);
        if (e != null) e.By += by; else w.Book.Add(new BookEntry { Turn = year, Account = account, Part = part, What = what, By = by });
    }
    /// <summary>Last year's named sums of an account, for one part or all.</summary>
    public static IReadOnlyList<BookEntry> Named(World w, string account, string? part = null) =>
        w.Book.Where(b => b.Turn == w.Turn - 1 && b.Account == account && b.By != 0 && (part == null || b.Part == part)).ToList();

    /// <summary>The lines of a turn besides: each named sum on its own, then each part's change less what was foretold of it and less what
    /// is named in it, the largest first; what fell outside every part last, so they add up to <paramref name="besides"/> to the unit.</summary>
    private static List<YearInBrief.AccountLine> Lines(World w, string account, long besides, Func<string, long> partBy)
    {
        var named = Named(w, account); var lines = new List<YearInBrief.AccountLine>();
        var items = account == TreasuryAccount ? Named(w, Item_) : Array.Empty<BookEntry>();
        for (int i = 0; i < Parts.Length + 1; i++)
        {
            var (key, says, what) = i < Parts.Length ? Parts[i] : (Rest, RestSays, RestWhat);
            var here = named.Where(b => b.Part == key).ToList();
            foreach (var n in here) lines.Add(new YearInBrief.AccountLine(n.What, n.By, $"{says}. {what}"));
            if (key == Rest) continue;
            long by = partBy(key) - here.Sum(n => n.By);
            if (by == 0) continue;
            // a part the top bar foretold is a difference, and says so: "The fleets cost less than foretold", never "The fleets' keep +200",
            // which reads as income (J-02); its parts are the things in it that came out otherwise, each with why (J-01)
            string label = i < Foretold ? DiffSays(key, by) : here.Count > 0 ? says + ", besides the lines named" : says;
            lines.Add(new YearInBrief.AccountLine(label, by, what) { Parts = PartsOf(items, key, by) });
        }
        lines = lines.OrderByDescending(l => Math.Abs(l.By)).ThenBy(l => l.What, StringComparer.Ordinal).ToList();
        long rest = besides - lines.Sum(l => l.By);
        if (rest != 0) lines.Add(new YearInBrief.AccountLine(RestSays, rest, RestWhat));
        return lines;
    }

    /// <summary>What the head's purse was foretold to take in as the year turned, part by part (<see cref="PurseBook.Ahead"/>): kept by
    /// PurseBook as the head ends the year.</summary>
    public static void ForetellPurse(World w, IEnumerable<PurseBook.Line> lines)
    {
        foreach (var key in Keys) w.WorldCounters[PurseForetoldKey(key)] = 0;
        int year = w.Turn; w.Book.RemoveAll(b => b.Turn == year && b.Account == PurseForetold_);
        foreach (var l in lines)
        {
            string part = l.Part.Length > 0 ? l.Part : Rest; w.WorldCounters[PurseForetoldKey(part)] = w.Counter(PurseForetoldKey(part)) + l.By;
            // by name, so the line that came out otherwise can be said (J-01); kept apart from the year's turn's own book, which is begun after
            if (w.Book.FirstOrDefault(b => b.Turn == year && b.Account == PurseForetold_ && b.What == l.What) is { } e) e.By += l.By;
            else w.Book.Add(new BookEntry { Turn = year, Account = PurseForetold_, Part = part, What = l.What, By = l.By });
        }
    }
    private const string PurseForetold_ = "purse_foretold";
    /// <summary>A line of the head's purse the year turned otherwise than foretold, named with why, in the books' hundreds: "The pay of your
    /// service, 600 not 500: you rose a step in the service as the year turned". Nothing where it came out as foretold, or was not foretold.</summary>
    public static void PurseAgainst(World w, Character head, string what, long now, Func<long, long, string> why)
    {
        if (_on is not { } on || !ReferenceEquals(on.W, w) || on.HeadId != head.Id) return;
        var e = w.Book.FirstOrDefault(b => b.Turn == w.Counter(AtKey) && b.Account == PurseForetold_ && b.What == what); long was = e?.By ?? 0;
        if (e == null || now == was) return;
        NotePurse(w, head, $"{Cap(what)}, {Money.Show((int)now)} not {Money.Show((int)was)}: {why(was, now)}", now - was);
    }
    /// <summary>Last year's turn besides of the head's purse, line by line, in the books' hundreds: what is named, and each part's change less
    /// what the purse was foretold of it; they add up to <paramref name="besides"/>. Empty when the year's parts were not kept.</summary>
    public static IReadOnlyList<YearInBrief.AccountLine> PurseBesides(World w, long besides)
    {
        if (w.Counter(LastKeptKey) != 1) return Array.Empty<YearInBrief.AccountLine>();
        return Lines(w, PurseAccount, besides, key => (long)w.Counter(LastPurseKey(key)) - w.Counter(LastPurseForetoldKey(key)));
    }

    /// <summary>Last year's turn besides, line by line (credits, to the single credit): each part's change less what the top bar foretold
    /// of it, the largest first, and what fell outside them last, so that they add up to <paramref name="besides"/>. Empty when the year
    /// was turned before the parts were kept (an older save).</summary>
    public static IReadOnlyList<YearInBrief.AccountLine> Besides(World w, long besides)
    {
        if (w.Counter(LastKeptKey) != 1) return Array.Empty<YearInBrief.AccountLine>();
        return Lines(w, TreasuryAccount, besides, key => (long)w.Counter(LastKey(key)) - w.Counter(LastForetoldKey(key)));
    }
    /// <summary>What fell outside every part of the turn last year and that nothing named (credits to the single credit for the treasury,
    /// hundreds for the purse): the gap the book's self-check names (<see cref="YearInBrief.Closes"/>).</summary>
    public static long Unplaced(World w, string account, long besides) =>
        (account == PurseAccount ? PurseBesides(w, besides) : Besides(w, besides)).Where(l => l.What == RestSays).Sum(l => l.By);

    /// <summary>One thing the top bar foretold, last year: what it was, what was foretold of it, what the year then booked of it, and what
    /// of it the treasury could not pay when the year came to it, in single credits.</summary>
    public sealed record Item(string Key, string Says, string What, long AsForetold, long AsBooked, long Unpaid = 0)
    {
        /// <summary>What the top bar foretold in it beside the standing ledger, by name: "the earnings of the Varro Trading Company, which
        /// are Vera Serval's own", −200. Empty for the standing ledger and the fleets, whose lines are the ledger's own.</summary>
        public IReadOnlyList<(string What, long By)> Foretold { get; init; } = Array.Empty<(string, long)>();
        /// <summary>What was done in it, by name, as the year did it (the steward's works): empty where the part says it all.</summary>
        public IReadOnlyList<(string What, long By)> Did { get; init; } = Array.Empty<(string, long)>();
        /// <summary>What in it came out otherwise than foretold, one line each with why, adding up to <see cref="Off"/> (the persona loop,
        /// round 2, J-01: "Put the same lines in the Ledger's 'What the top bar foretold' table"): "The Skimmer Fleet brought 420 less than
        /// foretold: the Senate's embargo began", −420. Empty when it was booked as foretold.</summary>
        public IReadOnlyList<YearInBrief.AccountLine> Changes { get; init; } = Array.Empty<YearInBrief.AccountLine>();
        /// <summary>What was booked beyond what was foretold (below nought: less came in, or more went out).</summary>
        public long Off => AsBooked - AsForetold;
        /// <summary>What the year changed of it besides what the treasury could not pay: a law, a world, a hull, one of the household.
        /// Nought when the year booked what was foretold, or all it could of it.</summary>
        public long Changed => Off - Unpaid;
    }
    /// <summary>Last year, item by item: each thing the top bar foretold as the head ended the year, and what the year booked of it
    /// (docs/MONEY.md, "One ledger"). Only the items that were foretold or booked; empty when the year was turned before they were kept.</summary>
    public static IReadOnlyList<Item> Items(World w)
    {
        if (w.Counter(LastKeptKey) != 1) return Array.Empty<Item>();
        var named = Named(w, Foretold_); var did = Named(w, Did_); var items = Named(w, Item_); var notes = Named(w, TreasuryAccount);
        return Parts.Take(Foretold).Select(p =>
            {
                var it = new Item(p.key, p.says, p.what, w.Counter(LastForetoldKey(p.key)), w.Counter(LastKey(p.key)), w.Counter(LastUnpaidKey(p.key)));
                // what was named in the part besides (a yard's share among the fleets' keep) is part of what it booked, and said as a change of its own
                var noted = notes.Where(n => n.Part == p.key).Select(n => new YearInBrief.AccountLine(Cap(n.What), n.By, "")).ToList();
                long off = it.AsBooked - it.AsForetold - noted.Sum(n => n.By);
                return it with { Foretold = named.Where(n => n.Part == p.key).Select(n => (n.What, n.By)).ToList(), Did = did.Where(n => n.Part == p.key).Select(n => (n.What, n.By)).ToList(),
                    Changes = (off != 0 ? PartsOf(items, p.key, off) : Array.Empty<YearInBrief.AccountLine>()).Concat(noted).ToList() };
            })
            .Where(i => i.AsForetold != 0 || i.AsBooked != 0).ToList();
    }
}
