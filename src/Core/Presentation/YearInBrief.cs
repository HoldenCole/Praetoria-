using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One line of the year in brief: what kind of thing it was, how it should be read ("good", "warn", "info"), the line, and
/// the window that shows it. <see cref="Grave"/> is how bad the news is (0 for anything that is not among the worst of the year):
/// the gravest lines stand first, in the red band (<see cref="YearInBrief.Worst"/>). <see cref="Bold"/> sets a line forward (the house's own motion, a vote about it);
/// <see cref="Part"/> gathers lines under a small heading of their own within the section ("The votes", "The count").</summary>
public sealed record BriefLine(string Kind, string Tone, string Text, string Target, string PersonId = "", int Grave = 0, bool Bold = false, string Part = "");

/// <summary>
/// The year in brief (docs/PLAYTHROUGH.md, Medium: "births, deaths, marriages, wars declared and ended, suits and fines, elections,
/// what was finished, money in and out"). Read at the start of a year, it says what the year before did to the player's house, in
/// one place, each line opening where it can be looked at. Nothing here is new: it gathers what the world already wrote down
/// (what the house was told, the battles, the rulings, the count, the weddings, and where the treasury stood). Read only.
/// </summary>
public static partial class YearInBrief
{
    public const string Family = "The family", War = "War", Courts = "The courts", Senate = "The Senate", Works = "Works and worlds", Money = "Money", Other = "Besides",
        People = "The people";
    /// <summary>The sections in order. The people beyond the house (a death that touches you, a slight, who leads a house now) stand after the
    /// Senate, not under Besides (the persona loop, round 2, B-01 and B-16).</summary>
    public static readonly string[] Order = { Family, War, Senate, People, Courts, Works, Money, Other };
    /// <summary>Where the treasury stood when the year opened, and how it moved over the year: kept by the turn so the brief can say so.</summary>
    public static string OpenKey(string resource) => "year_open:" + resource;
    public static string DeltaKey(string resource) => "year_delta:" + resource;
    /// <summary>Where a good stood when the head ended the year (after their own acts, before the year turned), and what the standing ledger brought.</summary>
    public static string ActedKey(string resource) => "year_acted:" + resource;
    public static string LedgerKey(string resource) => "year_ledger:" + resource;
    /// <summary>What the top bar's small figure said the turn would bring, as the head ended the year (<see cref="YearAhead"/>).</summary>
    public static string ForetoldKey(string resource) => "year_foretold:" + resource;
    /// <summary>The year the forecast was last kept in (as its head ended it), and whether last year's accounts have it: a counter is
    /// written over and never removed, so a world saved in the middle of a year and loaded keeps its counters in the same order as the
    /// one that was never closed (the save is the same to the last character).</summary>
    public const string ForetoldAtKey = "year_foretold_at";
    public static string LastKey(string part, string resource) => $"year_last:{part}:{resource}";

    /// <summary>The year ahead as the year opened, as the brief printed it: kept, so the brief opened again later in the year says what it
    /// said then, not the live figure (the persona loop, round 2, J-09). The year it was kept in, its sum to the single credit, and its lines.</summary>
    public const string AheadOpenAtKey = "year_ahead_open_at", AheadOpenKey = "year_ahead_open", AheadOpenAccount = "ahead_open";
    /// <summary>Called as the year opens, once the turn is done: the year ahead the top bar shows now, kept for the brief.</summary>
    public static void KeepAhead(World w, YearAhead? ahead)
    {
        w.Book.RemoveAll(b => b.Account == AheadOpenAccount);
        w.WorldCounters[AheadOpenAtKey] = ahead != null ? w.Turn : -1;
        w.WorldCounters[AheadOpenKey] = ahead != null ? (int)Math.Clamp(ahead.Exact, int.MinValue, int.MaxValue) : 0;
        if (ahead != null) foreach (var l in ahead.Lines(Resource.Credits)) w.Book.Add(new BookEntry { Turn = w.Turn, Account = AheadOpenAccount, Part = l.Kind, What = l.What, By = l.Exact });
    }
    /// <summary>The year ahead as this year opened (credits to the single credit), and its lines, the largest first; null where it was not
    /// kept (an older save, or the year was not opened by the turn).</summary>
    public static (long Exact, IReadOnlyList<(string What, long By)> Lines)? AheadAtOpening(World w)
    {
        if (!w.WorldCounters.TryGetValue(AheadOpenAtKey, out int at) || at != w.Turn) return null;
        var lines = w.Book.Where(b => b.Account == AheadOpenAccount && b.Turn == w.Turn).OrderByDescending(b => Math.Abs(b.By)).ThenBy(b => b.What, StringComparer.Ordinal).Select(b => (b.What, b.By)).ToList();
        return (w.Counter(AheadOpenKey), lines);
    }

    /// <summary>What the steward means to begin with the year ahead, for the brief beside its figure (round 4, the newcomer, C13: "the year
    /// ahead before anything you did in it: −3,700", and the steward's 5,000 only in the top bar's tooltip): "Of it, your steward means to
    /// begin Patronage Office on Castrum Garrison: −10,000, its second share as the year turns with it." Null when the steward begins nothing.</summary>
    public static string? StewardMeans(IEnumerable<(string What, long By)> lines)
    {
        var all = lines.ToList(); var means = all.Where(l => l.What.StartsWith(HouseholdSystem.StewardLead, StringComparison.Ordinal)).ToList();
        if (means.Count == 0) return null;
        var second = all.Where(l => l.What.EndsWith(HouseholdSystem.SecondShareTail, StringComparison.Ordinal)).ToList();
        long by = means.Sum(l => l.By) + second.Sum(l => l.By);
        string what = SenateSystem.AndList(means.Select(l => l.What[HouseholdSystem.StewardLead.Length..]).ToList());
        return $"Of it, your steward means to {what}: {Praetoria.Core.Money.SignedExact(by)}{(second.Count > 0 ? (means.Count == 1 ? ", its second share as the year turns with it" : ", the second shares as the year turns with them") : "")}.";
    }

