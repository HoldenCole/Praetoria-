using Praetoria.Core.Data;
using Praetoria.Core.Diagnostics;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// Dealings between houses (docs/WEALTH.md, "Dealings between houses"): a gift of credits, a favour asked and called in, a
/// vote pledged, a threat, a loan at interest. What comes of each is kept where the game already keeps such things: regard
/// is what one head thinks of another, a favour owed is the counter <see cref="WealthSystem.FavourKey"/>, and a house that
/// is afraid is <see cref="PolitySystem.CowedKey"/>. Loans, pledges and the record of what passed are the three lists on
/// <see cref="World"/>. RNG-free: where the other houses choose, a hash of their ids and the year chooses.
/// </summary>
public sealed class DealingsSystem
{
    // what is remembered
    public const string GiftKind = "gift", FavourKeptKind = "favour_kept", FavourBrokenKind = "favour_broken", PledgeKeptKind = "pledge_kept", PledgeBrokenKind = "pledge_broken",
        ThreatKind = "threat", LoanKind = "loan", ForgivenKind = "loan_forgiven", PressedKind = "loan_pressed", DefaultKind = "loan_default", RepaidKind = "loan_repaid";
    /// <summary>A name the player wrote down (VoteMarks.Answers): the house voted for the censure of the player's, or voted down the player's motion.</summary>
    public const string VotedCensureKind = "voted_censure", VotedDownKind = "voted_down", VotedAgainstYoursKind = "voted_against_yours";
    public const int RememberYears = 20, RememberMost = 300, GiftsShownYears = 10;

    // a gift of credits
    public static readonly int[] GiftSizes = { 2, 5, 15, 40 };
    /// <summary>A gift's regard grows with what it is to the house that takes it, and less and less: half of <see cref="GiftRegardMost"/>
    /// for a gift of <see cref="GiftHalfAt"/> parts in the hundred of its year's income, never more than the most (the persona loop, round 2,
    /// L-05: "every gift from 200 to 4,000 gives +20").</summary>
    public const int GiftHalfAt = 50, GiftRegardMost = 20, GiftFavourPct = 10, GiftFavourLeast = WealthSystem.FavourCredits;
    public static string GiftKey(string fromHouseId, string toHouseId) => $"gift_sent:{fromHouseId}>{toHouseId}";

    // a favour asked
    public const string Coin = "coin", Vote = "vote";
    public const int AskRegard = 20, AskCoinLeast = 2, AskCoinKeeps = 10, CallsCoinAt = 5;
    public static string CalledKey(string owerHouseId, string toHouseId) => $"favour_called:{owerHouseId}>{toHouseId}";

    // a vote pledged
    public const int PledgeCares = 4, PledgeLeadTimes = 3, PledgeKeptRegard = 5, PledgeBrokenRegard = 15, PledgeMemoryYears = 8;

    // a threat
    /// <summary>The detail of a threat's note that was not a threat of the head's own (round 4, politician W8: "Why: you threatened Lucius
    /// Aurelian in year 6", with no threat in the year): the head voted against the motion of a house that had threatened it, or threatened
    /// the client of the house whose note it is.</summary>
    public const string DefiedDetail = "defied", ClientDetail = "client";
    public const int ThreatOdds = PolitySystem.ThreatOdds, ThreatRegard = PolitySystem.ThreatRegard, CowedYears = PolitySystem.PledgeYears, PatronDispleasure = 15, DefiedRegard = 10;
    public const int OthersThreatenAt = -20, OthersThreatenOneIn = 4;

    // a loan at interest
    public static readonly int[] LoanSizes = { 5, 10, 20, 40, 80, 150 };   // the two largest for a house that wants a loan for a build, a war or a dowry (Borrowing)
    public static readonly int[] LoanRates = { 10, 20, 30 };
    public const int LoanYears = 5, ShortAt = 10, BearsShort = 10, BearsPinched = 20, BearsInTheRed = 30, PinchedAt = 5, LoanIncomeYears = 2;
    public const int KindRateRegard = 4, FairRateRegard = 1, HardRateRegard = -1, ForgiveRegard = 10, PressRegard = 8, DefaultYears = 3, DefaultLegitimacy = 4, DefaultRegard = 10, RepaidRegard = 2;
    public const int OthersLendAgainYears = 5, OthersBorrowAt = 3, OthersLendFrom = 30, OthersLendRegard = 10, OthersLendPart = 3, OthersRate = 10, OthersForgiveAt = 30;
    public const string LoansMadeKey = "house_loans_made", LoansDefaultedKey = "house_loans_defaulted", LoansForgivenKey = "house_loans_forgiven", LoansRepaidKey = "house_loans_repaid",
        GiftsKey = "gifts_of_credits", ThreatsKey = "threats_made", PledgesKey = "votes_pledged", PledgesBrokenKey = "pledges_broken", CoinCallsKey = "favours_called_for_coin";

    private readonly Economy? _economy; private readonly SenateSystem _senate; private readonly MotionCatalog _motions;
    public DealingsSystem(Economy? economy, SenateSystem senate, MotionCatalog motions) { _economy = economy; _senate = senate; _motions = motions; }