    /// <summary>Called as the head ends the year: where each counted good stands now their own acts are done (the odd coin beside the
    /// hundreds), and what the top bar says the turn of the year will add or take (<paramref name="ahead"/>: what it foretold).</summary>
    public static void MarkActed(World w, YearAhead? ahead = null)
    {
        var house = w.Protagonist != null ? w.House(w.Protagonist.HouseId) : null; if (house == null) return;
        foreach (var r in Counted)
        {
            w.WorldCounters[ActedKey(r)] = house.Treasury.Get(r);
            if (ahead != null) w.WorldCounters[ForetoldKey(r)] = ahead.Net.Get(r);
        }
        w.WorldCounters[ActedKey(Resource.Coin)] = house.Treasury.Coin;
        // the single credits of the forecast beside its hundreds (docs/MONEY.md, "One ledger"): what the year books is to the credit
        if (ahead != null) w.WorldCounters[ForetoldKey(Resource.Coin)] = (int)Math.Clamp(ahead.Exact - (long)ahead.Net.Credits * Praetoria.Core.Money.PerUnit, int.MinValue, int.MaxValue);
        w.WorldCounters[ForetoldAtKey] = ahead != null ? w.Turn : -1;
    }

    /// <summary>One part of last year's accounts for a good: what it was, by how much (credits to the single credit, a good in units),
    /// and what is in it.</summary>
    public sealed record AccountLine(string What, long By, string Says)
    {
        /// <summary>What is in it, each with why, adding up to it (the persona loop, round 2, J-01): the lines of the standing ledger that came
        /// out otherwise than foretold, the fleets that cost otherwise, a site that stalled. Empty where the line says it all.</summary>
        public IReadOnlyList<AccountLine> Parts { get; init; } = Array.Empty<AccountLine>();
    }
    /// <summary>Last year's accounts for a good: where it opened and closed the year (credits to the single credit, as the treasury is
    /// shown), and the three parts that add up to the change. <see cref="Foretold"/> is false for a year whose turn was played before the
    /// top bar's forecast was kept: its second part is then what the standing ledger brought.</summary>
    public sealed record YearAccounts(string Resource, long Open, long Close, IReadOnlyList<AccountLine> Lines, bool Foretold)
    {
        public long Change => Close - Open;
        /// <summary>The three parts: your own acts, the year's turn as the top bar foretold it, the year's turn besides.</summary>
        public long Acts => Lines[0].By;
        public long AsForetold => Lines[1].By;
        public long Besides => Lines[2].By;
    }
    /// <summary>The names of the three parts, as the year in brief and the House window's ledger both say them, and what is in each.</summary>
    public const string OwnActs = "Your own acts", AsTheBarSaid = "The year's turn as the top bar foretold it", TurnBesides = "The year's turn besides";
    public const string OwnActsSays = "What you bought, sold, built, gave, bribed and answered reports with, while the year was yours.";
    public const string AsTheBarSaidSays = "The small figure in the top bar as you ended the year: the standing ledger (worlds, ventures, fleets and their fuel, the loan's instalment), what the household takes each year (tutors, allowances, the household's keep) and what went out that year only (the share of what is being built).";
    public const string TurnBesidesSays = "What the turn of the year took or gave that no forecast sees: fines and damages, dowries, tribute, the court's wages, the steward's and the marshal's spending, what relatives were paid of their own, yields and prices that moved, a world won or lost.";

    /// <summary>Last year's accounts for a good (docs/PLAYTHROUGH.md, Medium: "last year's accounts in the ledger, one-off lines included,
    /// so that the change in the treasury adds up"; docs/STEAM_REVIEW.md 8: "say which year a change belongs to"). Three parts that sum to
    /// the change: what the head did with it in the year, what the top bar foretold the turn of the year would bring as the head ended
    /// it, and what the turn brought besides. Credits are to the single credit. Null before a whole year has been played.</summary>
    public static YearAccounts? Accounts(World w, string resource)
    {
        if (!w.WorldCounters.TryGetValue(LastKey("open", resource), out int openUnits) || !w.WorldCounters.TryGetValue(LastKey("close", resource), out int closeUnits)) return null;
        bool credits = resource == Resource.Credits, exact = credits && w.WorldCounters.ContainsKey(LastKey("open", Resource.Coin));
        long Of(int units, string part) => credits ? (long)units * Praetoria.Core.Money.PerUnit + (exact ? w.Counter(LastKey(part, Resource.Coin)) : 0) : units;
        long open = Of(openUnits, "open"), close = Of(closeUnits, "close");
        long acted = w.WorldCounters.TryGetValue(LastKey("acted", resource), out int actedUnits) ? Of(actedUnits, "acted") : open;
        if (w.Counter(LastKey("foretold", "kept")) == 1 && w.WorldCounters.TryGetValue(LastKey("foretold", resource), out int foretoldUnits))
        {
            long foretold = credits ? (long)foretoldUnits * Praetoria.Core.Money.PerUnit + w.Counter(LastKey("foretold", Resource.Coin)) : foretoldUnits;
            return new YearAccounts(resource, open, close, new List<AccountLine>
            {
                new(OwnActs, acted - open, OwnActsSays),
                new(AsTheBarSaid, foretold, AsTheBarSaidSays),
                new(TurnBesides, close - acted - foretold, TurnBesidesSays),
            }, true);
        }
        // a year turned before the forecast was kept (a save from before it): the standing ledger as it was reckoned, and the rest
        long ledger = credits ? (long)w.Counter(LastKey("ledger", resource)) * Praetoria.Core.Money.PerUnit : w.Counter(LastKey("ledger", resource));
        return new YearAccounts(resource, open, close, new List<AccountLine>
        {
            new(OwnActs, acted - open, OwnActsSays),
            new("The standing ledger", ledger, "What the worlds, ventures and the rest of the standing ledger brought when the year turned."),
            new(TurnBesides, close - acted - ledger, "Everything else the turn of the year took or gave: the fleets' keep, the year's shares of what is building, tutors, allowances, the household's keep and wages, fines and damages, dowries, tribute."),
        }, false);
    }
    /// <summary>The book's self-check for last year (the Paradox player's wish 1: "add a self-check in the ledger: 'this year's book closes to
    /// the credit'"): where the account opened, each part and each line of the turn besides as the screens show them, and where it closed.
    /// It closes when the opening and every line add up to the close, the close is what the account held as this year opened, and nothing
    /// moved outside every part of the turn without a name; otherwise <see cref="Gap"/> and <see cref="Unplaced"/> say by how much. In
    /// single credits for the treasury, the books' hundreds for the purse.</summary>
    public sealed record BookCheck(string Account, int Year, long Open, IReadOnlyList<AccountLine> Terms, long Close, long Opened, long Unplaced)
    {
        /// <summary>What the opening and the lines come to, less the close: nought when the sum is right.</summary>
        public long Gap => Open + Terms.Sum(t => t.By) - Close;
        /// <summary>What the close is short of what the account held as this year opened (nought when they agree).</summary>
        public long Drift => Opened - Close;
        public bool Closes => Gap == 0 && Drift == 0 && Unplaced == 0;
        private string F(long n) => Account == TurnStages.PurseAccount ? Praetoria.Core.Money.Show(n) : Praetoria.Core.Money.Exact(n);
        /// <summary>The check as one line: "Year XVI's book closes to the credit: 10,305 + 0 + 1,980 − 200 = 12,085, what the treasury held as
        /// year XVII opened." Or, when it does not, the gap named.</summary>
        public string Says(string yearName, string nextName)
        {
            string sum = F(Open) + string.Concat(Terms.Select(t => (t.By < 0 ? " − " : " + ") + F(Math.Abs(t.By)))) + " = " + F(Open + Terms.Sum(t => t.By));
            string whose = Account == TurnStages.PurseAccount ? "your purse" : "the treasury";
            if (Closes) return $"Year {yearName}'s book {(Account == TurnStages.PurseAccount ? "of your purse " : "")}closes to the credit: {sum}, what {whose} held as year {nextName} opened.";
            var faults = new List<string>();
            if (Gap != 0) faults.Add($"the lines come to {F(Open + Terms.Sum(t => t.By))} and {whose} closed at {F(Close)}, {F(Math.Abs(Gap))} apart");
            if (Drift != 0) faults.Add($"{whose} closed at {F(Close)} and held {F(Opened)} as year {nextName} opened, {F(Math.Abs(Drift))} apart");
            if (Unplaced != 0) faults.Add($"{(Unplaced < 0 ? "−" : "+")}{F(Math.Abs(Unplaced))} moved outside every part of the turn with no name");
            return $"Year {yearName}'s book {(Account == TurnStages.PurseAccount ? "of your purse " : "")}does not close: {sum}; {string.Join("; ", faults)}.";
        }
    }
    /// <summary>Last year's self-check of the treasury: the opening, your own acts, the turn as foretold, each line of the turn besides, and the
    /// close. Null before a whole year has been played, or for a year whose turn was played before the forecast was kept.</summary>
    public static BookCheck? Closes(World w)
    {
        if (Accounts(w, Resource.Credits) is not { Foretold: true } acc) return null;
        var besides = TurnStages.Besides(w, acc.Besides);
        var terms = new List<AccountLine> { acc.Lines[0], acc.Lines[1] };
        if (besides.Count > 0) terms.AddRange(besides); else terms.Add(acc.Lines[2]);
        long opened = (long)w.Counter(OpenKey(Resource.Credits)) * Praetoria.Core.Money.PerUnit + w.Counter(OpenKey(Resource.Coin));
        return new BookCheck(TurnStages.TreasuryAccount, w.Turn - 1, acc.Open, terms, acc.Close, opened, besides.Count > 0 ? TurnStages.Unplaced(w, TurnStages.TreasuryAccount, acc.Besides) : 0);
    }
    /// <summary>Last year's self-check of the head's purse, in the books' hundreds; null when the purse's year was not kept.</summary>
    public static BookCheck? PurseCloses(World w)
    {
        if (PurseBook.Accounts(w) is not { } y) return null;
        var besides = PurseBook.Besides(w, y);
        var terms = new List<AccountLine> { new(OwnActs, y.Acts, OwnActsSays), new("As foretold", y.AsForetold, "What the purse was foretold to take in as the year turned.") };
        if (besides.Count > 0) terms.AddRange(besides); else terms.Add(new AccountLine(TurnBesides, y.Besides, TurnBesidesSays));
        return new BookCheck(TurnStages.PurseAccount, w.Turn - 1, y.Open, terms, y.Close, PurseBook.OpenedAt(w), besides.Count > 0 ? TurnStages.Unplaced(w, TurnStages.PurseAccount, y.Besides) : 0);
    }

    /// <summary>The purse's self-check adds nothing to the purse's own line (<see cref="PurseBook.Says"/>, the same sum part by part) when it
    /// closes and its turn besides has no named lines: the brief and the purse's panel then leave it out (the Fallen House run, the purse's
    /// year said twice).</summary>
    public static bool PurseSaidAlready(World w, BookCheck bk) =>
        bk.Account == TurnStages.PurseAccount && bk.Closes && PurseBook.Accounts(w) is { } y && PurseBook.Besides(w, y).Count == 0;