    private static void Count(World w, string key) => w.WorldCounters[key] = w.Counter(key) + 1;
    private static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }
    private static Character? Head(World w, House? h) => h != null ? Economy.HeadOf(w, h) : null;
    /// <summary>What one house's head thinks of another's moves by this much, and what the rest of its grown people think
    /// by half as much: they hear of it, and whoever has the house next has not forgotten it.</summary>
    internal static void Regard(World w, House of, House toward, int delta, string cause, string detail = "")
    {
        var a = Head(w, of); var b = Head(w, toward); if (a == null || b == null || a.Id == b.Id || delta == 0) return;
        RegardBook.Move(w, a.Id, b.Id, delta, cause, detail);
        if (delta / KinHearPart == 0) return;
        foreach (var kin in w.LivingCharacters().Where(c => c.HouseId == of.Id && c.Id != a.Id && c.Id != b.Id && c.Age >= DynastySystem.AgeOfMajority).OrderBy(c => c.Id, StringComparer.Ordinal).ToList())
            RegardBook.Move(w, kin.Id, b.Id, delta / KinHearPart, cause, detail);
    }
    public const int KinHearPart = 2;
    /// <summary>What the head of one house thinks of the head of another (the one reckoning, <see cref="Opinion.OfHouse(World, House?, House?)"/>).</summary>
    public static int RegardOf(World w, House of, House toward) => Opinion.OfHouse(w, of, toward);
    private static string Signed(int n) => n.ToString("+0;−0;0");

    /// <summary>Write down a thing that passed between two houses.</summary>
    public static void Remember(World w, string kind, string fromHouseId, string toHouseId, int amount = 0, int coin = 0) =>
        w.Dealings.Add(new DealingRecord { Turn = w.Turn, Kind = kind, FromHouseId = fromHouseId, ToHouseId = toHouseId, Amount = amount, Coin = coin });
    public static IEnumerable<DealingRecord> Remembered(World w, string kind, string fromHouseId, string toHouseId) =>
        w.Dealings.Where(d => d.Kind == kind && d.FromHouseId == fromHouseId && d.ToHouseId == toHouseId);

    /// <summary>What a house takes in over a year, in credits: every line of its ledger that brings credits in.</summary>
    public int Income(World w, House h) => ReadCache.Get("dealings_income:" + h.Id, () =>
        Math.Max(1, _economy != null ? _economy.Compute(w, h.Id).Lines.Where(l => l.Delta.Credits > 0).Sum(l => l.Delta.Credits) : h.Wealth / 10));

    /// <summary>Who is dealing with whom, or why they cannot: only the head of a house deals in its name, and only with a
    /// house of the Reach that has a head to answer.</summary>
    internal static string? Parties(World w, Character? me, House? theirs, out House mine, out Character head)
    {
        mine = null!; head = null!;
        var house = me != null ? w.House(me.HouseId) : null; if (me?.Alive != true || house == null) return "no house";
        if (Economy.HeadOf(w, house)?.Id != me.Id) return "only the head of a house deals with another in its name";
        if (theirs == null || theirs.Id == house.Id) return "no such house";
        if (World.Outsider(theirs.Id)) return "they are not a house of the Reach, and are not dealt with as one";
        var th = Economy.HeadOf(w, theirs); if (th?.Alive != true) return $"{theirs.Name} has no head to deal with";
        mine = house; head = th; return null;
    }

    // ---------------------------------------------------------------- a gift of credits

    /// <summary>How much better their head would think of the giver for this sum: the most times the share of their year's income the sum
    /// is, against that share and <see cref="GiftHalfAt"/> (a tenth of a year's income buys 3, a quarter 7, half 10, a year 13, two years 16),
    /// a point at the least. More for more, and never past the most.</summary>
    public int GiftRegard(World w, House theirs, int amount) { long pct = GiftPct(w, theirs, amount); return Math.Clamp((int)Math.Round(GiftRegardMost * pct / (double)(pct + GiftHalfAt), MidpointRounding.AwayFromZero), 1, GiftRegardMost); }
    /// <summary>The sum as parts in the hundred of what their house takes in a year, uncapped (4,000 to a house that takes in 200 is 2,000).</summary>
    public int GiftPct(World w, House theirs, int amount) => (int)Math.Min(int.MaxValue, (long)amount * 100 / Income(w, theirs));
    /// <summary>A share of a year's income in words: "25 parts in the hundred of that", "twice that", "20 times that", "1.5 times that".</summary>
    public static string ShareSays(int pct) => pct < 100 ? $"{pct} parts in the hundred of that" : pct == 200 ? "twice that" : pct % 100 == 0 ? $"{pct / 100} times that" : $"{(pct / 100.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} times that";
    /// <summary>A gift of a tenth of their year's income or more is a favour owed, and never one of less than <see cref="GiftFavourLeast"/>.
    /// Called in for coin, the favour fetches a quarter of the gift (<see cref="WealthSystem.GiftCallOf"/>), so the gift is never had back.</summary>
    public bool GiftOwes(World w, House theirs, int amount) => GiftPct(w, theirs, amount) >= GiftFavourPct && amount >= GiftFavourLeast;

    public string? GiftRefusal(World w, Character? me, House? theirs, int amount)
    {
        if (Parties(w, me, theirs, out var mine, out var head) is { } no) return no;
        if (!GiftSizes.Contains(amount)) return "not a sum that is sent";
        if (WealthSystem.WontTake(w, me!, head) is { } wont) return wont;
        if (w.Counter(GiftKey(mine.Id, theirs!.Id)) == w.Turn + 1) return "you have sent them a gift this year";
        return mine.Treasury.Credits >= amount ? null : $"needs {Money.Credits(amount)} and the house has {Money.Held(mine.Treasury)}";
    }
    /// <summary>What the gift would do, said before it is sent.</summary>
    public string GiftSays(World w, House theirs, int amount)
    {
        int income = Income(w, theirs), r = GiftRegard(w, theirs, amount); bool owes = GiftOwes(w, theirs, amount);
        return $"{theirs.Name} takes in {Money.Credits(income)} a year, and this is {ShareSays(GiftPct(w, theirs, amount))}: its head would think {Signed(r)} of you for it"
            + (owes ? $", and the house would owe you a favour. Called in for coin, that favour fetches {Money.Credits(WealthSystem.GiftCallOf(amount))}, a quarter of the gift, and no more." : $". A gift of {GiftFavourPct} parts in the hundred or more, and not less than {Money.Credits(GiftFavourLeast)}, leaves a favour owed.");
    }
    public void Gift(World w, Character me, House theirs, int amount)
    {
        var mine = w.House(me.HouseId)!; int r = GiftRegard(w, theirs, amount); bool owes = GiftOwes(w, theirs, amount) && !WealthSystem.FavourOwed(w, theirs.Id, mine.Id);
        mine.Treasury.Credits -= amount; theirs.Treasury.Credits += amount; Regard(w, theirs, mine, r, RegardBook.Gift);
        w.WorldCounters[GiftKey(mine.Id, theirs.Id)] = w.Turn + 1; Count(w, GiftsKey); Remember(w, GiftKind, mine.Id, theirs.Id, amount);
        if (owes) { WealthSystem.OweFor(w, theirs.Id, mine.Id); WealthSystem.Gifted(w, theirs.Id, mine.Id, amount); }
        w.Log($"{mine.Name} sent {theirs.Name} a gift of {Money.Credits(amount)}.{(owes ? " It was a favour owed." : "")}");
        if (mine.Id == w.Protagonist?.HouseId)
            w.Tell("good", $"{Head(w, theirs)?.Name} of {theirs.Name} takes your gift of {Money.Credits(amount)}, and thinks {Signed(r)} of you for it.{(owes ? $" {theirs.Name} owes your house a favour." : "")}", "houses", theirs.Id);
    }

    // ---------------------------------------------------------------- a favour asked, and called in

    /// <summary>The regard at which this house hears a request from that one: a patron or the leader of one's bench hears
    /// sooner than a stranger.</summary>
    public static int HearsAt(World w, House mine, House theirs) => AskAbove.Above(w, mine.Id).Any(x => x.house.Id == theirs.Id) ? AskAbove.AskAt : AskRegard;

    /// <summary>The side a house would be asked to vote on a motion: the asker's own, which it has moved or declared.</summary>
    public static int SideOf(Motion m, string houseId) => m.ProposerHouseId == houseId ? 1 : m.Votes.GetValueOrDefault(houseId);

    /// <summary>Why this house cannot be had to vote as the asker votes on a motion, or null.</summary>
    public string? VoteRefusal(World w, House mine, House theirs, string motionId)
    {
        var m = w.Motions.FirstOrDefault(x => x.Id == motionId); if (m == null || !m.Open) return "no such motion before the Senate";
        int side = SideOf(m, mine.Id); if (side == 0) return "declare your own vote on it first: they would vote as you do";
        if (m.ProposerHouseId == theirs.Id) return side > 0 ? "it is their own motion: they vote for it already" : "it is their own motion: they will not vote against it";
        if (_motions.Def(m.Kind) is { Target: "house" } && m.TargetId == theirs.Id && Math.Sign(_senate.Lean(w, m, theirs.Id)) != side) return "the motion names their own house: they will not vote that way on it";
        return m.Votes.TryGetValue(theirs.Id, out int cast) && cast == side ? "they have declared that way already" : null;
    }

    public string? AskRefusal(World w, Character? me, House? theirs, string what, string motionId = "")
    {
        if (Parties(w, me, theirs, out var mine, out var head) is { } no) return no;
        if (what != Coin && what != Vote) return "no such thing to ask";
        if (w.AtWar(mine.Id, theirs!.Id)) return "you are at war with them";
        if (what == Vote && FeudSystem.Between(w, mine.Id, theirs.Id)) return "there is blood between your houses: they owe you nothing in the Senate";
        int regard = RegardOf(w, theirs, mine), needs = HearsAt(w, mine, theirs);
        if (regard < needs) return $"{head.Name} thinks {Signed(regard)} of you, and hears a request at {Signed(needs)} ({needs - regard} short)";
        if (WealthSystem.FavourOwed(w, mine.Id, theirs.Id)) return $"you owe {theirs.Name} a favour already: settle that, and ask then";
        int last = w.Counter(AskAbove.AskedKey(theirs.Id, mine.Id));
        if (last > 0 && w.Turn - last < AskAbove.EveryYears) return $"you asked {theirs.Name} in year {last}: not again before year {last + AskAbove.EveryYears}";
        if (what == Vote) return VoteRefusal(w, mine, theirs, motionId);
        int coin = AskAbove.CoinOf(theirs);
        return coin < AskCoinLeast || theirs.Treasury.Credits - coin < AskCoinKeeps ? $"{theirs.Name} has no coin to spare: it holds {Money.Held(theirs.Treasury)}, gives a sixth of that, and keeps {Money.Show(AskCoinKeeps)} by" : null;
    }
    public string AskSays(World w, House theirs, string what) =>
        (what == Coin ? $"{theirs.Name} gives you {Money.Credits(AskAbove.CoinOf(theirs))}." : $"{theirs.Name} declares its vote as yours is, on the motion you name.")
        + $" You then owe it a favour. It calls it in on the next motion it moves that does not strike at your house, where it expects your vote; or, short of coin with no motion of its own before the Senate, it asks coin of you instead: {WealthSystem.CoinCallSays(what == Coin ? AskAbove.CoinOf(theirs) : 0)}. You may not ask it again for {Counted.Years(AskAbove.EveryYears)}.";
    public void Ask(World w, Character me, House theirs, string what, string motionId = "")
    {
        var mine = w.House(me.HouseId)!; int given = 0;
        if (what == Coin)
        {
            int coin = AskAbove.CoinOf(theirs); given = coin; theirs.Treasury.Credits -= coin; mine.Treasury.Credits += coin;
            w.Log($"{mine.Name} asked {theirs.Name} for coin, and was given {Money.Credits(coin)}. It was a favour owed.");
        }
        else
        {
            var m = w.Motions.First(x => x.Id == motionId); int side = SideOf(m, mine.Id); m.Votes[theirs.Id] = side;
            w.Log($"{mine.Name} asked {theirs.Name} for its vote, and {theirs.Name} declared {(side > 0 ? "for" : "against")} the motion. It was a favour owed.");
        }
        w.WorldCounters[AskAbove.AskedKey(theirs.Id, mine.Id)] = Math.Max(1, w.Turn); Count(w, AskAbove.AskedCounter); WealthSystem.OweFor(w, mine.Id, theirs.Id);
        if (what == Coin) WealthSystem.Lent(w, mine.Id, theirs.Id, given);   // the coin caps what the favour may be called in for (C-27)
    }

    /// <summary>A favour owed is spent on a vote now before the Senate: the house that owes it declares as the caller votes.</summary>
    public string? CallVoteRefusal(World w, Character? me, House? theirs, string motionId)
    {
        if (Parties(w, me, theirs, out var mine, out _) is { } no) return no;
        if (!WealthSystem.FavourOwed(w, theirs!.Id, mine.Id)) return "they owe you nothing";
        if (WealthSystem.Apart(w, theirs.Id, mine.Id)) return w.AtWar(theirs.Id, mine.Id) ? "you are at war with them: what they owed you goes with the war" : "there is blood between your houses: they owe you nothing in the Senate";   // the favour lapses at the year's end (WealthSystem.LapseFavours)
        // on your own motion a favour owed is a vote already (WealthSystem.VotesFor), spent only if it changes the vote: calling it in would spend it for nothing
        if (w.Motions.FirstOrDefault(x => x.Id == motionId) is { Open: true } own && WealthSystem.VotesFor(w, own, theirs.Id)) return "it votes for your motion already: the favour is kept for one it would not vote for";
        if (BargainPending(w, mine.Id, theirs.Id) != null) return BargainPendingSays(theirs);
        return VoteRefusal(w, mine, theirs, motionId);
    }
    public void CallVote(World w, Character me, House theirs, string motionId)
    {
        var mine = w.House(me.HouseId)!; var m = w.Motions.First(x => x.Id == motionId); int side = SideOf(m, mine.Id);
        w.WorldCounters.Remove(WealthSystem.FavourKey(theirs.Id, mine.Id)); m.Votes[theirs.Id] = side; Count(w, WealthSystem.FavoursCalledKey); Remember(w, FavourKeptKind, theirs.Id, mine.Id);
        w.Log($"{me.Name} called in what {theirs.Name} owed: it declared {(side > 0 ? "for" : "against")} the motion, and owed nothing more.");
    }

    /// <summary>The player's word on a motion of that house, given in a vote for a vote (VotePledge.Bargain) and not yet counted, or null.
    /// While it waits, the vote that house owes for it votes for the player's own motions (WealthSystem.VotesFor), but is not called in
    /// on another house's motion nor named for money or a match: it was given for a word the chamber has not yet seen kept, and if the
    /// word is broken it is struck (MotionCounted).</summary>
    public static VotePledge? BargainPending(World w, string byHouseId, string toHouseId) =>
        w.VotePledges.FirstOrDefault(p => p.ByHouseId == byHouseId && p.ToHouseId == toHouseId && p.Bargain && w.Motions.Any(m => m.Id == p.MotionId && m.Open));
    public static string BargainPendingSays(House theirs) =>
        $"{theirs.Name} owes your house that vote for your word on its own motion, which is not counted yet: it votes for your own motions meanwhile, and can be called in otherwise once you have kept your side";

    /// <summary>The houses that owe the player's house a favour and could be called on a motion now before the Senate that strikes at
    /// it (a censure, an embargo, a break-up, a recall or a reconquest of it; WealthSystem.StrikesAt), each with the first such motion
    /// in the docket: not one it moved itself, not one it has declared against already (its vote is had without the favour), not while
    /// the two houses are at war, and not a house that has left the Reach and its Senate. Read by the report's gate
    /// (VoteMarks.FavoursToCallFlag) and by <see cref="CallInAgainst"/>.</summary>
    public static List<(House house, Motion motion)> CallableAgainst(World w, string mine)
    {
        var list = new List<(House, Motion)>();
        var against = SenateSystem.Docket(w).Where(m => WealthSystem.StrikesAt(m, mine)).ToList(); if (against.Count == 0) return list;
        foreach (var h in WealthSystem.OweMe(w, mine).Where(h => h.Id != mine && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && !WealthSystem.Apart(w, h.Id, mine) && BargainPending(w, mine, h.Id) == null))
            if (against.FirstOrDefault(m => m.ProposerHouseId != h.Id && !(m.Votes.TryGetValue(h.Id, out int cast) && cast < 0)) is { } m) list.Add((h, m));
        return list;
    }

    /// <summary>The night spent calling in favours before a motion against the house (a_censure_on_the_docket/call_in_favours): every
    /// house in <see cref="CallableAgainst"/> declares against the motion, as a favour called in on the house window does
    /// (<see cref="CallVote"/>), and owes nothing more. The count keeps a declared vote, so each is cast whatever the house leans. The
    /// player is told who, or that nobody could be called.</summary>
    /// <summary>What the night spent calling in favours costs (content/events/senate.json, a_censure_on_the_docket/call_in_favours).</summary>
    public const int CallInInfluence = 2;
    public static void CallInAgainst(World w, string mine)
    {
        var me = w.House(mine); if (me == null) return; var called = CallableAgainst(w, mine);
        // the report's gate is written again after every command (VoteMarks.Refresh), so this should not come; if it does, the night's influence is given back
        if (called.Count == 0) { if (w.Protagonist is { } head) w.PoolsFor(head.Id).Influence += CallInInfluence; w.Tell("info", $"No house that owes yours a favour could be called on the motion against your house, so none was called in, and the {CallInInfluence} influence the night would have cost is still yours.", "senate:chamber"); return; }
        foreach (var (h, m) in called)
        {
            w.WorldCounters.Remove(WealthSystem.FavourKey(h.Id, mine)); m.Votes[h.Id] = -1; Count(w, WealthSystem.FavoursCalledKey); Remember(w, FavourKeptKind, h.Id, mine);
            w.Log($"{h.Name} declared against the motion of {w.House(m.ProposerHouseId)?.Name ?? "its mover"}, as it owed {me.Name} a favour.");
        }
        var names = called.Select(x => x.house.Name).ToList(); string who = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        w.Tell("good", $"{who} owed your house a favour, and {(names.Count == 1 ? "declares" : "declare")} against the motion against your house. The {(names.Count == 1 ? "favour is" : "favours are")} spent, and the count takes {(names.Count == 1 ? "that vote" : "those votes")} as declared.", "senate:chamber", called[0].house.Id);
    }

    /// <summary>A debt called in from someone of another house (the_favor_called/call_it_in), paid with their house's vote where the player
    /// needs one: on the first motion now before the Senate that strikes at the player's house (against it), else the player's own (for
    /// it), else one the player has declared on (as the player did), on which their house has not declared that way. Not their own
    /// motion, nor one that strikes at their house; not between houses at war, nor from a house outside the Reach's Senate. The count
    /// keeps a declared vote. The player is told which, or that no motion wanted it. Returns the motion, or null.</summary>
    public static Motion? DebtPaid(World w, string mine, Character debtor, House theirs)
    {
        if (theirs.Id == mine || World.Outsider(theirs.Id)) return null;
        if (!PolitySystem.InReach(w, theirs.Id)) { w.Tell("info", $"{theirs.Name} has left the Reach and its Senate, so {debtor.Name} pays what {Pronoun.He(debtor)} owed in other ways: it has no vote to give.", "houses", theirs.Id); return null; }
        if (WealthSystem.Apart(w, theirs.Id, mine)) { w.Tell("info", w.AtWar(theirs.Id, mine) ? $"You are at war with {theirs.Name}, so {debtor.Name} pays what {Pronoun.He(debtor)} owed in other ways: a house at war with yours gives you no vote."
            : $"There is blood between your house and {theirs.Name}, so {debtor.Name} pays what they owed in other ways: it owes you nothing in the Senate.", "houses", theirs.Id); return null; }
        int Side(Motion m) => WealthSystem.StrikesAt(m, mine) ? -1 : m.ProposerHouseId == mine ? 1 : m.Votes.GetValueOrDefault(mine);
        var m = SenateSystem.Docket(w).Where(m => Side(m) != 0 && m.ProposerHouseId != theirs.Id && !WealthSystem.StrikesAt(m, theirs.Id) && m.Votes.GetValueOrDefault(theirs.Id) != Side(m))
            .OrderBy(m => WealthSystem.StrikesAt(m, mine) ? 0 : m.ProposerHouseId == mine ? 1 : 2).FirstOrDefault();
        if (m == null)
        {
            // nothing wants the vote now: the debt is kept as a vote their house owes yours, for your next motion ("something you can hold")
            if (!WealthSystem.FavourOwed(w, theirs.Id, mine) && !WealthSystem.FavourOwed(w, mine, theirs.Id))
            {
                WealthSystem.OweFor(w, theirs.Id, mine);
                w.Tell("good", $"No motion before the Senate wants the vote of {theirs.Name} now, so {debtor.Name} owes it instead: {theirs.Name} owes your house a vote. It votes for your next motion whichever way it leans, unless that motion strikes at it.", "houses", theirs.Id);
            }
            else w.Tell("info", $"No motion before the Senate wants the vote of {theirs.Name} now, and a favour stands between your houses already, so {debtor.Name} pays what {Pronoun.He(debtor)} owed in other ways.", "houses", theirs.Id);
            return null;
        }
        int side = Side(m); m.Votes[theirs.Id] = side;
        bool against = WealthSystem.StrikesAt(m, mine), own = m.ProposerHouseId == mine; string myName = w.House(mine)?.Name ?? "the house", mover = w.House(m.ProposerHouseId)?.Name ?? "another house";
        string what = against ? "the motion against your house" : own ? "your motion" : $"the motion of {mover}";
        w.Tell("good", $"{debtor.Name} pays what {Pronoun.He(debtor)} owed you with the vote of {theirs.Name}: it declares {(side > 0 ? "for" : "against")} {what}, and the count takes it as declared.", "senate:chamber", theirs.Id);
        w.Log($"{theirs.Name} declared {(side > 0 ? "for" : "against")} {(against ? $"the motion against {myName}" : own ? $"the motion of {myName}" : $"the motion of {mover}")}, as {debtor.Name} owed {myName}.");
        return m;
    }

    /// <summary>Has that house called in, for coin, the favour this one owes it, and not yet been answered?</summary>
    public static bool Called(World w, string owerHouseId, string toHouseId) => w.WorldCounters.ContainsKey(CalledKey(owerHouseId, toHouseId)) && WealthSystem.FavourOwed(w, owerHouseId, toHouseId);

    public string? AnswerRefusal(World w, Character? me, House? theirs, bool honour)
    {
        if (Parties(w, me, theirs, out var mine, out _) is { } no) return no;
        if (!Called(w, mine.Id, theirs!.Id)) return "they have asked nothing of you";
        int sum = WealthSystem.CoinCall(w, mine.Id, theirs.Id);
        return !honour || mine.Treasury.Credits >= sum ? null : $"needs {Money.Credits(sum)} and the house has {Money.Held(mine.Treasury)}";
    }
    /// <summary>The favour is called in for coin, and the house that owes it pays, or will not.</summary>
    public void Answer(World w, House mine, House theirs, bool honour, bool unanswered = false)
    {
        int sum = WealthSystem.CoinCall(w, mine.Id, theirs.Id);   // what was given and a quarter again, where coin was given (C-27)
        w.WorldCounters.Remove(CalledKey(mine.Id, theirs.Id)); w.WorldCounters.Remove(WealthSystem.FavourKey(mine.Id, theirs.Id));
        if (honour)
        {
            mine.Treasury.Credits -= sum; theirs.Treasury.Credits += sum; Regard(w, theirs, mine, WealthSystem.FavourKept, RegardBook.Favour);
            Count(w, WealthSystem.FavoursKeptKey); Remember(w, FavourKeptKind, mine.Id, theirs.Id, sum);
            w.Log($"{mine.Name} paid {theirs.Name} {Money.Credits(sum)}, as it was asked. The account between them was even.");
            return;
        }
        Regard(w, theirs, mine, -WealthSystem.FavourBroken, RegardBook.Favour); Count(w, WealthSystem.FavoursBrokenKey); Remember(w, FavourBrokenKind, mine.Id, theirs.Id);
        w.Log($"{theirs.Name} called in what {mine.Name} owed it, and {(unanswered ? "had no answer" : "was refused")}. {Head(w, theirs)?.Name ?? "Its head"} would remember it.");
        if (unanswered && mine.Id == w.Protagonist?.HouseId)
            w.Tell("warn", $"{theirs.Name} asked {Money.Credits(sum)} for the favour you owed it, and had no answer. Its head thinks {Signed(-WealthSystem.FavourBroken)} of you for it.", "houses", theirs.Id);
    }

    // ---------------------------------------------------------------- a vote pledged

    /// <summary>The way a house wants a motion to go, if it has enough at stake to take another's word on it: +1, -1 or 0.
    /// The house that moved it wants it carried; any other must lean <see cref="PledgeCares"/> or more.</summary>
    public int Wants(World w, Motion m, House theirs)
    {
        if (m.ProposerHouseId == theirs.Id) return 1;
        int lean = _senate.Lean(w, m, theirs.Id); return Math.Abs(lean) >= PledgeCares ? Math.Sign(lean) : 0;
    }
    /// <summary>How far one side of a motion stands ahead as the houses lean, leaving out one house's own seats (negative: behind).</summary>
    public int LeadWithout(World w, Motion m, int side, string houseId)
    {
        var (f, a) = _senate.Tally(w, m); int stance = _senate.Stance(w, m, houseId), seats = _senate.Weight(w, houseId);
        if (stance > 0) f -= seats; else if (stance < 0) a -= seats;
        return side > 0 ? f - a : a - f;
    }
    public static VotePledge? PledgeOn(World w, string byHouseId, string motionId) => w.VotePledges.FirstOrDefault(p => p.ByHouseId == byHouseId && p.MotionId == motionId);

    public string? PledgeRefusal(World w, Character? me, House? theirs, string motionId)
    {
        if (Parties(w, me, theirs, out var mine, out var head) is { } no) return no;
        if (WealthSystem.WontTake(w, me!, head) is { } wont) return wont;
        var m = w.Motions.FirstOrDefault(x => x.Id == motionId); if (m == null || !m.Open) return "no such motion before the Senate";
        if (m.ProposerHouseId == mine.Id) return "it is your own motion: nobody doubts how you will vote";
        if (_motions.Def(m.Kind) is { Target: "house" } && m.TargetId == mine.Id) return "the motion names your own house: nobody doubts how you will vote";
        if (PledgeOn(w, mine.Id, m.Id) is { } given) return $"your vote on it is {(given.Paid ? "bought by" : "pledged to")} {w.House(given.ToHouseId)?.Name ?? "another house"} already";
        int wants = Wants(w, m, theirs!); if (wants == 0) return $"{theirs!.Name} does not care enough how it goes to want your word on it";
        // a word that would break another promise on the same vote: gold taken to vote against it or stay away, or a favour its mover calls in at this count
        // only a vote for the war breaks the gold, either way it asked (ForeignGoldSystem.SettleCounted, TakeSays): a word against it does not
        if (w.GoldOffers.FirstOrDefault(o => o.MotionId == m.Id && o.HouseId == mine.Id && o.Answer == ForeignGoldSystem.Taken && o.Ask != ForeignGoldSystem.Withdraw) is { } gold && wants > 0)
            return $"you took gold from {gold.NationName} {ForeignGoldSystem.AskSays(gold)}: a word for it would break that";
        if (wants < 0 && m.ProposerHouseId != theirs!.Id && WealthSystem.FavourOwed(w, mine.Id, m.ProposerHouseId) && WealthSystem.CalledOn(w, mine.Id, m.ProposerHouseId) == m && w.House(m.ProposerHouseId) is { } mover)
            return $"you owe {mover.Name} a favour, and it is called in at this motion's count: a word against it would break that";
        int lead = LeadWithout(w, m, wants, mine.Id), seats = _senate.Weight(w, mine.Id);
        if (lead > PledgeLeadTimes * seats) return $"its side stands {lead} ahead without your {Counted.Seats(seats)}, and it does not need your word: it would at {PledgeLeadTimes * seats} or under";
        if (Remembered(w, PledgeBrokenKind, mine.Id, theirs!.Id).OrderByDescending(d => d.Turn).FirstOrDefault() is { } broke && w.Turn - broke.Turn < PledgeMemoryYears)
            return $"you broke your word to it in year {broke.Turn}: it takes no pledge of yours before year {broke.Turn + PledgeMemoryYears}";
        return WealthSystem.FavourOwed(w, theirs.Id, mine.Id) ? $"{theirs.Name} owes you a favour already, and will not owe two" : null;
    }
    // ---------------- a vote for a vote, both named (persona playtest, round 1, C-20) ----------------
    // "Back my Act and I back your petition": the player's vote for a motion the other house moved, for that house's vote for a motion
    // the player moved, each a word given on a vote (a VotePledge, Bargain) and judged at its count as any word is. The house takes the
    // bargain if its head thinks no worse of yours than TradeRegardAt and it leans no further against your motion than TradeLeanAt.
    // A word broken costs what a broken pledge costs, and the other side's word goes with it.

    public const int TradeRegardAt = 0, TradeLeanAt = -3;
    /// <summary>The value a trade is named by: its motion, then yours.</summary>
    public static string TradeValue(string theirMotionId, string myMotionId) => theirMotionId + ">" + myMotionId;
    private static (string theirs, string mine) TradeIds(string value) { int at = value.IndexOf('>'); return at < 0 ? (value, "") : (value[..at], value[(at + 1)..]); }

    public string? TradeRefusal(World w, Character? me, House? theirs, string value)
    {
        if (Parties(w, me, theirs, out var mine, out var head) is { } no) return no;
        var (tid, mid) = TradeIds(value);
        var tm = w.Motions.FirstOrDefault(x => x.Id == tid && x.Open && !x.Vetoed); if (tm == null || tm.ProposerHouseId != theirs!.Id) return $"{theirs!.Name} has no motion of its own before the Senate";
        var mm = w.Motions.FirstOrDefault(x => x.Id == mid && x.Open && !x.Vetoed); if (mm == null || mm.ProposerHouseId != mine.Id) return "your house has no motion of its own before the Senate to trade for";
        if (WealthSystem.StrikesAt(tm, mine.Id)) return "its motion strikes at your house";
        if (WealthSystem.StrikesAt(mm, theirs.Id)) return "your motion strikes at its house: it will not vote for it";
        if (PledgeOn(w, mine.Id, tm.Id) is { } given) return $"your vote on its motion is {(given.Paid ? "bought by" : "pledged to")} {w.House(given.ToHouseId)?.Name ?? "another house"} already";
        if (PledgeOn(w, theirs.Id, mm.Id) != null) return "its vote on your motion is promised already";
        if (WealthSystem.Apart(w, mine.Id, theirs.Id)) return w.AtWar(mine.Id, theirs.Id) ? "you are at war with it" : "there is blood between your houses";
        if (Remembered(w, PledgeBrokenKind, mine.Id, theirs.Id).OrderByDescending(d => d.Turn).FirstOrDefault() is { } broke && w.Turn - broke.Turn < PledgeMemoryYears)
            return $"you broke your word to it in year {broke.Turn}: it makes no bargain with you before year {broke.Turn + PledgeMemoryYears}";
        var (yes, why) = TradeAnswer(w, theirs, mine, head, mm);
        return yes ? null : why;
    }
    /// <summary>Whether the house would take the bargain, and why, in words: its head's regard of yours, and how it leans on your motion.</summary>
    public (bool yes, string why) TradeAnswer(World w, House theirs, House mine, Character theirHead, Motion mm)
    {
        var myHead = Economy.HeadOf(w, mine); int regard = myHead != null ? w.GetRelationship(theirHead.Id, myHead.Id)?.Disposition ?? 0 : 0;
        int lean = _senate.Lean(w, mm, theirs.Id);
        if (regard < TradeRegardAt) return (false, $"its head thinks ill of you ({Presentation.Regard.Signed(regard)}): it makes no bargain with your house");
        if (lean < TradeLeanAt) return (false, $"it leans {Presentation.Regard.Signed(lean)} against your motion: too far to trade its vote for it");
        return (true, $"its head thinks {Presentation.Regard.Signed(regard)} of you, and it leans {Presentation.Regard.Signed(lean)} on your motion: it will take the bargain");
    }
    public string TradeSays(World w, House theirs, string value)
    {
        var (tid, mid) = TradeIds(value); var tm = w.Motions.FirstOrDefault(x => x.Id == tid); var mm = w.Motions.FirstOrDefault(x => x.Id == mid);
        string tn = tm != null ? _senate.Describe(w, tm) : "its motion", mn = mm != null ? _senate.Describe(w, mm) : "your motion";
        return $"Your vote for its motion ({TrimDot(tn)}) for its vote for yours ({TrimDot(mn)}). Each is a word given on a vote, judged at that motion's count: "
            + $"kept, its head thinks {Presentation.Regard.Signed(PledgeKeptRegard)} of you; broken, {Presentation.Regard.Signed(-PledgeBrokenRegard)}, the other side's word goes with it, and the house makes no bargain with you for {Counted.Years(PledgeMemoryYears)}.";
    }
    private static string TrimDot(string s) => s.TrimEnd('.');
    public void TradeVotes(World w, Character me, House theirs, string value)
    {
        var mine = w.House(me.HouseId)!; var (tid, mid) = TradeIds(value);
        var tm = w.Motions.First(x => x.Id == tid); var mm = w.Motions.First(x => x.Id == mid);
        GiveWord(w, mine.Id, theirs.Id, tm, 1, bargain: true);
        GiveWord(w, theirs.Id, mine.Id, mm, 1, bargain: true);
        Remember(w, TradeKind, mine.Id, theirs.Id); Count(w, TradesKey);
        w.Log($"{mine.Name} and {theirs.Name} traded votes: each was for the other's motion.");
        if (mine.Id == w.Protagonist?.HouseId)
            w.Tell("good", $"A vote for a vote with {theirs.Name}: your vote is declared for its motion, and its vote for yours. Each word is judged at its motion's count; break yours and its word goes with it.", "senate:chamber", theirs.Id);
    }
    public const string TradeKind = "vote_trade", TradesKey = "vote_trades";

    public string PledgeSays(World w, Motion m, House theirs) =>
        $"{theirs.Name} wants it {(Wants(w, m, theirs) > 0 ? "carried" : "thrown out")}. Your vote is declared {(Wants(w, m, theirs) > 0 ? "for" : "against")} it. Vote so at the count and {theirs.Name} owes you a favour, and its head thinks {Signed(PledgeKeptRegard)} of you; "
        + $"change your vote and its head thinks {Signed(-PledgeBrokenRegard)} of you, and the house takes no pledge of yours for {Counted.Years(PledgeMemoryYears)}.";
    public void Pledge(World w, Character me, House theirs, string motionId)
    {
        var mine = w.House(me.HouseId)!; var m = w.Motions.First(x => x.Id == motionId); int side = Wants(w, m, theirs);
        GiveWord(w, mine.Id, theirs.Id, m, side);
        w.Log($"{mine.Name} gave {theirs.Name} its word: it voted {(side > 0 ? "for" : "against")} the motion.");
        // the reminder, as a word given in a report has it (VoteMarks.Word): the count is a year off, and the house page is not the Senate's
        if (mine.Id == w.Protagonist?.HouseId)
            w.Tell("warn", $"You gave {theirs.Name} your word: your vote on its motion is declared {(side > 0 ? "for" : "against")} it. Keep it at the count and {theirs.Name} owes you a favour, and its head thinks {Signed(PledgeKeptRegard)} of you; "
                + $"change it and its head thinks {Signed(-PledgeBrokenRegard)} of you, and the house takes no pledge of yours for {Counted.Years(PledgeMemoryYears)}." + VoteMarks.AgainstYourOwn(w, m, mine.Id, side), "senate:chamber", theirs.Id);
    }
    /// <summary>A word given on a vote: the pledge, judged at the count (<see cref="MotionCounted"/>), and the vote declared that way.
    /// Given here from the house's window, or in a report (a_vote_for_a_vote, VoteMarks.Bargains). <paramref name="paid"/>: a vote bought
    /// and paid for (VoteMarks.Sell), which kept leaves no favour owed.</summary>
    public static void GiveWord(World w, string byHouseId, string toHouseId, Motion m, int side, bool paid = false, bool bargain = false)
    {
        w.VotePledges.Add(new VotePledge { ByHouseId = byHouseId, ToHouseId = toHouseId, MotionId = m.Id, Side = side, Turn = w.Turn, Paid = paid, Bargain = bargain }); SenateSystem.Declare(w, m, byHouseId, side); Count(w, PledgesKey);   // the player's word is the head's own vote (C-01)
        if (byHouseId == w.Protagonist?.HouseId) VoteMarks.Wanted(w, byHouseId);   // the player's vote is given: no report asks it a second time
    }

    /// <summary>A motion struck from the docket before it was counted (a consul's veto, ElectionSystem.Veto; or withdrawn for foreign
    /// gold, ForeignGoldSystem; or gone with a house that is no more, <paramref name="gone"/>, HouseSystem): a word given on it is void,
    /// and a favour the player owes its mover was not called in there and waits for its next motion. The player is told both, since
    /// SenateSystem.Add told them this was where the favour was called in. Of a house that is gone, the favour goes with it at the
    /// year's end (WealthSystem.LapseFavours), and is told then.</summary>
    public static void Struck(World w, Motion m, House? gone = null)
    {
        string? mine = w.Protagonist?.HouseId; if (mine == null) return;
        foreach (var p in w.VotePledges.Where(p => p.MotionId == m.Id).OrderBy(p => p.ByHouseId, StringComparer.Ordinal).ThenBy(p => p.ToHouseId, StringComparer.Ordinal).ToList())
        {
            w.VotePledges.Remove(p);
            if (p.ByHouseId != mine || w.House(p.ToHouseId) is not { } to) continue;
            // a vote for a vote: their house still owes yours the vote it gave its word for, since the motion was struck and not your word broken
            string what = p.Paid ? $"The motion {to.Name} bought your vote on" : $"The motion you gave {to.Name} your word on", then = p.Paid ? "No vote is asked of you for what was paid."
                : p.Bargain && WealthSystem.FavourOwed(w, to.Id, mine) ? $"Your word on it is void; the vote {to.Name} owes your house for it still stands." : "Your word on it is void, and nothing is owed for it.";
            w.Tell("info", gone == null ? $"{what} was struck before the count. {then}" : gone.Id == to.Id ? $"{to.Name} is no more, and {char.ToLowerInvariant(what[0]) + what[1..]} has lapsed with it. {then}"
                : $"{what} has lapsed with {gone.Name}, which is no more. {then}", "houses", to.Id);
        }
        if (gone == null && m.ProposerHouseId != mine && WealthSystem.FavourOwed(w, mine, m.ProposerHouseId) && m.MovedFor != mine && !WealthSystem.StrikesAt(m, mine) && w.House(m.ProposerHouseId) is { } mover)
            w.Tell("info", $"The motion of {mover.Name} was struck before the count, so the favour you owe it was not called in. It waits for the next motion {mover.Name} moves.", "houses", mover.Id);
    }

    /// <summary>The other house's half of a vote for a vote, while it is still to come: its word on a motion of yours not yet counted
    /// (persona playtest, round 3: "the bargain is done both ways" said before the other house's vote, a year off, was cast). Null when
    /// nothing of it waits.</summary>
    private static string? TheirHalf(World w, House to, House by)
    {
        var q = w.VotePledges.FirstOrDefault(x => x.ByHouseId == to.Id && x.ToHouseId == by.Id && w.Motions.Any(mm => mm.Id == x.MotionId && mm.Open));
        var mo = q == null ? null : w.Motions.First(mm => mm.Id == q.MotionId);
        return mo == null ? null : $"its own half, its word on your motion, is kept or broken at that motion's count at the end of {(mo.ProposedTurn + 1 <= w.Turn ? "this year" : $"year {mo.ProposedTurn + 1}")}";
    }

    /// <summary>A motion is counted (called by the Senate when it is). Every vote pledged on it was kept or broken; and a
    /// house that voted against the motion of one that had threatened it has defied it. <paramref name="playerCast"/>: the player
    /// declared their house's vote before the count; a house left alone and counted by its lean has cast no vote of the player's,
    /// so it has defied nobody (as the patron and the bench read only a vote the player cast: SenateSystem.Resolve).</summary>
    public static void MotionCounted(World w, Motion m, bool playerCast = true)
    {
        string? mine = w.Protagonist?.HouseId;
        foreach (var p in w.VotePledges.Where(p => p.MotionId == m.Id).OrderBy(p => p.ByHouseId, StringComparer.Ordinal).ThenBy(p => p.ToHouseId, StringComparer.Ordinal).ToList())
        {
            w.VotePledges.Remove(p); var by = w.House(p.ByHouseId); var to = w.House(p.ToHouseId); if (by == null || to == null) continue;
            // a vote for a vote between houses now at war or in blood: the vote that house owed is void (WealthSystem.Apart), and so is the word given for it
            if (p.Bargain && WealthSystem.Apart(w, to.Id, by.Id))
            {
                w.WorldCounters.Remove(WealthSystem.FavourKey(to.Id, by.Id));
                if (by.Id == mine) w.Tell("info", $"{(w.AtWar(to.Id, by.Id) ? "You are at war with" : "There is blood between your house and")} {to.Name}: the vote for a vote is void both ways: {to.Name} owes your house no vote for it, and your vote on its motion was not judged.", "houses", to.Id);
                continue;
            }
            bool kept = m.Votes.GetValueOrDefault(by.Id) == p.Side;
            if (kept)
            {
                // a vote bought was paid for, and a word given in a bargain was the price of the vote that house owes already: nothing more is owed for either
                Regard(w, to, by, PledgeKeptRegard, RegardBook.Pledge); if (!p.Paid && !p.Bargain) WealthSystem.OweFor(w, to.Id, by.Id); Remember(w, PledgeKeptKind, by.Id, to.Id);
                if (by.Id == mine && p.Bargain) { w.Tell("good", $"You voted as you gave {to.Name} your word you would. Its head thinks {Signed(PledgeKeptRegard)} of you, and {(WealthSystem.FavourOwed(w, to.Id, by.Id) ? "the vote it owes your house for it stands" : TheirHalf(w, to, by) is { } half ? half : "the bargain is done both ways")}.", "houses", to.Id); w.Log($"{by.Name} gave {to.Name} its word on a vote, and kept it."); }
                else if (by.Id == mine && p.Paid) { w.Tell("good", $"You voted for the motion of {to.Name}, as it had bought your vote. Its head thinks {Signed(PledgeKeptRegard)} of you, and the bargain is done.", "houses", to.Id); w.Log($"{by.Name} gave {to.Name} the vote it had bought."); }
                else if (by.Id == mine) { w.Tell("good", $"You voted as you gave {to.Name} your word you would. Its head thinks {Signed(PledgeKeptRegard)} of you, and it owes your house a favour.", "houses", to.Id); w.Log($"{by.Name} gave {to.Name} its word on a vote, and kept it."); }
            }
            else
            {
                Regard(w, to, by, -PledgeBrokenRegard, RegardBook.Pledge); Remember(w, PledgeBrokenKind, by.Id, to.Id); Count(w, PledgesBrokenKey);
                w.Log(p.Paid ? $"{by.Name} took the price of its vote from {to.Name}, and did not give it." : $"{by.Name} gave {to.Name} its word on a vote, and did not keep it.");
                if (by.Id == mine) w.Tell("warn", p.Paid ? $"{to.Name} had bought your vote on its motion, and you did not give it. Its head thinks {Signed(-PledgeBrokenRegard)} of you, and it takes no word of yours on a vote for {Counted.Years(PledgeMemoryYears)}."
                    : $"You gave {to.Name} your word on a vote and did not keep it. Its head thinks {Signed(-PledgeBrokenRegard)} of you, and it takes no pledge of yours for {Counted.Years(PledgeMemoryYears)}.", "houses", to.Id);
                // a buyer cheated of its vote does not come back to call in another on the same bargain (a_bought_vote_called_in)
                if (p.Paid) foreach (var c in w.Characters.Values.Where(c => c.HouseId == to.Id)) c.Flags.Remove(VoteMarks.BoughtChar);
                // a vote for a vote: the word broken, the vote that house owed for it goes too (a_vote_for_a_vote, "the chamber will see whether both are paid")
                if (p.Bargain && WealthSystem.FavourOwed(w, to.Id, by.Id))
                {
                    w.WorldCounters.Remove(WealthSystem.FavourKey(to.Id, by.Id));
                    if (by.Id == mine) w.Tell("warn", $"{to.Name} will not give the vote it owed your house for a word you did not keep: it owes your house nothing now.", "houses", to.Id);
                    w.Log($"{to.Name} held that it owed {by.Name} nothing, since {by.Name} did not keep its side of the bargain.");
                }
                // a vote for a vote, both named (C-20): the other side's word on the breaker's motion, not yet counted, goes with it
                else if (p.Bargain && w.VotePledges.Where(q => q.Bargain && q.ByHouseId == to.Id && q.ToHouseId == by.Id).ToList() is { Count: > 0 } back)
                {
                    foreach (var q in back) { w.VotePledges.Remove(q); if (w.Motions.FirstOrDefault(x => x.Id == q.MotionId && x.Open) is { } bm && !bm.Declared.ContainsKey(to.Id)) bm.Votes.Remove(to.Id); }   // never a vote the player's head declared (C-01)
                    if (to.Id == mine) w.Tell("info", $"{by.Name} did not keep its side of the vote for a vote, so you are free of your word on its motion. Your vote stands as you declared it until you change it.", "senate:chamber", by.Id);
                    if (by.Id == mine) w.Tell("warn", $"You did not keep your side of the vote for a vote, so {to.Name} is no longer bound to vote for your motion: it votes as it leans.", "houses", to.Id);
                    w.Log($"{to.Name} held itself free of its word to {by.Name}, since {by.Name} did not keep its side of the bargain.");
                }
                // its side was given first (its motion held over past the count of yours): what it gave is not taken back, and the chamber knows who kept the bargain
                else if (p.Bargain && by.Id == mine)
                {
                    w.Tell("warn", $"{to.Name} had given your house the vote it owed for your word before its own motion was counted, and you did not keep your side: the bargain is written down as broken by you.", "houses", to.Id);
                    w.Log($"{to.Name} kept its side of a vote for a vote, and {by.Name} did not keep its own.");
                }
            }
        }
        // the player's house, threatened by the house that moved this, voted against it all the same: remembered for the threat's years,
        // whatever the fleets are now (the threat said "it will be remembered", and the house page "its head thinks -10 of you")
        if (playerCast && mine != null && m.ProposerHouseId != mine && w.House(mine) is { } me && w.House(m.ProposerHouseId) is { } mover && Threatened(w, me, mover) && m.Votes.GetValueOrDefault(mine) < 0)
        {
            Regard(w, mover, me, -DefiedRegard, RegardBook.Threat, DefiedDetail);   // its threat defied, not one of yours (round 4, politician W8)
            w.Tell("warn", $"You voted against the motion of {mover.Name}, which had told you what its fleets could do. Its head thinks {Signed(-DefiedRegard)} of you for it.", "houses", mover.Id);
        }
    }

    // ---------------------------------------------------------------- a threat

    /// <summary>What a house that is afraid of another does about a motion: it will not vote against what that house moves,
    /// nor for a motion aimed at it. It stays away instead. Returns what to add to its lean. The player's house votes as it
    /// pleases, afraid or not.</summary>
    /// <summary>Was this house threatened by that one within the threat's years (<see cref="CowedYears"/>), whatever their fleets are now.</summary>
    public static bool Threatened(World w, House h, House by) => w.WorldCounters.TryGetValue(PolitySystem.CowedKey(h.Id, by.Id), out int told) && w.Turn - told <= CowedYears;
    public static int CowedLean(World w, MotionDef? def, Motion m, string houseId, int lean, out string? of)
    {
        of = null; if (lean == 0 || houseId == w.Protagonist?.HouseId || w.House(houseId) is not { } h) return 0;
        if (lean < 0 && m.ProposerHouseId != houseId && w.House(m.ProposerHouseId) is { } mover && PolitySystem.Cowed(w, h, mover)) { of = mover.Name; return -lean; }
        if (lean > 0 && def is { Target: "house" } && def.Interest is "censure" or "embargo" or "breakup" or "recall" or "reconquest" && m.TargetId != houseId
            && w.House(m.TargetId) is { } struck && PolitySystem.Cowed(w, h, struck)) { of = struck.Name; return -lean; }
        return 0;
    }

    public string? ThreatRefusal(World w, Character? me, House? theirs)
    {
        if (Parties(w, me, theirs, out var mine, out _) is { } no) return no;
        if (w.AtWar(mine.Id, theirs!.Id)) return "you are at war with them already: the fleets speak for themselves";
        if (theirs.PatronId == mine.Id) return "it is your own client, and does as you wish already";
        int hulls = FleetSystem.StrengthOf(w, mine.Id), their = FleetSystem.StrengthOf(w, theirs.Id), need = ThreatOdds * Math.Max(1, their);
        if (hulls < need) return $"they are not afraid of you: it takes {ThreatOdds} hulls to their one, and you have {hulls} to their {their} ({need - hulls} short)";
        return PolitySystem.Cowed(w, theirs, mine) ? "they are afraid of you already" : null;
    }
    /// <summary>The patron whose displeasure a threat against this house brings: any patron it has that is not the one who threatens.</summary>
    public static House? Protector(World w, House theirs, House mine) => theirs.PatronId.Length > 0 && theirs.PatronId != mine.Id ? w.House(theirs.PatronId) : null;
    public string ThreatSays(World w, House mine, House theirs) =>
        $"Its head thinks {Signed(ThreatRegard)} of you. For {Counted.Years(CowedYears)}, while you keep twice its hulls, {theirs.Name} is afraid of you: {CowedDoes}"
        + (Protector(w, theirs, mine) is { } patron ? $" It is a client of {patron.Name}, whose head will think {Signed(-PatronDispleasure)} of you for it." : "");
    public const string CowedDoes = "it does not vote against what you move, nor for a motion that strikes at your house, and it goes with you if your region leaves the Reach.";
    public void Threat(World w, House mine, House theirs)
    {
        Regard(w, theirs, mine, ThreatRegard, RegardBook.Threat); w.WorldCounters[PolitySystem.CowedKey(theirs.Id, mine.Id)] = w.Turn; Count(w, ThreatsKey); Remember(w, ThreatKind, mine.Id, theirs.Id);
        w.Log($"{mine.Name} let {theirs.Name} understand what its fleets could do. {theirs.Name} would not stand in its way, and would not forget being told.");
        if (Protector(w, theirs, mine) is { } patron)
        {
            Regard(w, patron, mine, -PatronDispleasure, RegardBook.Threat, ClientDetail); w.Log($"{patron.Name}, whose client {theirs.Name} was, took it as said to itself.");
            if (mine.Id == w.Protagonist?.HouseId) w.Tell("warn", $"{patron.Name} is the patron of {theirs.Name}, and has heard what you said to its client. Its head thinks {Signed(-PatronDispleasure)} of you for it.", "houses", patron.Id);
        }
        if (theirs.Id == w.Protagonist?.HouseId)
            w.Tell("warn", $"{Head(w, mine)?.Name} of {mine.Name} lets you understand what its fleets could do to {(w.Fleets.Values.Any(f => f.OwnerId == theirs.Id) ? "yours" : "a house with none")}. Vote against what it moves and it will be remembered.", "houses", mine.Id);
    }

    // ---------------------------------------------------------------- a loan at interest

    public static HouseLoan? LoanBetween(World w, string lenderId, string borrowerId) => w.HouseLoans.FirstOrDefault(l => l.LenderId == lenderId && l.BorrowerId == borrowerId && l.Owed > 0);
    public static HouseLoan? LoanOwedBy(World w, string borrowerId) => w.HouseLoans.FirstOrDefault(l => l.BorrowerId == borrowerId && l.Owed > 0);
    /// <summary>The rate a house will bear: more the nearer it is to having nothing.</summary>
    public static int Bears(House theirs) => theirs.Treasury.Credits < 0 ? BearsInTheRed : theirs.Treasury.Credits < PinchedAt ? BearsPinched : BearsShort;
    /// <summary>The most a house can be lent: what would leave it owing <see cref="LoanIncomeYears"/> years of what it takes in.</summary>
    public int LendMost(World w, House theirs, int ratePct, House? lender = null) =>
        LoanSizes.Where(a => Terms(w, (lender?.Id ?? w.Protagonist?.HouseId) ?? "", theirs.Id, a, ratePct).owed <= LoanIncomeYears * Income(w, theirs)).DefaultIfEmpty(0).Max();
    public static int InstalmentOf(int owed) => Math.Max(1, (owed + LoanYears - 1) / LoanYears);
    /// <summary>A loan's terms, the one reckoning every screen, the plate, the loan made and its record read (the persona loop, round 2, L-03:
    /// "Panel 'it would owe you 600, 200 a year for 3 years' for 500; the button and the result say 550"): what is owed to the single credit,
    /// its hundreds, the yearly instalment and the odd single credits that ride on the last payment.</summary>
    public static (long exact, int owed, int instalment, int coin) Terms(World w, string lenderId, string borrowerId, int amount, int ratePct)
    {
        long exact = Lending.OwedExact(w, amount, ratePct, lenderId, borrowerId);
        return (exact, (int)(exact / Money.PerUnit), InstalmentOf((int)((exact + Money.PerUnit - 1) / Money.PerUnit)), (int)(exact % Money.PerUnit));
    }
    /// <summary>The terms in words: "it would owe you 550, 110 a year for 5 years".</summary>
    public static string TermsSays(World w, string lenderId, string borrowerId, int amount, int ratePct)
    {
        var t = Terms(w, lenderId, borrowerId, amount, ratePct);
        return $"it would owe you {Money.Exact(t.exact)}, {Lending.Schedule(t.owed, t.instalment, t.coin)}";
    }
    /// <summary>The rate a lender offers a borrower: the most the borrower bears (<see cref="Bears"/>), cut to what the Usury Law allows this
    /// lender, at one of the offered rates; 0 when the law allows none of them (the persona loop, round 2, L-04: "at 30 in the hundred: it would
    /// owe you 2,200", which is 10). The stated rate is the rate the sum is reckoned at.</summary>
    public static int OfferRate(World w, string lenderId, House borrower)
    {
        int most = Bears(borrower); if (SenateActs.LoanCap(w, lenderId, borrower.Id) is > 0 and var cap) most = Math.Min(most, cap);
        return LoanRates.Where(r => r <= most).DefaultIfEmpty(0).Max();
    }
    public static int RateRegard(int ratePct) => ratePct <= BearsShort ? KindRateRegard : ratePct <= BearsPinched ? FairRateRegard : HardRateRegard;

    public string? LendRefusal(World w, Character? me, House? theirs, int amount, int ratePct)
    {
        if (Parties(w, me, theirs, out var mine, out var head) is { } no) return no;
        if (!LoanSizes.Contains(amount) || !LoanRates.Contains(ratePct)) return "not a sum or a rate that is offered";
        if (w.AtWar(mine.Id, theirs!.Id)) return "you are at war with them: no house lends its enemy the coin for its war";   // (L-04)
        if (SenateActs.LendRefusal(w, mine.Id, ratePct) is { } usury) return usury;   // the cap binds a lender of the Reach, whoever it lends to
        if (WealthSystem.WontTake(w, me!, head) is { } wont) return wont;
        if (LoanOwedBy(w, theirs!.Id) is { } has) return has.LenderId == mine.Id ? $"they owe you {OwedCredits(has)} already" : $"they owe {OwedCredits(has)} to {w.House(has.LenderId)?.Name ?? "another house"}: a second lender wants the first paid";
        if (theirs.Treasury.Credits >= ShortAt && Borrowing.Want(w, theirs) == null) return $"{theirs.Name} is not short of coin: it holds {Money.Held(theirs.Treasury)}, and borrows only under {Money.Show(ShortAt)}";   // (or for a build, a war or a dowry that outruns its coin: Borrowing)
        if (ratePct > Bears(theirs)) return $"{head.Name} will not pay {ratePct} in the hundred: with {Money.Held(theirs.Treasury)} in hand, {Bears(theirs)} is the most it bears";
        int owed = Terms(w, mine.Id, theirs.Id, amount, ratePct).owed, income = Income(w, theirs);   // the one reckoning (L-03)
        if (owed > LoanIncomeYears * income) return $"{theirs.Name} takes in {Money.Credits(income)} a year and could not repay {Money.Show(owed)}: {(LendMost(w, theirs, ratePct, mine) is > 0 and var most ? $"it would borrow {Money.Show(most)} at the most" : "it can borrow nothing")}";
        return mine.Treasury.Credits >= amount ? null : $"needs {Money.Credits(amount)} and the house has {Money.Held(mine.Treasury)}";
    }
    public string LendSays(World w, House theirs, int amount, int ratePct)
    {
        var (exact, owed, each, coin) = Terms(w, w.Protagonist?.HouseId ?? "", theirs.Id, amount, ratePct);   // the player's house lends
        return $"{theirs.Name} would owe you {Money.Exact(exact)} credits, {Money.Show(amount)} and {Money.Exact(exact - (long)amount * Money.PerUnit)} of interest at {ratePct} in the hundred, and pay it into your treasury, {Lending.Schedule(owed, each, coin)}, when it has it. Its head would think {Signed(RateRegard(ratePct))} of you for the terms. "
            + "While it owes you it leans your way in the chamber.";
    }
    /// <summary>What is still owed on a loan between houses, to the single credit (500 at 10 in the hundred owe 550: K-14).</summary>
    public static long OwedExact(HouseLoan l) => (long)l.Owed * Money.PerUnit + (l.Owed > 0 ? l.OwedCoin : 0);
    public static string OwedCredits(HouseLoan l) => Money.Exact(OwedExact(l)) + " credits";
    /// <summary>The single credits paid with this year's instalment: the odd coin of the interest rides on the payment that clears the debt.</summary>
    public static int CoinWith(HouseLoan l, int due) => due > 0 && due >= l.Owed ? l.OwedCoin : 0;
    /// <summary>The loan is made: by the player's head, or by another house's steward.</summary>
    public HouseLoan Lend(World w, House lender, House borrower, int amount, int ratePct) => Make(w, lender, borrower, amount, ratePct);
    /// <summary>The loan itself, whoever makes it: the window, a steward, or a report's choice (VoteMarks.Answers, lend_where_it_matters).</summary>
    public static HouseLoan Make(World w, House lender, House borrower, int amount, int ratePct)
    {
        lender.Treasury.Credits -= amount; borrower.Treasury.Credits += amount; var (exact, owed, each, coin) = Terms(w, lender.Id, borrower.Id, amount, ratePct);
        var loan = new HouseLoan { LenderId = lender.Id, BorrowerId = borrower.Id, Lent = amount, RatePct = ratePct, Owed = owed, OwedCoin = coin, Instalment = each, Since = w.Turn };
        w.HouseLoans.Add(loan); Regard(w, borrower, lender, RateRegard(ratePct), RegardBook.Loan); Count(w, LoansMadeKey); Remember(w, LoanKind, lender.Id, borrower.Id, amount);
        string? mine = w.Protagonist?.HouseId;
        if (lender.Id == mine || borrower.Id == mine) w.Log($"{lender.Name} lent {borrower.Name} {Money.Credits(amount)} at {ratePct} in the hundred: {Money.Exact(exact)} was owed, {Lending.Schedule(owed, loan.Instalment, loan.OwedCoin)}.");
        return loan;
    }

    /// <summary>What a borrower pays this year on what it was lent: the instalment if its treasury holds it; if not, nothing,
    /// or whatever it has once the lender has pressed. Nothing passes between houses at war.</summary>
    public static int Due(World w, HouseLoan l)
    {
        var b = w.House(l.BorrowerId); if (b == null || w.House(l.LenderId) == null || l.Owed <= 0 || w.AtWar(l.LenderId, l.BorrowerId) || EdictSystem.DebtsAreStayed(w)) return 0;   // nothing falls due under a moratorium (docs/EDICTS.md)
        int pay = Math.Min(l.Instalment, l.Owed), have = b.Treasury.Credits;
        return have >= pay ? pay : l.Pressed ? Math.Max(0, have) : 0;
    }

    /// <summary>The year's instalments have been paid, or not (called by the economy once every house's books are done).</summary>
    public static void Paid(World w, IReadOnlyDictionary<HouseLoan, int> dues)
    {
        string? mine = w.Protagonist?.HouseId;
        foreach (var l in w.HouseLoans.OrderBy(l => l.LenderId, StringComparer.Ordinal).ThenBy(l => l.BorrowerId, StringComparer.Ordinal).ToList())
        {
            var lender = w.House(l.LenderId); var borrower = w.House(l.BorrowerId);
            if (lender == null || borrower == null)
            {
                w.HouseLoans.Remove(l);
                if (l.LenderId == mine && lender != null) w.Tell("warn", $"The house that owed you {OwedCredits(l)} is no more, and the debt with it.", "house:ledger");
                continue;
            }
            if (!dues.TryGetValue(l, out int paid)) continue;   // made since the year's books were opened: nothing falls due yet
            if (EdictSystem.DebtsAreStayed(w)) continue;   // a moratorium: the year is not missed, the debt waits
            int due = Math.Min(l.Instalment, l.Owed); l.Owed -= paid;
            if (l.Owed <= 0)
            {
                w.HouseLoans.Remove(l); Regard(w, borrower, lender, RepaidRegard, RegardBook.Loan); Count(w, LoansRepaidKey); Remember(w, RepaidKind, borrower.Id, lender.Id, l.Lent);
                if (lender.Id == mine) w.Tell("good", $"{borrower.Name} has paid back the last of what you lent it.", "houses", borrower.Id);
                continue;
            }
            if (paid >= due) { l.Missed = 0; continue; }
            l.Missed += 1;
            if (l.Pressed && l.Missed >= DefaultYears) { Default(w, l, lender, borrower); continue; }
            if (lender.Id == mine)
                w.Tell("warn", $"{borrower.Name} {(paid > 0 ? $"pays {Money.Credits(paid)} of" : "cannot pay")} this year's {Money.Credits(due)} on what you lent it: {Money.Exact(OwedExact(l))} is still owed. "
                    + (l.Pressed ? $"You have pressed for it: {Counted.MoreYears(DefaultYears - l.Missed)} of this and it is a default." : "Forgive the rest, or press for it, on its page."), "houses", borrower.Id);
        }
    }

    /// <summary>A pressed loan has gone <see cref="DefaultYears"/> years short: it is written off, and the Reach hears of it.</summary>
    private static void Default(World w, HouseLoan l, House lender, House borrower)
    {
        w.HouseLoans.Remove(l); LegitimacyBook.Move(w, borrower, -DefaultLegitimacy, LegitimacyBook.Scandal, $"Defaulted on a loan from {lender.Name}"); Regard(w, lender, borrower, -DefaultRegard, RegardBook.Loan);
        w.WorldCounters[VentureSystem.BadNameKey(borrower.Id)] = Math.Max(w.Counter(VentureSystem.BadNameKey(borrower.Id)), w.Turn + VentureSystem.BadNameYears);
        Count(w, LoansDefaultedKey); Remember(w, DefaultKind, borrower.Id, lender.Id, l.Owed, l.OwedCoin);
        w.Log($"{borrower.Name} had defaulted on what it owed {lender.Name}: {OwedCredits(l)} was written off, and every counting-house in the Reach had heard of it.");
        if (lender.Id == w.Protagonist?.HouseId)
            w.Tell("warn", $"{borrower.Name} has defaulted: the {OwedCredits(l)} it still owed you is written off. Its standing falls by {DefaultLegitimacy}, and for {Counted.Years(VentureSystem.BadNameYears)} every lender charges it more.", "houses", borrower.Id);
    }

    public string? ForgiveRefusal(World w, Character? me, House? theirs)
    {
        if (Parties(w, me, theirs, out var mine, out _) is { } no) return no;
        var l = LoanBetween(w, mine.Id, theirs!.Id); if (l == null) return "they owe you nothing";
        return l.Missed > 0 ? null : "they have missed no payment: there is nothing yet to forgive";
    }
    /// <summary>The lender lets the rest go: the borrower's head thinks the better of it, and the house owes a favour.</summary>
    public static void Forgive(World w, House lender, House borrower)
    {
        var l = LoanBetween(w, lender.Id, borrower.Id); if (l == null) return;
        w.HouseLoans.Remove(l); Regard(w, borrower, lender, ForgiveRegard, RegardBook.Loan); WealthSystem.OweFor(w, borrower.Id, lender.Id); Count(w, LoansForgivenKey); Remember(w, ForgivenKind, lender.Id, borrower.Id, l.Owed, l.OwedCoin);
        string? mine = w.Protagonist?.HouseId;
        if (lender.Id == mine || borrower.Id == mine) w.Log($"{lender.Name} forgave {borrower.Name} the {OwedCredits(l)} it still owed. It was a favour owed.");
    }
    public string? PressRefusal(World w, Character? me, House? theirs)
    {
        if (Parties(w, me, theirs, out var mine, out _) is { } no) return no;
        var l = LoanBetween(w, mine.Id, theirs!.Id); if (l == null) return "they owe you nothing";
        if (l.Pressed) return "you have pressed them already";
        if (EdictSystem.PressRefusal(w) is { } stayed) return stayed;
        return l.Missed > 0 ? null : "they have missed no payment";
    }
    /// <summary>The lender says it wants its money: the borrower pays what it has each year, and thinks the worse of the lender.</summary>
    public static void Press(World w, House lender, House borrower)
    {
        var l = LoanBetween(w, lender.Id, borrower.Id); if (l == null) return;
        l.Pressed = true; Regard(w, borrower, lender, -PressRegard, RegardBook.Loan); Remember(w, PressedKind, lender.Id, borrower.Id, l.Owed, l.OwedCoin);
        string? mine = w.Protagonist?.HouseId;
        if (lender.Id == mine || borrower.Id == mine) w.Log($"{lender.Name} pressed {borrower.Name} for the {OwedCredits(l)} it owed.");
    }

    // ---------------------------------------------------------------- what lasts

    /// <summary>What stands between two houses and is remembered, as the first sees it: favours each way, loans each way,
    /// gifts of late, whether either is afraid of the other, pledges and favours kept and broken. Each line with its tone
    /// ("good", "warn" or "").</summary>
    public List<(string text, string tone)> Lasting(World w, House mine, House theirs)
    {
        var list = new List<(string, string)>(); void Say(string text, string tone = "") => list.Add((text, tone));
        if (WealthSystem.FavourOwed(w, theirs.Id, mine.Id))
        { int since = w.Counter(WealthSystem.FavourKey(theirs.Id, mine.Id)); Say($"It owes you a favour, from year {since}. It votes for every motion you move, and the favour is spent on the first it would not have voted for of its own accord (not one that strikes at it); or call it in below. Unspent, it is forgotten in year {since + WealthSystem.FavourYears}. While your houses are at war or there is blood between them it is no vote, and it is forgotten at the year's end.", "good"); }
        if (WealthSystem.FavourOwed(w, mine.Id, theirs.Id))
        {
            int since = w.Counter(WealthSystem.FavourKey(mine.Id, theirs.Id));
            Say(Called(w, mine.Id, theirs.Id) ? $"You owe it a favour, and it has called it in: it asks {Money.Credits(WealthSystem.CoinCall(w, mine.Id, theirs.Id))}{WealthSystem.CoinCallWhy(w, mine.Id, theirs.Id, owerIsYou: true)}. Unanswered by the year's end, it is taken as refused."
                : $"You owe it a favour, from year {since}. It calls it in on the next motion it moves that does not strike at your house, where it expects your vote; or, short of coin with no motion of its own before the Senate, it asks coin instead: {(WealthSystem.GiftedFor(w, mine.Id, theirs.Id) > 0 ? Money.Credits(WealthSystem.CoinCall(w, mine.Id, theirs.Id)) + WealthSystem.CoinCallWhy(w, mine.Id, theirs.Id, owerIsYou: true) : WealthSystem.CoinCallSays(WealthSystem.LentFor(w, mine.Id, theirs.Id)))}. Uncalled, it is forgotten in year {since + WealthSystem.FavourYears}. While your houses are at war or there is blood between them it is not called, and it is forgotten at the year's end.", "warn");
        }
        if (LoanBetween(w, mine.Id, theirs.Id) is { } lent)
            Say($"You lent it {Money.Credits(lent.Lent)} in year {lent.Since} at {lent.RatePct} in the hundred: {Money.Exact(OwedExact(lent))} is still owed, {Money.Show(Math.Min(lent.Instalment, lent.Owed))} a year."
                + (lent.Missed > 0 ? $" It has gone {Counted.Years(lent.Missed)} short." : "") + (lent.Pressed ? $" You have pressed for it: {Counted.Years(DefaultYears)} short and it is a default." : ""), lent.Missed > 0 ? "warn" : "");
        if (LoanBetween(w, theirs.Id, mine.Id) is { } owe) Say($"It lent you {Money.Credits(owe.Lent)} in year {owe.Since}: {Money.Exact(OwedExact(owe))} is still owed.", "warn");
        if (theirs.Debt > 0 && theirs.LenderId == mine.Id) Say($"It owes your bank {Money.Credits(theirs.Debt)}.");
        if (mine.Debt > 0 && mine.LenderId == theirs.Id) Say($"You owe its bank {Money.Credits(mine.Debt)}.", "warn");
        if (w.WorldCounters.TryGetValue(PolitySystem.CowedKey(theirs.Id, mine.Id), out int told) && w.Turn - told <= CowedYears)
            Say(PolitySystem.Cowed(w, theirs, mine) ? $"It has been afraid of you since year {told}, and is until year {told + CowedYears} while you keep twice its hulls: {CowedDoes}"
                : $"You threatened it in year {told}. It is not afraid now: you have not twice its hulls.", PolitySystem.Cowed(w, theirs, mine) ? "good" : "");
        if (w.WorldCounters.TryGetValue(PolitySystem.CowedKey(mine.Id, theirs.Id), out int toldMe) && w.Turn - toldMe <= CowedYears)
            Say($"It threatened you in year {toldMe}. Until year {toldMe + CowedYears}, vote against what it moves and its head thinks {Signed(-DefiedRegard)} of you.", "warn");
        foreach (var p in w.VotePledges.Where(p => p.ByHouseId == mine.Id && p.ToHouseId == theirs.Id).OrderBy(p => p.MotionId, StringComparer.Ordinal))
            if (w.Motions.FirstOrDefault(m => m.Id == p.MotionId) is { } pm) Say($"Your vote is {(p.Paid ? "bought by" : "pledged to")} it, {(p.Side > 0 ? "for" : "against")} this motion: {_senate.Describe(w, pm)}");
        var sent = Remembered(w, GiftKind, mine.Id, theirs.Id).Where(d => w.Turn - d.Turn <= GiftsShownYears).OrderByDescending(d => d.Turn).ToList();
        if (sent.Count > 0) Say("You sent it " + string.Join(", ", sent.Take(4).Select(d => $"{Money.Credits(d.Amount)} in year {d.Turn}")) + (sent.Count > 4 ? ", and more before" : "") + ".");
        var got = w.Heirlooms.Where(h => h.FromHouseId == theirs.Id && h.Kind is WealthSystem.Plate or WealthSystem.Orrery && w.Char(h.HolderId)?.HouseId == mine.Id).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        if (got.Count > 0) Say("It sent your house " + string.Join(" and ", got.Take(3).Select(h => h.Name)) + ".");
        int Times(string kind, string from, string to) => Remembered(w, kind, from, to).Count();
        int kept = Times(PledgeKeptKind, mine.Id, theirs.Id), broken = Times(PledgeBrokenKind, mine.Id, theirs.Id);
        if (kept + broken > 0) Say($"Your word to it on a vote: kept {Counted.Times(kept)}, broken {Counted.Times(broken)}.", broken > 0 ? "warn" : "good");
        int honoured = Times(FavourKeptKind, mine.Id, theirs.Id), refused = Times(FavourBrokenKind, mine.Id, theirs.Id);
        if (honoured + refused > 0) Say($"Favours it called in: honoured {Counted.Times(honoured)}, refused {Counted.Times(refused)}.", refused > 0 ? "warn" : "good");
        if (Times(FavourKeptKind, theirs.Id, mine.Id) is > 0 and var paid) Say($"Favours it owed you and paid with its vote: {Counted.Times(paid)}.", "good");
        foreach (var d in w.Dealings.Where(d => d.Kind == ForgivenKind && d.FromHouseId == mine.Id && d.ToHouseId == theirs.Id || d.Kind is DefaultKind or RepaidKind && d.FromHouseId == theirs.Id && d.ToHouseId == mine.Id).OrderByDescending(d => d.Turn).Take(3))
            Say(d.Kind == ForgivenKind ? $"You forgave it {Money.Exact((long)d.Amount * Money.PerUnit + d.Coin)} credits in year {d.Turn}." : d.Kind == DefaultKind ? $"It defaulted on {Money.Exact((long)d.Amount * Money.PerUnit + d.Coin)} credits it owed you in year {d.Turn}." : $"It paid back in year {d.Turn} the {Money.Credits(d.Amount)} you lent it.", d.Kind == DefaultKind ? "warn" : "");
        // the names the player wrote down (censured/remember_who_voted, the_motion_thrown_out/note_who_voted)
        foreach (var d in w.Dealings.Where(d => d.Kind is VotedCensureKind or VotedDownKind or VotedAgainstYoursKind && d.FromHouseId == theirs.Id && d.ToHouseId == mine.Id).OrderByDescending(d => d.Turn).Take(3))
            Say(d.Kind == VotedCensureKind ? $"It voted for the censure of your house in year {d.Turn}, and you wrote the name down." : d.Kind == VotedDownKind ? $"It voted your motion down in year {d.Turn}, and you wrote the name down."
                : $"It voted against a motion for your house in year {d.Turn}, and you wrote the name down.", "warn");
        list.AddRange(HouseTradeSystem.Remembered(w, mine, theirs));   // what was bought and sold, and standing deals struck, kept and broken (docs/WEALTH.md, "Trade between houses")
        return list;
    }

    // ---------------------------------------------------------------- the year

    public void Tick(World w)
    {
        string? mine = w.Protagonist?.HouseId;
        w.Dealings.RemoveAll(d => w.Turn - d.Turn > RememberYears || w.House(d.FromHouseId) == null || w.House(d.ToHouseId) == null);
        // past the most kept, the oldest go first; but not a word on a vote, broken or kept, younger than the years a broken one bars
        // another pledge for, since PledgeRefusal reads it (docs/WEALTH.md: "takes no pledge of yours for eight years") and a word kept is
        // remembered as long (docs/LIFE.md, "Kin by marriage, and loyalty to the bench")
        if (w.Dealings.Count > RememberMost)
        {
            var drop = w.Dealings.Where(d => !(d.Kind is PledgeBrokenKind or PledgeKeptKind && w.Turn - d.Turn < PledgeMemoryYears)).Take(w.Dealings.Count - RememberMost).ToHashSet();
            w.Dealings.RemoveAll(drop.Contains);
        }
        // a pledge on a motion that never came to a count is void
        w.VotePledges.RemoveAll(p => w.Motions.FirstOrDefault(m => m.Id == p.MotionId) is not { Open: true });
        // a threat that has run its years is forgotten
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith("cowed:", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
            if (w.Turn - w.Counter(key) > CowedYears) w.WorldCounters.Remove(key);
        CallsForCoin(w, mine);
        OthersAnswerLoans(w, mine);
        OthersLend(w, mine);
        OthersThreaten(w, mine);
    }

    /// <summary>A house the player owes a favour to, and that is short of coin with no motion of its own to spend it on, asks
    /// for coin instead. The asking stands for a year; unanswered, it is taken as refused.</summary>
    private void CallsForCoin(World w, string? mine)
    {
        var me = mine != null ? w.House(mine) : null; if (me == null) return;
        foreach (var key in w.WorldCounters.Keys.Where(k => k.StartsWith("favour_called:" + me.Id + ">", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            var to = w.House(key[(key.IndexOf('>') + 1)..]);
            if (to == null || !WealthSystem.FavourOwed(w, me.Id, to.Id)) { w.WorldCounters.Remove(key); continue; }   // lapsed, or the house is gone
            if (w.Counter(key) < w.Turn) Answer(w, me, to, honour: false, unanswered: true);
        }
        foreach (var to in WealthSystem.IOwe(w, me.Id))
        {
            var head = Head(w, to); if (head?.Alive != true || World.Outsider(to.Id) || Called(w, me.Id, to.Id) || w.AtWar(me.Id, to.Id)) continue;
            if (w.Turn - w.Counter(WealthSystem.FavourKey(me.Id, to.Id)) < 1 || to.Treasury.Credits >= CallsCoinAt || w.Motions.Any(m => m.Open && m.ProposerHouseId == to.Id)) continue;
            w.WorldCounters[CalledKey(me.Id, to.Id)] = w.Turn; Count(w, CoinCallsKey);
            int lent = WealthSystem.LentFor(w, me.Id, to.Id), gifted = WealthSystem.GiftedFor(w, me.Id, to.Id);
            w.Tell("warn", $"{head.Name} of {to.Name} calls in the favour you owe: the house is short of coin, and asks {Money.Credits(WealthSystem.CoinCall(w, me.Id, to.Id))}{(gifted > 0 ? $", a quarter of the {Money.Credits(gifted)} it gave as a gift" : lent > 0 ? $", the {Money.Credits(lent)} it gave and a quarter again, as was said when you took it" : ", what a favour owed is called in for by a house short of coin")}. Its report asks for your answer; unanswered by the year's end, it is taken as refused.", "houses", to.Id);
        }
    }

    /// <summary>A house other than the player's that is owed and has not been paid: a friend or a patron forgives, anyone else presses.</summary>
    private static void OthersAnswerLoans(World w, string? mine)
    {
        if (EdictSystem.DebtsAreStayed(w)) return;   // no creditor presses under a moratorium
        foreach (var l in w.HouseLoans.Where(l => l.LenderId != mine && l.Missed > 0 && !l.Pressed).OrderBy(l => l.LenderId, StringComparer.Ordinal).ThenBy(l => l.BorrowerId, StringComparer.Ordinal).ToList())
        {
            var lender = w.House(l.LenderId); var borrower = w.House(l.BorrowerId); if (lender == null || borrower == null) continue;
            if (borrower.PatronId == lender.Id || RegardOf(w, lender, borrower) >= OthersForgiveAt) Forgive(w, lender, borrower); else Press(w, lender, borrower);
        }
    }

    /// <summary>Other houses lend to each other the same way: one with next to nothing in hand is lent a small sum by the
    /// richest house that is its patron, or whose head thinks well of its own, or that sits on its bench and thinks no ill of
    /// it; at the lowest rate. They do not lend to the player's house, which borrows of their banks.</summary>
    private void OthersLend(World w, string? mine)
    {
        bool Lends(House h) => h.Id != mine && !World.Outsider(h.Id) && Head(w, h)?.Alive == true;
        foreach (var b in w.Houses.Values.Where(h => Lends(h) && h.Treasury.Credits < OthersBorrowAt && LoanOwedBy(w, h.Id) == null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            // one that was let off, or that defaulted, is not lent to again for some years
            if (w.Dealings.Any(d => w.Turn - d.Turn < OthersLendAgainYears && (d.Kind == ForgivenKind && d.ToHouseId == b.Id || d.Kind == DefaultKind && d.FromHouseId == b.Id))) continue;
            var bench = FactionSystem.Of(w, b.Id);
            var lender = w.Houses.Values.Where(l => Lends(l) && l.Id != b.Id && l.Treasury.Credits >= OthersLendFrom && !w.AtWar(l.Id, b.Id) && LoanOwedBy(w, l.Id) == null
                    && (b.PatronId == l.Id || RegardOf(w, l, b) >= OthersLendRegard || bench != null && RegardOf(w, l, b) >= 0 && FactionSystem.Of(w, l.Id)?.Id == bench.Id))
                .OrderByDescending(l => l.Treasury.Credits).ThenBy(l => l.Id, StringComparer.Ordinal).FirstOrDefault();
            if (lender == null) continue;
            int amount = Math.Min((Math.Max(0, -b.Treasury.Credits) / Lending.Step + 1) * Lending.Step, lender.Treasury.Credits / OthersLendPart / Lending.Step * Lending.Step);
            if (amount >= Lending.Step && Lending.Owed(w, amount, OthersRate, lender.Id, b.Id) <= LoanIncomeYears * Income(w, b)) Lend(w, lender, b, amount, OthersRate);
        }
    }

    /// <summary>A hard head with three times the hulls of a house it thinks ill of sometimes says what its fleets could do.
    /// The player's house is told, and votes as it pleases; what it risks is that head's regard.</summary>
    private void OthersThreaten(World w, string? mine)
    {
        foreach (var a in w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList())
        {
            var head = Head(w, a); if (head?.Alive != true || !HardHeads.Any(t => head.NatureTraits.Contains(t))) continue;
            int hulls = FleetSystem.StrengthOf(w, a.Id); if (hulls < ThreatOdds || Hash($"{a.Id}:{w.Turn}:threat") / 7 % OthersThreatenOneIn != 0) continue;
            var target = w.Houses.Values.Where(h => h.Id != a.Id && !World.Outsider(h.Id) && Head(w, h)?.Alive == true && h.PatronId != a.Id && !w.AtWar(h.Id, a.Id)
                    && hulls >= ThreatOdds * Math.Max(1, FleetSystem.StrengthOf(w, h.Id)) && !PolitySystem.Cowed(w, h, a) && RegardOf(w, a, h) <= OthersThreatenAt)
                .OrderBy(h => RegardOf(w, a, h)).ThenBy(h => h.Id, StringComparer.Ordinal).FirstOrDefault();
            if (target != null) Threat(w, a, target);
        }
    }
    public static readonly string[] HardHeads = { "Ruthless", "Cruel", "Arrogant", "Vengeful" };
}