    /// <summary>A part of the accounts as it is written: credits to the single credit, a good as its count, with its sign and the true minus.</summary>
    /// <summary>A line's label inside a sentence of lines, joined by semicolons: "the fleets cost more than foretold", where the list shows
    /// "The fleets cost more than foretold"; a label that opens on a name keeps it ("House Corwin's tribute").</summary>
    public static string InSentence(string what) => what.Length > 0 && what.Split(' ', 2)[0] is "The" or "Everything" or "Your" or "What" or "A" or "An"
        ? char.ToLowerInvariant(what[0]) + what[1..] : what;
    public static string SaysBy(string resource, long by) => (by > 0 ? "+" : by < 0 ? "−" : "") + Figure(resource, Math.Abs(by));
    /// <summary>A stock as it is written in the accounts: credits to the single credit, the true minus below nought.</summary>
    public static string SaysAt(string resource, long at) => (at < 0 ? "−" : "") + Figure(resource, Math.Abs(at));
    private static string Figure(string resource, long n) => resource == Resource.Credits ? Praetoria.Core.Money.Exact(n) : n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Every good the house keeps, credits first (the Paradox and economic players' E-07: the goods line "leaves out rare earths and
    /// exotics, which changed that year"; the strip shows "never rare earths, exotics, isotopes or clout").</summary>
    private static readonly string[] Counted = { Resource.Credits, Resource.Materials, Resource.Manpower, Resource.Helium3, Resource.RareEarths, Resource.Exotics, Resource.Isotopes, Resource.Influence };
    /// <summary>The goods on the brief's plinth beside the credits; the rest stand in the row under it (<see cref="Stores"/>).</summary>
    public static readonly string[] OnPlinth = { Resource.Credits, Resource.Materials, Resource.Manpower, Resource.Helium3 };
    /// <summary>The goods last year's accounts are kept for, credits first.</summary>
    public static IReadOnlyList<string> Kept => Counted;

    /// <summary>Called as a year opens: what each counted good did over the year just ended, and where it stands now; the house's rank
    /// and the head's ambition as the year opens; and, given the content, how many of each kind of moment the game has shown
    /// (<see cref="YearMoments.Tally"/>).</summary>
    public static void Mark(World w, ContentDatabase? content = null)
    {
        var house = w.Protagonist != null ? w.House(w.Protagonist.HouseId) : null; if (house == null) return;
        // the odd coin beside the hundreds, so that the year's account of credits is right to the single credit (docs/MONEY.md)
        if (w.WorldCounters.TryGetValue(OpenKey(Resource.Coin), out int coinOpen))
        {
            w.WorldCounters[DeltaKey(Resource.Coin)] = house.Treasury.Coin - coinOpen;
            w.WorldCounters[LastKey("open", Resource.Coin)] = coinOpen; w.WorldCounters[LastKey("close", Resource.Coin)] = house.Treasury.Coin;
            w.WorldCounters[LastKey("acted", Resource.Coin)] = w.WorldCounters.TryGetValue(ActedKey(Resource.Coin), out int coinActed) ? coinActed : coinOpen;
        }
        else w.WorldCounters.Remove(DeltaKey(Resource.Coin));
        w.WorldCounters[OpenKey(Resource.Coin)] = house.Treasury.Coin;
        // what the top bar foretold counts only when it was kept as this year's head ended the year just gone
        bool foretoldKept = w.WorldCounters.TryGetValue(ForetoldAtKey, out int foretoldAt) && foretoldAt == w.Turn - 1;
        w.WorldCounters[LastKey("foretold", Resource.Coin)] = foretoldKept ? w.Counter(ForetoldKey(Resource.Coin)) : 0;
        foreach (var r in Counted)
        {
            int now = house.Treasury.Get(r);
            if (w.WorldCounters.TryGetValue(OpenKey(r), out int open))
            {
                w.WorldCounters[DeltaKey(r)] = now - open;
                /* last year's accounts: where it opened and closed, where it stood when the head ended the year, what the top bar foretold
                   then, and what the standing ledger brought */
                w.WorldCounters[LastKey("open", r)] = open; w.WorldCounters[LastKey("close", r)] = now;
                w.WorldCounters[LastKey("acted", r)] = w.WorldCounters.TryGetValue(ActedKey(r), out int acted) ? acted : open;
                w.WorldCounters[LastKey("foretold", r)] = foretoldKept ? w.Counter(ForetoldKey(r)) : 0;
                w.WorldCounters[LastKey("ledger", r)] = w.Counter(LedgerKey(r));
            }
            else w.WorldCounters.Remove(DeltaKey(r));
            w.WorldCounters[OpenKey(r)] = now;
        }
        w.WorldCounters[LastKey("foretold", "kept")] = foretoldKept ? 1 : 0;
        // the house's rank as the year opens, and as the last one opened: a rank lost in the year is one of its moments (YearMoments)
        if (w.WorldCounters.TryGetValue(OpenKey(RankKey), out int rankWas)) w.WorldCounters[LastKey("open", RankKey)] = rankWas; else w.WorldCounters.Remove(LastKey("open", RankKey));
        w.WorldCounters[OpenKey(RankKey)] = Progression.Title.RankOf(house.Title);
        // and the age the year opened in, so a rank is named as it was then: a count's house was a Legate's in the Republic (round 2, F-13)
        if (w.WorldCounters.TryGetValue(OpenKey(EraKey), out int eraWas)) w.WorldCounters[LastKey("open", EraKey)] = eraWas; else w.WorldCounters.Remove(LastKey("open", EraKey));
        w.WorldCounters[OpenKey(EraKey)] = w.IsImperium ? 1 : 0;
        // the head's life ambition, won or not, as the year opens and as the last one opened: one won in the year is a moment (B-04)
        OwnAim.Record(w);   // the year the ambition was first had, kept so it is told once and stays won (round 2, B-19)
        if (w.WorldCounters.TryGetValue(OpenKey(AimKey), out int aimWas)) w.WorldCounters[LastKey("open", AimKey)] = aimWas; else w.WorldCounters.Remove(LastKey("open", AimKey));
        w.WorldCounters[OpenKey(AimKey)] = w.Protagonist is { } head && OwnAim.For(w, head) is { Had: true } ? 1 : 0;
        if (content != null) YearMoments.Tally(w, content);
    }
    /// <summary>The key the house's rank is kept under as each year opens (<see cref="OpenKey"/>, and <see cref="LastKey"/> with "open").</summary>
    public const string RankKey = "rank";
    /// <summary>The key the age is kept under as each year opens: 1 under a throne, 0 in the Republic.</summary>
    public const string EraKey = "era_imperium";
    /// <summary>The age the year that has just ended opened in: the Imperium's, or the Republic's.</summary>
    public static string EraOpened(World w) => w.WorldCounters.TryGetValue(LastKey("open", EraKey), out int imp) ? (imp == 1 ? World.EraImperium : World.EraRepublic) : w.Era;
    /// <summary>The key the head's ambition is kept under as each year opens: 1 when it is won.</summary>
    public const string AimKey = "aim";

    /// <summary>The lines for the year that has just ended (the world is at the start of the next).</summary>
    public static List<BriefLine> For(World w, ContentDatabase content)
    {
        var lines = new List<BriefLine>(); var p = w.Protagonist; var house = p != null ? w.House(p.HouseId) : null; if (p == null || house == null) return lines;
        int year = w.Turn - 1; string mine = house.Id; string Nm(string id) => w.House(id)?.Name ?? id;

        // what the house was told as the year turned: births, deaths, wars declared on it, attempts, tutors, illness, dues, dowries
        // the whole of the year: its own months as well as its turn (a company that left, a peace made by the head's own act); what the
        // Senate told the house in its months is said by the year's votes below (B-01, B-03)
        var dead = w.Deaths.Where(d => d.Turn == year && !d.Head).ToList();   // dated with the year it is written under: told once, in its year (round 2, B-02); the head's by the seat's passing below
        // the house's weddings of the year, each told once by its own line below, which says the dowry and any shortfall in it: the news
        // of it as it happened (that one of the house has married, and that a dowry fell short) is not said again (round 4, dynast R6)
        var weddings = w.Marriages.Where(m => m.Since == year).Select(m => (m, a: w.Char(m.A), b: w.Char(m.B)))
            .Where(x => x.a != null && x.b != null && (x.a.HouseId == mine || x.b.HouseId == mine)).OrderBy(x => x.m.A, StringComparer.Ordinal).ToList();
        var wed = weddings.SelectMany(x => new[] { x.m.A, x.m.B }).ToHashSet(StringComparer.Ordinal);
        foreach (var n in w.NewsOfYear())
        {
            if (dead.Any(d => n.SubjectId == d.PersonId && n.Text.Contains("has died"))) continue;
            if (n.Target == "dynasty:marriages" && wed.Contains(n.SubjectId) && (n.Text.Contains(" has married ", StringComparison.Ordinal) || n.Text.Contains(" agreed a dowry of ", StringComparison.Ordinal))) continue;
            if (Stale(w, n)) continue;
            if (n.Seq <= w.NewsFrom && n.Target is "senate" or "senate:chamber") continue;
            string tone = n.Tone == "bad" ? "warn" : n.Tone, text = n.Text;
            // an office left by a death told in its own line: the office's news says what became of the office, not the death again, and
            // not in other words ("consul-elect, died at 59" and "died a Senior Consul"; round 4, dynast W21, I28 and R6)
            if (n.Target == "senate:offices" && OfficeLeftBy(w, n.SubjectId, text, year, dead) is { } left) text = left;
            lines.Add(new BriefLine(KindOf(n.Target), tone, KindOf(n.Target) == Family ? WithItsCard(w, content, text, n.SubjectId) : text, n.Target, n.SubjectId));
        }
        // a death is a report of its own: who and how, each post it left empty (the line opens the place it is filled), and what passed
        foreach (var d in dead)
        {
            lines.Add(new BriefLine(Family, "warn", $"{d.Name} died at {d.Age}{(d.How.Length > 0 ? ", " + d.How : "")}.", "dynasty:dead", d.PersonId, GraveDeath));
            foreach (var post in d.Posts.Where(post => Vacancies.Empty(w, post, d.Turn))) lines.Add(new BriefLine(Family, "warn", $"Left empty by {d.Name}: {post.What}. Fill it here.", post.Target, d.PersonId));
            if (d.Posts.Count > 1 && EmptyPosts.Plan(w, content).Count > 1) lines.Add(new BriefLine(Family, "warn", $"Fill the posts {d.Name} left empty all at once: the best of the house is proposed for each.", EmptyPosts.All, d.PersonId));   // the persona playtest, round 1, I-15
            foreach (var passed in d.Passed) lines.Add(new BriefLine(Family, "info", passed, "house:purse"));
        }

        // the seat passed: said first of all, since everything else in the year is read in its light
        foreach (var s in w.Successions.Where(s => s.Turn == year && s.HeirId == p.Id))
            lines.Insert(0, new BriefLine(Family, "warn", $"{s.DeceasedName}, head of the house, {(s.Cause == "death" ? $"died at {s.DeceasedAge}" : "stepped down")}. You are head now, and what {(w.Char(s.DeceasedId)?.Sex switch { "female" => "she", "male" => "he", _ => "the old head" })} had begun in the year is yours to finish.", "dynasty:tree", s.DeceasedId, s.Cause == "death" ? YearMoments.HeadDies : 0));

        foreach (var (m, a, b) in weddings)
        {
            var ours = a!.HouseId == mine ? a : b!; var theirs = ours == a ? b! : a;
            lines.Add(new BriefLine(Family, "good", WithItsCard(w, content, $"{ours.Name} married {theirs.Name}{(theirs.HouseId != mine ? " of " + Nm(theirs.HouseId) : "")}{YearMoments.DowrySays(w, m, mine)}.", ours.Id, theirs.Id), "dynasty:marriages", ours.Id));
        }
        // a battle is fought as the year turns and is dated with the year that opens: those are the battles this brief is of
        foreach (var b in w.Battles.Where(b => b.Turn == w.Turn && b.Involves(mine)))
        {
            bool won = b.WinnerId == mine, att = b.AttackerId == mine; string foeId = att ? b.DefenderId : b.AttackerId, foe = global::Praetoria.Core.Counted.Mid(Nm(foeId));   // "the Ardent Concord" mid-sentence
            // one count of hulls lost, as the battle window and the record say it: sunk and scattered (round 1, D-03); a side that drew off
            // with nothing lost was not beaten (D-05)
            if (b.DrewOff(mine)) { lines.Add(new BriefLine(War, "info", $"The battle of {b.Place}: you drew off from {foe}{(b.Rounds is [{ Live: true }] ? "" : $" in round {b.Rounds.Count}")}, and nothing was lost. They lost {b.LostSays(foeId)}.", "military:battles")); continue; }
            lines.Add(new BriefLine(War, won ? "good" : "warn", $"The battle of {b.Place}: {(won ? "won against" : "lost to")} {foe}. You lost {b.LostSays(mine)}, they lost {b.LostSays(foeId)}.{ReportFacts.Spoils(b, mine)}", "military:battles", Grave: won ? 0 : GraveBattle));
        }
        // the war's year as one account: battles, hulls, worlds, the score and the cost (docs/MILITARY.md, "Commanding a navy")
        foreach (var (tone, text) in WarLedger.Brief(w, mine)) lines.Add(new BriefLine(War, tone, text, WarLedger.Target));
        // the wars beyond, point by point: every change of the tally in the year, named, so the year's change is the sum of its lines
        // (round 2, H-11: "a raid 'turns a point their way', but the tally went 0 to 2, and the brief had no line for it")
        foreach (var n in w.Nations.Where(n => NationSystem.Foe(w, n, mine)).OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var evs = NationSystem.TallyIn(w, n.Id, year); if (evs.Count == 0) continue;
            int toReach = evs.Sum(e => e.Reach), toThem = evs.Sum(e => e.Nation);
            string name = global::Praetoria.Core.Counted.Mid(content.Nations.Def(n.Id)?.Name ?? n.Id);
            lines.Add(new BriefLine(War, toReach >= toThem ? "info" : "warn", $"The tally with {name} in the year: {toReach} to the Reach and {toThem} to them, {evs[^1].ReachAfter} to {evs[^1].NationAfter} at its end. "
                + string.Join(" ", evs.Select(e => NationSystem.TallySays(w, e, mine))), "military:abroad", Part: Beyond));
        }
        // a war declared in the year, on the house or by it: a war declared as the year turned is the year that ended's (War.SinceYear)
        // the march on the capital is one war, however many houses stood in it; a house in arms against the player's throne is a rebel;
        // and "you declared war" is only for a war the player's own word made (round 2, F-08)
        var declared = w.Wars.Concat(w.PastWars).Where(x => x.SinceYear == year && x.Involves(mine)).DistinctBy(x => (x.HouseA, x.HouseB, x.Since)).ToList();
        if (declared.Where(x => x.Civil).Select(x => x.Other(mine)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList() is { Count: > 0 } civil)
            lines.Add(new BriefLine(War, "warn", $"The march on the capital is one war: {ImperialCourt.And(civil.Select(Nm).ToList())} {(civil.Count == 1 ? "stands" : "stand")} on the other side of it.", "military", civil[0]));
        // the great war of the blocs is one war too: no house declared it (the persona round 5, the war gamer: "22 lines of 'You declared war'")
        if (declared.Where(x => x.Great && !x.Civil).ToList() is { Count: > 0 } great)
        {
            var foes = great.Select(x => x.Other(mine)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
            lines.Add(new BriefLine(War, "warn", $"{GreatCrisisSystem.WarNameOf(w, great[0].Since)} is one war, and no house declared it: {ImperialCourt.And(foes.Select(Nm).ToList())} {(foes.Count == 1 ? "stands" : "stand")} on the other side of it.", "military", foes[0]));
        }
        foreach (var war in declared.Where(x => !x.Civil && !x.Great))
        {
            string other = war.HouseA == mine ? war.HouseB : war.HouseA;
            if (lines.Any(l => l.Kind == War && l.Text.Contains(Nm(other)) && (l.Text.Contains("declared war") || l.Text.Contains("bend the knee") || l.Text.Contains("sent your fleets")))) continue;
            string said = war.Rebel && war.HouseB == mine ? $"{Nm(other)} will not bend the knee: it is in arms against the throne."
                : war.Sent && war.HouseA == mine ? $"{(w.IsImperium ? "The throne" : "The Reach")} sent your fleets against {Nm(other)}, which has left the Reach."
                : war.HouseA == mine ? $"You declared war on {Nm(other)}{(war.Why.Length > 0 ? ", " + war.Why : "")}." : $"{Nm(other)} declared war on your house{(war.Why.Length > 0 ? ", " + war.Why : "")}.";
            lines.Add(new BriefLine(War, "warn", said, "military", other));
        }
        foreach (var j in w.Judgments.Where(j => j.Turn == year && (j.WinnerId == mine || j.LoserId == mine)))
        {
            bool won = j.WinnerId == mine;
            if (j.Kind == "charge" && j.Judge.Length == 0) { lines.Add(new BriefLine(Courts, "warn", $"The charge {Nm(j.WinnerId)} brought was admitted before it was heard. {Praetoria.Core.Money.Credits(j.Sum)} left the house.", "senate:ladder")); continue; }
            // a verdict on a charge is in the year's news already, with the fine: said once (the persona loop, round 3, a fine shown twice)
            if (j.Kind == "charge" && !j.How.Contains("fled the Reach", StringComparison.Ordinal)) continue;
            // terms are said as terms, and what was paid as what was paid, with why when it fell short (persona playtest E1)
            string other = Nm(won ? j.LoserId : j.WinnerId), who = LadderSystem.ByBlade(j) ? $"You settled a suit with {other} in the circle, and {(won ? "won" : "lost")}" : !LadderSystem.OnTerms(j) ? $"{j.Judge}, praetor, ruled {(won ? "for you against " : "against you for ")}{other}"
                : (j.Judge.Length > 0 ? $"{j.Judge}, praetor, brought you to terms with {other}" : $"You came to terms with {other}") + LadderSystem.TermsHalf(j);   // half of the stake after a counter-suit (H-15)
            string paid = j.Owed <= 0 ? "" : won ? $". {other} paid {LadderSystem.PaidOf(j.Sum, j.Owed)}" : $". The house paid {LadderSystem.PaidOf(j.Sum, j.Owed)}";
            lines.Add(new BriefLine(Courts, won ? "good" : "warn", $"{who}{(j.Matter.Length > 0 ? ": " + j.Matter : "")}{paid}.", "senate:ladder", Grave: won ? 0 : GraveRuling));
        }
        // a crisis that broke out in the year, and who set it going: the chronicle wrote it down and nothing told the house (the playtest of
        // 2026-12, D13: "Coalition Against the House" ran a year with no word of it)
        foreach (var (id, cr) in w.Crises.Where(kv => kv.Value.TurnStarted == year).OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            string name = content.Crises.FirstOrDefault(d => d.Id == id)?.Name ?? id, by = cr.AuthorId.Length > 0 && w.Char(cr.AuthorId) is { } author ? $", set going by {author.Name}" : "";
            lines.Add(new BriefLine(Senate, "warn", $"{Cap(Praetoria.Core.Counted.The(name), true)} broke out{by}: what it does and what would end it are under Crises, in the Senate's offices.", Alerts.CrisesTab));
        }
        // the parts of the year's story beside the house's news: the votes, the count, the wars beyond, the companies (YearInBrief.Story.cs)
        foreach (var (_, source) in Sources) lines.AddRange(source(w, content, year, mine));

        // where the treasury stood and stands, in the three parts of last year's accounts; and the stores
        if (TreasurySays(w) is { } treasury) lines.Add(new BriefLine(Money, house.Treasury.Credits < 0 ? "warn" : "info", treasury, "house:ledger", Grave: house.Treasury.Credits < 0 ? GraveInsolvent : 0));
        if (StoresSay(w) is { } stores) lines.Add(new BriefLine(Money, "info", stores, "house:ledger"));

        // the year's moments (YearMoments): a bad one makes the line that says it grave, and one that no line says yet is said here
        foreach (var m in YearMoments.For(w, content))
        {
            // a death that changes your world: the line that says who leads the house now opens with who the dead were (round 2, B-01)
            if (m.Kind == YearMoments.Fallen && w.Char(m.Subject) is { } fell && lines.FindIndex(l => l.Kind == People && (l.Text.StartsWith(fell.Name + " was dead, and ", StringComparison.Ordinal) || l.Text.StartsWith(fell.Name + " is dead, and ", StringComparison.Ordinal))) is int led and >= 0)
            {
                string rest = lines[led].Text; int stop = rest.IndexOf(". ", StringComparison.Ordinal);
                lines[led] = lines[led] with { Text = m.Line + (stop >= 0 ? rest[(stop + 1)..] : ""), PersonId = m.Subject, Grave = Math.Max(lines[led].Grave, m.Weight) };
                continue;
            }
            // a line of a part (The votes) that opens with the moment's own line says it in full: the motion is told once (round 2, B-06)
            int at = lines.FindIndex(l => (l.PersonId == m.Subject && l.Tone == m.Tone && l.Kind == m.Section && l.Part.Length == 0) || Praetoria.Core.Counted.Stop(l.Text) == Praetoria.Core.Counted.Stop(m.Line)
                || (l.Part.Length > 0 && l.Kind == m.Section && m.Line.Length > 1 && l.Text.StartsWith(m.Line.TrimEnd('.'), StringComparison.Ordinal)));
            if (at >= 0) { if (m.Bad) lines[at] = lines[at] with { Grave = Math.Max(lines[at].Grave, m.Weight) }; }
            else lines.Add(new BriefLine(m.Section, m.Tone, m.Line, m.Target, m.Subject, m.Bad ? m.Weight : 0));
        }
        // every line of the brief a sentence with its full stop (the persona loop, round 2, A-11)
        return lines.OrderBy(l => Array.IndexOf(Order, l.Kind)).Select(l => l with { Text = Praetoria.Core.Counted.Stop(l.Text) }).ToList();
    }

    /// <summary>The line of the year in brief that says the banner's moment (B-10): the banner says it, so it is not said again under
    /// its section or in the red band. A line other lines of its section lean on stays (round 4, dynast I28: with the death taken out,
    /// the family read only "Left empty by Edric Thalen: the steward's seat", and the death itself only under The Senate).</summary>
    public static BriefLine? LineOf(IEnumerable<BriefLine> lines, Moment? m)
    {
        if (m == null) return null;
        var all = lines as IReadOnlyList<BriefLine> ?? lines.ToList();
        var told = all.FirstOrDefault(l => l.Text == Praetoria.Core.Counted.Stop(m.Line)) ?? all.FirstOrDefault(l => l.PersonId == m.Subject && l.Tone == m.Tone && l.Kind == m.Section && l.Part.Length == 0 && m.Subject.Length > 0);
        return told != null && told.PersonId.Length > 0 && all.Any(l => !ReferenceEquals(l, told) && l.PersonId == told.PersonId && l.Kind == told.Kind) ? null : told;
    }

    /// <summary>The office news of one whose death the brief tells in its own line (one of the house's dead, a death that changes your
    /// world, one the head had a tie with), as what became of the office alone: "With Edric Thalen dead, the office of Admiral of the
    /// Reach falls vacant: ..."; null for any other line.</summary>
    private static string? OfficeLeftBy(World w, string id, string text, int year, IEnumerable<DeathRecord> dead)
    {
        if (id.Length == 0 || w.Char(id) is not { Alive: false } who || !text.StartsWith(who.Name + " died ", StringComparison.Ordinal)) return null;
        bool told = dead.Any(d => d.PersonId == id) || w.Counter(YearMoments.FallenPrefix + id) == year || w.Counter(YearMoments.TieDiedPrefix + id) == year;
        int and = text.IndexOf(", and ", StringComparison.Ordinal); if (!told || and < 0) return null;
        string office = text[(who.Name.Length + " died ".Length)..and], rest = text[(and + ", and ".Length)..];
        if (office.StartsWith("an ", StringComparison.Ordinal)) office = office[3..]; else if (office.StartsWith("a ", StringComparison.Ordinal)) office = office[2..];
        const string falls = "the office falls vacant";
        return rest.StartsWith(falls, StringComparison.Ordinal) ? $"With {who.Name} dead, the office of {office} falls vacant{rest[falls.Length..]}" : $"With {who.Name} dead, {rest}";
    }

    /// <summary>How grave a line of the year is that is not one of its moments: a death in the house beyond its main line, a battle
    /// lost, the treasury below nought at the year's end, a ruling against the house.</summary>
    public const int GraveDeath = 60, GraveInsolvent = 45, GraveBattle = 40, GraveRuling = 35;
    /// <summary>How many lines the red band holds at most.</summary>
    public const int WorstCount = 3;

    /// <summary>The year's greatest moment (<see cref="YearMoments"/>, the heaviest of them): the banner at the head of the year in brief
    /// (docs/WEB_CLIENT.md, "After End Year"), with its painting, its faces and its line of prose; none in a year with no moment. Its
    /// line stays in its section as well, so the banner takes nothing out of the brief.</summary>
    public static Moment? Greatest(World w, ContentDatabase content) => YearMoments.For(w, content).OrderByDescending(m => m.Weight).FirstOrDefault();

    /// <summary>How a war the banner's card is about stands now, when it has ended since (the persona loop, round 2, B-05: the brief
    /// reopened "repeats the war moment card after peace is already made"): "The war with House Harrow · ended in year 12 by a peace";
    /// "" while it stands, and for any other card.</summary>
    public static string StandsNow(World w, Moment m)
    {
        if (m.Kind is not (YearMoments.War or YearMoments.PeaceBroken) || w.Protagonist?.HouseId is not { } mine) return "";
        string[] key = m.Key.Split(':'); if (key.Length < 3 || !int.TryParse(key[2], out int since)) return "";
        var war = w.PastWars.LastOrDefault(x => x.Between(mine, key[1]) && x.Since == since && x.Ended > 0); if (war == null) return "";
        string name = w.House(key[1])?.Name ?? (war.HouseA == key[1] ? war.NameA : war.NameB);
        string how = war.Ending.Contains("peace", StringComparison.Ordinal) || war.Terms.Length > 0 ? " by a peace" : "";
        return $"The war with {name} · ended in year {war.EndedYear}{how}";
    }

    /// <summary>The worst news of the year, the gravest first: what the red band at the head of the brief holds. The other lines stay
    /// in their sections.</summary>
    public static List<BriefLine> Worst(IEnumerable<BriefLine> lines) =>
        lines.Where(l => l.Grave > 0 && l.Tone == "warn").OrderByDescending(l => l.Grave).Take(WorstCount).ToList();

    /// <summary>A line told during the year that the year has made untrue: a warning about someone of the house (that they are ill,
    /// that their tutor has gone) who has died since.</summary>
    private static bool Stale(World w, NewsItem n) =>
        n.Tone == "warn" && n.Target.StartsWith("dynasty", StringComparison.Ordinal) && n.SubjectId.Length > 0 && w.Char(n.SubjectId) is { Alive: false };

    /// <summary>How the line of the treasury opens: the year in brief draws it as its own block (YearBrief.razor).</summary>
    public const string TreasuryLead = "Over year ", StoresLead = "The stores over year ";
    /// <summary>The treasury over the year just ended, said with its year and in the three parts of last year's accounts, so that it is
    /// not read as the top bar's figure, which is the year ahead (docs/STEAM_REVIEW.md 8: "Credits move −100 in the top bar and −200 in
    /// the summary at the same moment"): "Over year 4, the year just ended, the treasury went from 2,005 to 1,794 credits (−211): your own acts
    /// −300, the year's turn as the top bar foretold it −100, and the year's turn besides +189." Null when it did not move.</summary>
    public static string? TreasurySays(World w)
    {
        var credits = Moves(w).FirstOrDefault(m => m.Resource == Resource.Credits); var acc = Accounts(w, Resource.Credits);
        if (credits == null && (acc == null || acc.Change == 0)) return null;
        string head = acc != null ? $"{TreasuryLead}{w.Turn - 1}, the year just ended, the treasury went from {Praetoria.Core.Money.Exact(acc.Open)} to {Praetoria.Core.Money.Exact(acc.Close)} credits ({SaysBy(Resource.Credits, acc.Change)})"
            : $"{TreasuryLead}{w.Turn - 1}, the year just ended, the treasury went from {credits!.Before} to {credits.After} ({credits.Change})";
        if (acc == null) return head + ".";
        return head + ": " + Cap(acc.Lines[0].What, false) + " " + SaysBy(Resource.Credits, acc.Lines[0].By) + ", " + Cap(acc.Lines[1].What, false) + " " + SaysBy(Resource.Credits, acc.Lines[1].By)
            + ", and " + Cap(acc.Lines[2].What, false) + " " + SaysBy(Resource.Credits, acc.Lines[2].By) + ".";
    }
    /// <summary>The stores over the year just ended, every good the house holds or that moved: "The stores over year 4: materials 25 to 30
    /// (+5), helium-3 16 to 14 (−2), isotopes 3, unchanged." Null when none moved.</summary>
    public static string? StoresSay(World w)
    {
        var stores = Stores(w); if (!stores.Any(s => s.Move != null)) return null;
        var goods = stores.Select(s => s.Move is { } m ? $"{m.Label} {m.Before} to {m.After} ({m.Change})" : $"{s.Label} {s.Now}, unchanged").ToList();
        return $"{StoresLead}{w.Turn - 1}: {string.Join(", ", goods)}.";
    }
    /// <summary>One good of the house's stores as the year left it: what it holds now, and how the year moved it (null when it did not).</summary>
    public sealed record Store(string Resource, string Label, string Now, StockMove? Move)
    {
        /// <summary>The label after the count: "1 exotic", "4 exotics" (the Circling Heir run: "1 exotics").</summary>
        public string Named => Now == "1" && Label.EndsWith('s') ? Label[..^1] : Label;
    }
    /// <summary>Every good besides credits that the house holds or that the year moved, in the order the top bar gives them.</summary>
    public static List<Store> Stores(World w)
    {
        var house = w.Protagonist is { } p ? w.House(p.HouseId) : null; var list = new List<Store>(); if (house == null) return list;
        var moves = Moves(w);
        foreach (var r in Counted.Where(r => r != Resource.Credits))
        {
            var m = moves.FirstOrDefault(x => x.Resource == r);
            if (m != null || house.Treasury.Get(r) != 0) list.Add(new Store(r, Resource.Label(r).ToLowerInvariant(), Praetoria.Core.Money.Of(r, house.Treasury.Get(r)), m));
        }
        return list;
    }
    private static string Cap(string s, bool upper) => s.Length == 0 ? s : (upper ? char.ToUpperInvariant(s[0]) : char.ToLowerInvariant(s[0])) + s[1..];

    /// <summary>One stock as the year moved it: what it was when the year opened, what it is now, and the change with its sign (the true
    /// minus for a loss), for the brief's stock chips.</summary>
    public sealed record StockMove(string Resource, string Label, string Before, string After, string Change, bool Up);
    /// <summary>How the year moved each of the house's stocks, credits first; only those that moved.</summary>
    public static List<StockMove> Moves(World w)
    {
        var house = w.Protagonist is { } p ? w.House(p.HouseId) : null; var list = new List<StockMove>(); if (house == null) return list;
        foreach (var r in Counted)
        {
            if (r == Resource.Credits)
            {
                long by = (long)w.Counter(DeltaKey(r)) * Praetoria.Core.Money.PerUnit + w.Counter(DeltaKey(Resource.Coin));
                if (by != 0) list.Add(new StockMove(r, "credits", SaysAt(r, house.Treasury.Total - by), SaysAt(r, house.Treasury.Total), (by > 0 ? "+" : "−") + Praetoria.Core.Money.Exact(Math.Abs(by)), by > 0));
                continue;
            }
            if (w.WorldCounters.TryGetValue(DeltaKey(r), out int d) && d != 0)
                list.Add(new StockMove(r, Resource.Label(r).ToLowerInvariant(), Praetoria.Core.Money.Of(r, house.Treasury.Get(r) - d), Praetoria.Core.Money.Of(r, house.Treasury.Get(r)), (d > 0 ? "+" : "−") + Praetoria.Core.Money.Of(r, Math.Abs(d)), d > 0));
        }
        return list;
    }

    /// <summary>A birth or a marriage whose own card came as this year opened (a life event about the person, docs/EVENTS.md, "Moments in the
    /// year"): the line says the card is among the year's reports, so the brief does not tell the moment as done before the card that is
    /// its moment comes. The line as it is otherwise.</summary>
    private static string WithItsCard(World w, ContentDatabase content, string text, params string[] people)
    {
        foreach (var id in people)
        {
            if (id.Length == 0) continue;
            foreach (var (key, turn) in w.CardsMet)
            {
                if (turn != w.Turn || !key.EndsWith("|" + id, StringComparison.Ordinal)) continue;
                string eventId = key[..key.IndexOf('|')];
                int version = w.Cards.TryGetValue(CardSeen.Key(eventId, w.ProtagonistId), out var seen) ? seen.Version : 0;
                string title = content.Text(eventId)?.TitleOf(version) is { Length: > 0 } t && !t.Contains('{') ? t : "";
                if (title.Length > 0) return text.TrimEnd() + (text.TrimEnd().EndsWith('.') ? "" : ".") + $" “{title}” is among this year's reports.";
            }
        }
        return text;
    }

    private static string KindOf(string target)
    {
        string head = target.Split(':')[0];
        return head switch { "person" => People, "dynasty" or "character" or "you" => Family, "military" or "galaxy" or "fleet" => target.StartsWith("galaxy") ? Works : War, "senate" or "laws" => Senate, "exchange" or "planets" or "worlds" => Works, "house" => target.Contains("ledger") || target.Contains("purse") ? Money : Family, _ => Other };
    }
}
