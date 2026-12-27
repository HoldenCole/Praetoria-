using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A suit that names the player's house (docs/PLAYTHROUGH.md 12: "the courts fine the player every year in silence": no notice,
/// no sum, and nothing to do about it). A case before another house's praetor that names the player's house is not decided the
/// year it is brought: it stands on the docket for a year, with who brought it, over what and for how much, and in that year the
/// head may come to terms out of court or send someone of the house to plead. Every ruling that touches the house is kept.
/// </summary>
public static partial class LadderSystem
{
    public const string SettledOut = "settled_out", Lapsed = "lapsed";
    public const int PleadInfluence = 1;
    /// <summary>An advocate this much better than the other side's turns a doubtful case; one of this craft keeps a praetor to the law.</summary>
    public const int AdvocateEdge = 2, AdvocateHolds = 8;

    public static int Craft(Character? c) => c == null ? 0 : c.Skill("law") + c.Skill("oratory");
    /// <summary>Whether the law in a suit is plain: the kind an advocate told to settle what is lost will settle.</summary>
    public static bool PlainlyRead(OfficeBusiness b) => WeightOf(b) == Plain;
    public static string OtherIn(OfficeBusiness b, string houseId) => b.HouseA == houseId ? b.HouseB : b.HouseA;

    /// <summary>The suits naming a house that wait to be heard: those brought against it, and those it brought.</summary>
    public static List<OfficeBusiness> SuitsNaming(World w, string houseId) =>
        w.OfficeWork.Where(b => b.Held && b.Choice.Length == 0 && b.Kind == Case && (b.HouseA == houseId || b.HouseB == houseId)).OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
    /// <summary>What a suit is over, in words: a debt says whose, how much and since when ("a debt (House Calderon borrowed 3,000 credits of
    /// House Vane in year 4, and owes 2,100 credits still)"; persona playtest round 1, H-21).</summary>
    public static string MatterOf(OfficeBusiness b) => MatterSays(b).Length == 0 ? "a quarrel between the two houses"
        : b.Matter == "debt" && b.Record.Length > 0 ? $"a debt ({b.Record})" : MatterSays(b);
    /// <summary>How the law stands for a house in a suit, in words, with what the pleader it has sent will do to it at the hearing
    /// (persona playtest round 1, H-16: the forecast stayed "it leans against you" after a pleader was sent who would turn it).
    /// <para>For the chronicle (<paramref name="chronicle"/>), in the third person, the house by name (persona playtest, round 3: "If anything
    /// it leans against you" in the record); and the head who pleads it is "you" to the player.</para></summary>
    public static string LawFor(World w, OfficeBusiness b, string houseId, bool chronicle = false)
    {
        string name = w.House(houseId)?.Name ?? "the house";
        string law = (WeightOf(b) == Plain ? "The law, read plainly, is " : WeightOf(b) == Arguable ? "The law is arguable, and leans " : "The law is doubtful, and if it leans at all it leans ") + (b.RightId == houseId ? "with " : "against ") + (chronicle ? name : "you") + ".";
        if (WeightOf(b) != Doubtful || b.RightId == houseId || !Pleads(w, b, houseId)) return law;
        // whoever pleads it, one of the house or an advocate hired, with witnesses gathered counted (round 3)
        var adv = PleaderSent(w, b, houseId); int ours = SuitPleading(w, b, houseId), theirs = Craft(Advocate(w, OtherIn(b, houseId)));
        bool you = !chronicle && adv?.Id == w.ProtagonistId;
        string who = you ? "you" : PleadsWho(w, b, houseId, chronicle);
        return law + (ours >= theirs + AdvocateEdge ? $" With {who} pleading (law and oratory {ours} against {theirs}), it turns {(chronicle ? name + "'s" : "your")} way at the hearing."
            : $" {(you ? "You plead" : Capital(who) + " pleads")} it with law and oratory {ours}; it would take {theirs + AdvocateEdge} to turn it.");
    }
    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
    /// <summary>Whether anybody pleads the house's side of a held suit: one of the house sent, or an advocate hired.</summary>
    public static bool Pleads(World w, OfficeBusiness b, string houseId) => PleaderSent(w, b, houseId) != null || (houseId == w.Protagonist?.HouseId && b.Hired > 0);
    /// <summary>Who pleads the house's side, in words: the one sent, or "the advocate you hired"; for the chronicle, in the third person,
    /// "the advocate House Voss hired".</summary>
    public static string PleadsWho(World w, OfficeBusiness b, string houseId, bool chronicle = false) =>
        PleaderSent(w, b, houseId)?.Name ?? (chronicle ? $"the advocate {w.House(houseId)?.Name ?? "the house"} hired" : "the advocate you hired");
    /// <summary>What the house's side of a held suit pleads with, all told: whoever it sent (with the bar retained behind its own advocate),
    /// an advocate hired and witnesses gathered (the persona loop, round 3); nought with nobody pleading.</summary>
    public static int SuitPleading(World w, OfficeBusiness b, string houseId) =>
        (PleaderSent(w, b, houseId) is { } adv ? PleaderCraft(w, houseId, adv) : 0) + (houseId == w.Protagonist?.HouseId ? b.Hired + b.Witnesses : 0);
    /// <summary>The pleader a house has sent to a suit, while they live and are of the house.</summary>
    public static Character? PleaderSent(World w, OfficeBusiness b, string houseId) => w.Char(b.AdvocateId) is { Alive: true } a && a.HouseId == houseId ? a : null;
    /// <summary>A pleader's law and oratory, with the bar retained behind the house's own advocate.</summary>
    public static int PleaderCraft(World w, string houseId, Character adv) => Craft(adv) + (HouseholdSystem.IsAdvocateOf(w, houseId, adv.Id) ? w.Counter(HouseholdSystem.CounselEdgeKey(houseId)) : 0);
    /// <summary>Whether the pleader the house has sent turns the doubtful law its way at the hearing, as the hearing reckons it.</summary>
    public static bool PleaderTurns(World w, OfficeBusiness b, string houseId) =>
        WeightOf(b) == Doubtful && b.RightId != houseId && Pleads(w, b, houseId) && SuitPleading(w, b, houseId) >= Craft(Advocate(w, OtherIn(b, houseId))) + AdvocateEdge;

    /// <summary>A case naming the player's house is brought: it waits a year, and the house is told.</summary>
    private static void HoldOver(World w, Character judge, OfficeBusiness b, string mine)
    {
        b.Held = true; var other = w.House(OtherIn(b, mine));
        if (other != null) { b.PlaintiffId = other.Id; PayFee(w, other, Math.Min(FeeOf(StakeOf(b)), Math.Max(0, other.Treasury.Credits))); }   // the same fee the player's house pays to bring one
        w.Log($"{other?.Name ?? "A house"} brought a suit against {w.House(mine)?.Name} over {MatterOf(b)}: {Money.Credits(StakeOf(b))} turned on it. {judge.Name}, praetor, heard it at the year's end. {LawFor(w, b, mine, chronicle: true)}");
    }

    /// <summary>The praetor who hears a waiting suit: the one it was given to while they still sit as praetor, of neither house; else
    /// another of neither house who sits (<see cref="Bench"/>). A praetor whose seat has ended hears nothing (persona playtest E2: a
    /// suit "heard by Lavinia Lucent", who was no longer on the bench).</summary>
    public static Character? JudgeOf(World w, OfficeBusiness b) =>
        w.Char(b.HolderId) is { Alive: true } j && Seat(w, j.Id)?.OfficeId == Praetor && j.HouseId != b.HouseA && j.HouseId != b.HouseB ? j : Bench(w, b.HouseA, b.HouseB);

    /// <summary>The suits held from last year are heard, before this year's business is made.</summary>
    private static void HearHeld(World w, OfficeCatalog offices)
    {
        var mine = w.Protagonist?.HouseId;
        foreach (var b in w.OfficeWork.Where(b => b.Held && b.Choice.Length == 0 && b.Turn < w.Turn).OrderBy(b => b.Id, StringComparer.Ordinal).ToList())   // one brought this year waits for the next
        {
            var judge = JudgeOf(w, b);
            if (judge != null && judge.Id != b.HolderId)   // another praetor of neither house takes it up, and the house is told who
            {
                var was = w.Char(b.HolderId); b.HolderId = judge.Id;
                string why = was == null ? "" : !was.Alive ? "was dead" : Seat(w, was.Id)?.OfficeId != Praetor ? "no longer sat on the bench" : "was now of one of the two houses";
                w.Log($"{judge.Name}, praetor, took up the suit over {MatterOf(b)}{(why.Length > 0 ? $": {was!.Name} {why}" : "")}.");
            }
            if (judge is not { Alive: true } || mine == null)
            {
                b.Choice = Lapsed; w.Log($"The suit over {MatterOf(b)} lapsed: the praetor who was to hear it was gone.");
                if (mine != null) w.Tell("info", $"The suit with {w.House(OtherIn(b, mine))?.Name} over {MatterOf(b)} has lapsed: the praetor who was to hear it is gone, and no other sits who could.", "senate:ladder");
                continue;
            }
            string choice = Inclination(w, judge, b); string other = OtherIn(b, mine); var adv = PleaderSent(w, b, mine);
            // a praetor for sale takes the gift of the richer house that offers one: the player's house offers one only by leaning on the
            // judge, never unasked (the playtest of 2026-12, veteran B7: "The gift Domitia Valmont, praetor, took of you ... −1,000. I never
            // chose to bribe her"); with no gift offered, the praetor goes by the law
            if (choice == Gift && Giver(w, b) == null) choice = WeightOf(b) == Doubtful ? Settle : Law;
            if (Pleads(w, b, mine))
            {
                int ours = SuitPleading(w, b, mine), theirs = Craft(Advocate(w, other)); string who = PleadsWho(w, b, mine, chronicle: true);   // the house's own advocate, with a bar retained behind them, an advocate hired and witnesses
                if (WeightOf(b) == Doubtful && b.RightId == other && ours >= theirs + AdvocateEdge)
                { b.RightId = mine; w.Log($"{Capital(who)} argued the suit over {MatterOf(b)} better than {w.House(other)?.Name}'s pleader, and where the law was doubtful it now leaned to {w.House(mine)?.Name}."); if (adv != null) LifeSystem.Note(w, adv, "office", "Pleaded for the house and turned a doubtful case."); }
                if (choice is Friend or Gift && b.RightId == mine && ours >= AdvocateHolds && BoughtWinner(w, b, judge) == null)
                { choice = Law; w.Log($"{judge.Name}, praetor, would have found another way, and with {who} pleading in open court did not dare."); }
            }
            // a praetor who goes by the law reads it the way it leans as often as its weight says, and the house's pleading moves it (SuitOdds says it before)
            if (choice is Law or Settle && ReadOtherWay(w, b, mine))
            {
                string was = b.RightId; b.RightId = OtherIn(b, was);
                w.Log($"{judge.Name}, praetor, read the law in the suit over {MatterOf(b)} the other way: it was thought to lean to {w.House(was)?.Name}, and {Pronoun.He(judge)} found it with {w.House(b.RightId)?.Name}.");
            }
            Decide(w, offices, judge, choice, b);
            if (adv != null && HouseholdSystem.IsAdvocateOf(w, mine, adv.Id) && b.WinnerId.Length > 0) HouseholdSystem.AdvocateHeard(w, b.WinnerId == mine);
        }
    }

    /// <summary>A ruling that touched the player's house is written down where the house can find it: what was paid, and what was owed.</summary>
    private static void Judged(World w, string judge, string winner, string loser, int sum, OfficeBusiness? b, string how, string kind = "suit", int set = 0)
    {
        var mine = w.Protagonist?.HouseId; if (mine == null || (winner != mine && loser != mine)) return;
        if (kind == "suit" && sum > 0)   // what moved, named in the year's book: a line of the turn besides of its own, not folded into "offices" (the Paradox player's E-01)
        {
            string on = how == BladeHow ? "A suit settled in the circle" : how == PraetorTermsHow ? $"On terms before {judge}, praetor" : judge.Length == 0 ? "On terms out of court" : "By order of the court";
            Presentation.TurnStages.Note(w, w.House(winner), $"{on}, from {w.House(loser)?.Name ?? "another house"}", sum);
            Presentation.TurnStages.Note(w, w.House(loser), $"{on}, to {w.House(winner)?.Name ?? "another house"}", -sum);
        }
        w.Judgments.Add(new JudgmentRecord { Turn = w.Turn, Judge = judge, WinnerId = winner, LoserId = loser, Sum = sum, Set = Math.Max(set, sum), Matter = b != null ? MatterOf(b) : "", How = how, Kind = kind, Stake = b != null && kind == "suit" ? StakeOf(b) : 0, PlaintiffId = b != null && kind == "suit" ? PlaintiffOf(w, b) : "", Pleader = b != null && kind == "suit" && w.Char(b.AdvocateId)?.HouseId == mine ? b.AdvocateId : "" });
        if (w.Judgments.Count > 40) w.Judgments.RemoveRange(0, w.Judgments.Count - 40);
    }

    /// <summary>An overturned ruling as the court's record says it: "overturned on appeal in year 10: House Harker paid you back
    /// 1,300 credits" (persona round 3, politics 19).</summary>
    public static string OverturnedSays(JudgmentRecord j, string houseId) => j.Overturned <= 0 ? ""
        : $"overturned on appeal in year {j.Overturned}: " + (j.Repaid <= 0 ? "nothing was paid back" : j.LoserId == houseId ? $"you were paid back {Money.Credits(j.Repaid)}" : $"you paid back {Money.Credits(j.Repaid)}");
    public const string BladeHow = "settled in the circle, blade to blade";
    /// <summary>Whether a suit was settled by a duel in place of a hearing (DuelCalls.SettleSuit): no terms, and no praetor's finding.</summary>
    public static bool ByBlade(JudgmentRecord j) => j.How == BladeHow;
    public const string HousesTermsHow = "settled between the two houses before the hearing", PraetorTermsHow = "brought to terms by the praetor: half of what was asked";
    /// <summary>How a praetor found between two houses: on the law, where it was doubtful, or against its plain reading.</summary>
    public const string LawHow = "ruled on the law", DoubtfulHow = "ruled where the law was doubtful", BentHow = "ruled against the plain reading of the law";
    /// <summary>Whether a ruling was terms and not a finding: the two houses came to them, or a praetor brought them to them. Terms are
    /// never reported as the court finding against the house (persona playtest E1).</summary>
    public static bool OnTerms(JudgmentRecord j) => j.Kind == "suit" && !ByBlade(j) && (j.Judge.Length == 0 || j.How == PraetorTermsHow);
    /// <summary>How a ruling came, as the list of rulings and the case report say it after "{judge}, praetor": terms a praetor brought are
    /// half of what turned on the suit, or about half where the hundreds do not halve, and the praetor is not named twice (the sci-fi
    /// player's round 3: "Marcus Vega, praetor: brought to terms by the praetor: half of what was asked" on 200 of 500).</summary>
    public static string HowSays(JudgmentRecord j) => j.How != PraetorTermsHow ? j.How
        : "brought the two houses to terms" + TermsHalf(j);
    /// <summary>A ruling as the house's alert says it: "The court found for you: House Oriel paid 500 credits", "You came to terms with
    /// House Oriel: you paid 200 credits".</summary>
    public static string RulingSays(World w, JudgmentRecord j, string houseId)
    {
        bool won = j.WinnerId == houseId; string other = w.House(won ? j.LoserId : j.WinnerId)?.Name ?? "another house";
        string paid = won ? $"{other} paid {PaidOf(j.Sum, j.Owed)}" : $"you paid {other} {PaidOf(j.Sum, j.Owed, "your")}";
        if (ByBlade(j)) return (won ? "You won the suit in the circle: " : "You lost the suit in the circle: ") + paid;
        if (!OnTerms(j)) return (won ? "The court found for you: " : "The court found against you: ") + paid;
        return (j.Judge.Length > 0 ? $"{j.Judge}, praetor, brought you to terms with {other}" : $"You came to terms with {other}") + TermsHalf(j) + ": " + paid;
    }
    /// <summary>How a ruling between two houses went, in one set of words wherever it is told again (the persona loop, round 3: terms in which
    /// House Harrow paid were told as "House Harrow won", and the next suit's report said "your house won it"): terms as terms with who paid,
    /// a finding with who won it, and an appeal that overturned it. Said from the house's side when one is named: "your house won it".</summary>
    public static string WentSays(World w, JudgmentRecord j, string? houseId = null)
    {
        string Name(string id) => id == houseId ? "your house" : w.House(id)?.Name ?? "one of them";
        string went = OnTerms(j) ? $"it ended in terms, and {Name(j.LoserId)} paid" : houseId != null && j.LoserId == houseId ? "your house lost it" : $"{Name(j.WinnerId)} won it";
        return j.Overturned > 0 ? went + $", until it was overturned on appeal in year {j.Overturned}" : went;
    }
    /// <summary>The same, after "and", of two houses neither of which is the reader's: "House Harrow won", "came to terms, which House Harrow
    /// paid".</summary>
    public static string WentAfterAnd(World w, JudgmentRecord j)
    {
        string went = OnTerms(j) ? $"they came to terms, which {w.House(j.LoserId)?.Name ?? "one of them"} paid" : $"{w.House(j.WinnerId)?.Name ?? "one of them"} won";
        return j.Overturned > 0 ? went + $", until it was overturned on appeal in year {j.Overturned}" : went;
    }
    /// <summary>Terms are half of what turned on the suit, said with the whole of it, counter-suit and all: ", at half of the 1,000 credits
    /// that turned on the suit" (persona playtest round 1, H-15); "" for a finding, or a ruling kept before the stake was written down.</summary>
    public static string TermsHalf(JudgmentRecord j) => OnTerms(j) && j.Stake > 0 ? $", at {HalfWord(j.Stake)} of the {Money.Credits(j.Stake)} that turned on the suit" : "";
    /// <summary>"half", or "about half" where the books' hundreds do not halve (persona playtest, round 2, D-21: "at half of the 500
    /// credits ... paid 200").</summary>
    public static string HalfWord(int stake) => stake % 2 == 0 ? "half" : "about half";
    /// <summary>What a house pays now of a sum it owes: all of it, or what its treasury holds if that is less (persona playtest E1).</summary>
    public static int Payable(House? payer, int sum) => Math.Min(sum, Math.Max(0, payer?.Treasury.Credits ?? 0));
    /// <summary>A sum paid, in words, and why when it is less than was owed: "500 credits", "200 credits of the 500 owed, for its treasury
    /// held no more", "nothing of the 500 credits owed, for its treasury was empty". Every report of a ruling says it this way, so that the
    /// offer, the payment and the report are one figure (persona playtest E1).</summary>
    public static string PaidOf(int paid, int owed, string whose = "its") =>
        paid >= owed ? Money.Credits(paid) : paid <= 0 ? $"nothing of the {Money.Credits(owed)} owed, for {whose} treasury was empty" : $"{Money.Credits(paid)} of the {Money.Credits(owed)} owed, for {whose} treasury held no more";
    /// <summary>The house the law is against in a suit: the one that pays on terms out of court.</summary>
    public static string WrongIn(OfficeBusiness b) => b.RightId == b.HouseA ? b.HouseB : b.HouseA;
    /// <summary>What terms out of court ask: half of what turns on the suit, to the hundred below (the books keep hundreds).</summary>
    public static int TermsAsked(OfficeBusiness b) => StakeOf(b) / 2;
    /// <summary>Terms in words with their sum, so a half that is not quite one is said so (the Paradox player's E-11: "takes half of what the
    /// law gives it" on 1,500, and 700 paid): "700 credits of the 1,500" with "about half" where the hundreds do not halve.</summary>
    public static string HalfSays(OfficeBusiness b) =>
        $"{Money.Credits(TermsAsked(b))}, {(StakeOf(b) % 2 == 0 ? "half" : "about half")} of the {Money.Show(StakeOf(b))}";
    /// <summary>What coming to terms would move now: half of what turns on the suit, or what the paying side holds if that is less. What
    /// "Take terms" offers is what is paid (persona playtest E1: "Take terms +700" paid 200).</summary>
    public static int TermsOf(World w, OfficeBusiness b) => Payable(w.House(WrongIn(b)), TermsAsked(b));
    /// <summary>What coming to terms does, in words, for the house: the sum that would move, and why it is less than half when it is.</summary>
    public static string TermsSays(World w, OfficeBusiness b, string houseId)
    {
        string other = w.House(OtherIn(b, houseId))?.Name ?? "the other house"; int asked = TermsAsked(b), now = TermsOf(w, b);
        // "about half" where the books' hundreds do not halve (the playtest of 2026-12, politician I23: "700 ... half" on 1,500)
        string half = HalfWord(StakeOf(b)), of = $" of the {Money.Credits(StakeOf(b))}";
        if (b.RightId != houseId) return $"You pay {other} {Money.Credits(asked)} now and the suit is withdrawn: {half}{of} a ruling on the law would cost.";
        return now >= asked ? $"{other} pays you {Money.Credits(now)} now and the suit is withdrawn: {half}{of}, but certain."
            : $"{other} pays you {Money.Credits(now)} now and the suit is withdrawn: {half}{of} would be {Money.Credits(asked)}, and its treasury holds no more.";
    }
    /// <summary>What a ruling on the law would move, in words, and that a house pays no more than it has.</summary>
    public static string RuledSays(World w, OfficeBusiness b, string houseId)
    {
        var other = w.House(OtherIn(b, houseId)); string name = other?.Name ?? "the other house"; int stake = StakeOf(b); bool turns = PleaderTurns(w, b, houseId);
        // where the law is doubtful a praetor who goes by it brings the houses to terms, and half moves, not the whole (the playtest of
        // 2026-12, politician I6: "100 in 100 that it goes your way ... pays you 500", and then terms, 200); it follows the law's own line, which
        // has said the law is doubtful, so it does not say that again (the playthrough: "The law is doubtful" twice in one card), nor lean on a bare
        // "So" (the New Man playthrough of 2026-12-17)
        string half = HalfSays(b) + " credits";   // "500 credits, half of the 1,000 credits"
        if (WeightOf(b) == Doubtful)
            return $"A praetor who goes by it gives neither house the whole, and splits it: " + (b.RightId != houseId && !turns ? $"you pay {name} {half}." : $"{name} pays you {half}{(turns ? ", with the law turned" : "")}.");
        if (b.RightId != houseId && !turns) return $"If the praetor rules on the law, you pay {name} {Money.Credits(stake)}.";
        return (turns ? "With the law turned, if the praetor rules on it, " : "If the praetor rules on the law, ")   // the pleader is named in the sentence before it (round 3)
            + $"{name} pays you {Money.Credits(stake)}" + (other != null && other.Treasury.Credits < stake ? $", or what its treasury holds then: it holds {Money.HeldCredits(other.Treasury)} now." : ".");
    }

    public static string? SettleRefusal(World w, Character? head, OfficeBusiness? b)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house comes to terms for it";
        if (b == null || !b.Held || b.Choice.Length > 0 || (b.HouseA != house.Id && b.HouseB != house.Id)) return "no such suit is waiting";
        var other = w.House(OtherIn(b, house.Id)); int half = TermsAsked(b);
        if (b.RightId != house.Id) return house.Treasury.Credits >= half ? null : $"the house has {Money.Held(house.Treasury)} credits and terms would take {Money.Show(half)}";
        // the other side pays terms only when it stands to lose more often than not (the playtest of 2026-12, D5: "Take terms +700" had the
        // house that brought the suit pay to drop it)
        // with why, when the law is with the house and the hearing is not (the persona round, the Paradox player: "the law leans with you" and
        // then "85 in 100 it goes their way", two sentences contradicting each other on one card)
        if (SuitOdds(w, b, house.Id) is var odds && 100 - odds.chance is var theirs && theirs >= 50)
            // the odds first, in a sentence of their own, and why after (the Fallen House run: three colons in one sentence)
            return $"{other?.Name} would rather be heard than pay, and as it stands {SchemeSystem.In100(theirs)} that it goes {(other != null ? other.Name + "'s" : "its")} way. The law leans with you, but the praetor is {odds.why}";
        return half > 0 && TermsOf(w, b) <= 0 ? $"{other?.Name} has nothing in its treasury to pay terms with" : null;   // terms of nothing are no terms (persona playtest E1: "+500" paid 0)
    }
    /// <summary>Come to terms before the hearing: the side the law is against pays half of what was asked, now, or what it holds if that is
    /// less, and the suit is over.</summary>
    public static void SettleOut(World w, Character head, OfficeBusiness b)
    {
        var house = w.House(head.HouseId)!; var other = w.House(OtherIn(b, house.Id)); var right = w.House(b.RightId); var wrong = b.RightId == house.Id ? other : house;
        int asked = TermsAsked(b), half = Payable(wrong, asked);
        if (wrong != null && right != null) { wrong.Treasury.Credits -= half; right.Treasury.Credits += half; }
        b.Choice = SettledOut; b.WinnerId = b.RightId; Shift(w, other, house, 4, RegardBook.Suit);
        // "before it is heard" with the suit, not after a matter that ends in a clause of its own (the Fallen House playthrough, 2026-12-17:
        // "over a prize a fleet took, which both claim before it is heard")
        w.Log($"{house.Name} and {other?.Name} came to terms before the suit was heard, over {MatterOf(b)}, at {HalfWord(StakeOf(b))} of the {Money.Credits(StakeOf(b))} that turned on it. {wrong?.Name} paid {PaidOf(half, asked)}, and the suit was withdrawn.");
        Judged(w, "", b.RightId, wrong?.Id ?? "", half, b, HousesTermsHow, set: asked);
    }

    /// <summary>A suit settled in the circle: whoever's side won has the whole of what turned on it, or what the other holds, whatever the law says. It is over, and nobody may appeal it.</summary>
    public static void SettleByBlade(World w, OfficeBusiness b, string winnerId)
    {
        var right = w.House(winnerId); var wrong = w.House(OtherIn(b, winnerId)); if (right == null || wrong == null) return; int asked = StakeOf(b), paid = Payable(wrong, asked); wrong.Treasury.Credits -= paid; right.Treasury.Credits += paid; b.Choice = SettledOut; b.WinnerId = winnerId; b.Paid = paid;
        w.Log($"{wrong.Name} paid {right.Name} {PaidOf(paid, asked)}, and the suit was struck from the list."); Judged(w, "", winnerId, wrong.Id, paid, b, BladeHow, set: asked);
    }

    public static string? PleadRefusal(World w, Character? head, OfficeBusiness? b, Character? advocate)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house sends its pleader";
        if (b == null || !b.Held || b.Choice.Length > 0 || (b.HouseA != house.Id && b.HouseB != house.Id)) return "no such suit is waiting";
        if (advocate is not { Alive: true } || advocate.HouseId != house.Id || advocate.Age < DynastySystem.AgeOfMajority) return "there is no one of age in the house to send";
        return b.AdvocateId == advocate.Id ? $"{Pronoun.He(advocate)} {Pronoun.Is(advocate)} already sent to plead it" : null;
    }
    public static void SendPleader(World w, Character head, OfficeBusiness b, Character advocate)
    {
        b.AdvocateId = advocate.Id; var other = OtherIn(b, head.HouseId); Remember(w, head, advocate);
        w.Log($"{advocate.Name} was to plead for {Pronoun.His(advocate)} house in the suit over {MatterOf(b)}. {MatchedSays(advocate, Craft(advocate), Craft(Advocate(w, other)), CourtshipSystem.HouseSaid(w.House(other)) + "'s best pleader")}");
    }
    /// <summary>How the pleader sent stands against the other side's, in a sentence for the chronicle: the Risen Officer playthrough of
    /// 2026-12-17 read "(law and oratory 0; House Calderon's best has 0)" as a figure in brackets, and two noughts as nothing at all.</summary>
    public static string MatchedSays(Character pleader, int ours, int theirs, string them)
    {
        if (ours == 0 && theirs == 0) return "Neither side had anyone with any craft at law or oratory.";
        if (ours >= theirs + AdvocateEdge) return $"{Capital(Pronoun.He(pleader))} {Pronoun.Was(pleader)} the better pleader, with law and oratory {ours} to the {theirs} of {them}.";
        if (theirs >= ours + AdvocateEdge) return $"{Capital(them)} had the better of {Pronoun.Him(pleader)}, with law and oratory {theirs} to {Pronoun.His(pleader)} {ours}.";
        return $"The two were evenly matched at law and oratory, {ours} to {theirs}.";
    }
    /// <summary>The house remembers whom its head sent last, to a suit, a charge or a will (<see cref="House.LastPleaderId"/>).</summary>
    public static void Remember(World w, Character head, Character pleader) { if (w.House(head.HouseId) is { } h) h.LastPleaderId = pleader.Id; }
    /// <summary>Those of the house the docket offers to send to plead: the one sent last first, while they may still go, then the best
    /// at law and oratory, four in all.</summary>
    public static List<Character> Pleaders(World w, House house, int count = 4)
    {
        var all = w.LivingCharacters().Where(x => x.HouseId == house.Id && x.Age >= DynastySystem.AgeOfMajority).OrderByDescending(Craft).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
        var last = all.FirstOrDefault(x => x.Id == house.LastPleaderId);
        return (last != null ? new[] { last }.Concat(all.Where(x => x.Id != last.Id)) : all).Take(count).ToList();
    }
    /// <summary>What sending this advocate would do, in words, for the docket.</summary>
    /// <summary>What a pleader would do in this suit, said for the praetor who will hear it (persona playtest, round 2, D-23: "would need 8 to
    /// keep a partial praetor to the law" before a praetor neither upright nor for sale, who would have ruled on the law): the two pleaders'
    /// law and oratory, whether it turns doubtful law, and whether this praetor would bend at all.</summary>
    public static string PleadSays(World w, OfficeBusiness b, Character advocate)
    {
        string mine = advocate.HouseId, other = OtherIn(b, mine), otherName = w.House(other)?.Name ?? "the other house"; int ours = PleaderCraft(w, mine, advocate) + (mine == w.Protagonist?.HouseId ? b.Hired + b.Witnesses : 0), theirs = Craft(Advocate(w, other));
        string turn = WeightOf(b) == Doubtful && b.RightId == other ? (ours >= theirs + AdvocateEdge ? "would turn the doubtful law your way" : $"would need {theirs + AdvocateEdge} to turn the doubtful law") : "";
        // what this praetor is inclined to, read as the hearing would read it, with the law where the pleading would leave it
        var judge = JudgeOf(w, b); string? hold = null;
        if (b.RightId == mine || turn.StartsWith("would turn", StringComparison.Ordinal))
        {
            string lean = judge == null ? Law : Inclination(w, judge, b), who = judge?.Name ?? "the praetor";
            string? leansTo = judge == null ? null : lean == Friend ? TieWinner(w, b, judge) ?? FriendOf(w, b, w.House(judge.HouseId)) : lean == Gift ? BoughtWinner(w, b, judge) ?? RicherOf(w, b) : null;
            hold = lean == Law || leansTo == mine ? $"{who} would rule on the law as it stands, so the pleading holds nothing more"
                : lean == Gift && BoughtWinner(w, b, judge!) != null ? $"{who} has been paid, and no pleading holds a bought praetor"
                : ours >= AdvocateHolds ? $"keeps {who}, who leans to {w.House(leansTo ?? other)?.Name ?? otherName}, to the law"
                : $"would need {AdvocateHolds} to keep {who}, who leans to {w.House(leansTo ?? other)?.Name ?? otherName}, to the law";
        }
        string says = string.Join("; ", new[] { turn, hold ?? "" }.Where(x => x.Length > 0));
        return $"law and oratory {ours} against {otherName}'s {theirs}" + (says.Length > 0 ? ": " + says : ": the law is plain enough that pleading will not move it");
    }

    // ---------------- the odds of a suit, and what the house may do for its side (the persona loop, round 3) ----------------
    /// <summary>Which side is the better friend to the praetor's own house (FriendOf), for the suit as it is first told, where a praetor
    /// neither upright nor for sale (and neither bought nor tied to a side) will lean to it: ", though House Brannock is the better friend to
    /// House Marrow". "" otherwise, or where the two stand alike with the bench (the Circling Heir playthrough, 2026-12-16: the suit said only
    /// "neither upright nor for sale", and the odds of 78 in 100 against the house came out only in a refusal).</summary>
    public static string LeansSays(World w, OfficeBusiness b, string houseId)
    {
        if (JudgeOf(w, b) is not { } judge || NatureOf(judge) != "neither upright nor for sale" || BoughtWinner(w, b, judge) != null || TieWinner(w, b, judge) != null) return "";
        var bench = w.House(judge.HouseId); if (bench == null) return "";
        int a = Regard(w, w.House(b.HouseA), bench), c = Regard(w, w.House(b.HouseB), bench); if (a == c) return "";
        string friend = a > c ? b.HouseA : b.HouseB;
        return friend == houseId ? $", and your house is the better friend to {bench.Name}" : $", though {w.House(friend)?.Name} is the better friend to {bench.Name}";
    }


    /// <summary>The chance in a hundred that a suit goes the house's way at its hearing (found for it, or terms that pay it), and the
    /// praetor's part in it, as the hearing reckons it (<see cref="Inclination"/>, <see cref="HearHeld"/>): the upright rule on the law; a
    /// bought praetor for the buyer; an old friend or enemy for or against the house; one for sale takes the richer house's gift one time in
    /// two; one neither upright nor for sale finds for a friend one time in three (three times in four, when loyal or vengeful), and otherwise
    /// rules on the law, or brings a doubtful case to terms, which pay the side the law leans to. The law itself is read the way it leans as
    /// often as its weight says (<see cref="ReadChance"/>): a suit is a gamble even before an upright praetor (the playtest of 2026-12, D1).
    /// A pleader of 8 or more keeps a partial praetor to the law when the law is with the house; what the house's side pleads with may turn
    /// doubtful law first. Before the player chooses.</summary>
    public static (int chance, string why) SuitOdds(World w, OfficeBusiness b, string houseId, Character? judge = null)
    {
        judge ??= JudgeOf(w, b); if (judge == null) return (0, "no praetor of a third house sits to hear it");
        string right = PleaderTurns(w, b, houseId) ? houseId : b.RightId;
        int law = LawChance(w, b, houseId, right); bool held = right == houseId && SuitPleading(w, b, houseId) >= AdvocateHolds;
        // what a praetor who goes by the law does with it, and how surely it is read the way it leans (the playtest of 2026-12, W2: "the
        // praetor is rules on the law, or for a friend, and either is the same house"), and what the house's pleading does to the reading
        // "rules on the law, though even plain law is read the other way", not a second colon after the first (the Circling Heir playthrough)
        string rules = (WeightOf(b) == Doubtful ? "brings the two houses to terms as the law leans" : "rules on the law") + ", though " + ReadSays(b) + PleadShiftSays(w, b, houseId);
        string kept = "kept to the law by your pleader, and " + rules;
        if (BoughtWinner(w, b, judge) is { } buyer) return (buyer == houseId ? 100 : 0, buyer == houseId ? "in your pocket, and finds for your house" : $"bought by {w.House(buyer)?.Name}, and finds for it");
        if (NatureOf(judge) == "upright") return (law, "upright, and " + rules);
        if (TieWinner(w, b, judge) is { } tie) return held ? (law, "partial, but " + kept) : (tie == houseId ? 100 : 0, tie == houseId ? "an old friend of yours, and finds for your house" : "an old enemy of yours, and finds against your house");
        var bench = w.House(judge.HouseId);
        if (NatureOf(judge) == "known to be for sale")
        {
            // the richer house is the one with more in its treasury, which is what a gift is paid from, said with the two sums (the playtest of
            // 2026-12, politician I5: "finds for the richer house, your own" to a house 29th of 32 in wealth)
            string rich = RicherOf(w, b), poor = rich == b.HouseA ? b.HouseB : b.HouseA; var giver = Giver(w, b);
            // two treasuries alike are said alike, not one of them "more" (a Fallen House playthrough: "the house with more in its treasury,
            // House Harrow (500 credits against 500)"); the gift that comes first is the first house's, as RicherOf keeps it
            bool even = w.House(rich)!.Treasury.Credits == w.House(poor)!.Treasury.Credits;
            string sums = even ? $"{Money.HeldCredits(w.House(rich)!.Treasury)} each" : $"{Money.HeldCredits(w.House(rich)!.Treasury)} against {Money.Held(w.House(poor)!.Treasury)}";
            if (held) return (law, "for sale, but " + kept);
            if (giver == null) return (law, $"for sale, but takes no gift your house has not offered, and yours has {(even ? "as much in its treasury as the other" : "more in its treasury")} ({sums}): {rules}");   // veteran B7
            int gift = giver == houseId ? 100 : 0;
            string whose = giver == houseId ? "your own" : w.House(giver)?.Name ?? "";
            return ((gift + law) / 2, even
                ? $"for sale: one time in two takes the first gift, {(giver == houseId ? "your own" : whose + "'s")}, the two houses holding alike ({sums}), and finds for it, and otherwise {rules}"
                : $"for sale: one time in two takes the gift of the house with more in its treasury, {whose} ({sums}), and finds for it, and otherwise {rules}");
        }
        bool partial = judge.NatureTraits.Contains("Loyal") || judge.NatureTraits.Contains("Vengeful"); int friendOdds = partial ? FriendOftenIn100 : 33;
        string friend = FriendOf(w, b, bench); int favour = held ? law : friend == houseId ? 100 : 0;
        int chance = (friendOdds * favour + (100 - friendOdds) * law) / 100;
        return (chance, held ? kept
            : $"{(partial ? "partial three times in four" : "partial one time in three")} to {(friend == houseId ? "your house" : w.House(friend)?.Name)}, the better friend to {bench?.Name ?? "the praetor's house"}, and otherwise {rules}");   // the friend is the house that thinks the better of the bench (FriendOf), and is said so
    }

    // ---------------- the reading of the law at a hearing (the playtest of 2026-12, I2 and D1) ----------------

    /// <summary>How often, in a hundred, a loyal or vengeful praetor finds for the house his own thinks the better of: not always, or a suit
    /// before one is no gamble at all.</summary>
    public const int FriendOftenIn100 = 75;
    /// <summary>The chance in a hundred that a praetor who goes by the law reads it the way it leans: plain law nine times in ten, arguable
    /// three in four, doubtful three in five ("300 credits and 2 clout to win 1,500 at 100 in 100 is free money").</summary>
    public static int ReadChance(OfficeBusiness b) => WeightOf(b) switch { Plain => 90, Arguable => 75, _ => 60 };
    /// <summary>The reading in words, after "rules on the law: ".</summary>
    public static string ReadSays(OfficeBusiness b) => WeightOf(b) switch
    {
        Plain => "even plain law is read the other way one time in ten",
        Arguable => "arguable law is read the other way one time in four",
        _ => "doubtful law is read the other way two times in five"
    };
    /// <summary>Whether this hearing reads the law against the way it leans: a hash of the suit, so no die of the world's own is thrown.</summary>
    public static bool ReadOtherWay(OfficeBusiness b) => Hash(b.Id + ":reading") % 100 >= (uint)ReadChance(b);
    /// <summary>The same with the player's pleading counted: the law is read the way it leans as often as <see cref="LeansChance"/> says.</summary>
    public static bool ReadOtherWay(World w, OfficeBusiness b, string mine) => Hash(b.Id + ":reading") % 100 >= (uint)LeansChance(w, b, mine, b.RightId);

    /// <summary>The house whose gift a praetor for sale takes: the richer of the two, unless that is the player's house, which gives one
    /// only by leaning on the judge (<see cref="BoughtWinner"/>); null when no gift is offered.</summary>
    public static string? Giver(World w, OfficeBusiness b) => RicherOf(w, b) is var rich && rich != w.Protagonist?.HouseId ? rich : null;

    // ---------------- pleading moves the reading (the playtest of 2026-12, veteran D6 and D12, politician D8 and C7) ----------------

    /// <summary>Before a praetor who goes by the law, pleading counts too: each point of law and oratory by which the house's side pleads
    /// better than the other house's best moves the reading its way by <see cref="PleadStep"/> in a hundred, to <see cref="PleadMost"/>,
    /// and never past <see cref="ReadMost"/>. A side that pleads no better moves nothing ("pleading, advocates and witnesses do nothing
    /// before an upright praetor"; "every suit against me read 0 in 100").</summary>
    public const int PleadStep = 5, PleadMost = 25, ReadMost = 95;
    /// <summary>How far the house's pleading moves the reading its way, in a hundred: nought when nobody pleads for it, or none better.</summary>
    public static int PleadShift(World w, OfficeBusiness b, string houseId) =>
        Pleads(w, b, houseId) ? Math.Clamp((SuitPleading(w, b, houseId) - Craft(Advocate(w, OtherIn(b, houseId)))) * PleadStep, 0, PleadMost) : 0;
    /// <summary>The chance in a hundred that the law is read the way it leans (to <paramref name="right"/>), the player's pleading counted.</summary>
    public static int LeansChance(World w, OfficeBusiness b, string mine, string right) =>
        Math.Clamp(ReadChance(b) + (right == mine ? PleadShift(w, b, mine) : -PleadShift(w, b, mine)), 100 - ReadMost, ReadMost);
    /// <summary>The house's chance in a hundred that a praetor who goes by the law finds for it, the law leaning to <paramref name="right"/>.</summary>
    public static int LawChance(World w, OfficeBusiness b, string houseId, string right) =>
        right == houseId ? LeansChance(w, b, houseId, right) : 100 - LeansChance(w, b, houseId, right);
    /// <summary>What the house's pleading does to the reading, in words after <see cref="ReadSays"/>: "" when it does nothing.</summary>
    public static string PleadShiftSays(World w, OfficeBusiness b, string houseId) =>
        PleadShift(w, b, houseId) is > 0 and var by ? $"; your side pleads {SuitPleading(w, b, houseId)} against {Craft(Advocate(w, OtherIn(b, houseId)))}, which moves it {by} in 100 your way" : "";

    /// <summary>A suit not yet brought, on a ground, as it would stand before the praetor who would hear it.</summary>
    public static (int chance, string why) SuitOdds(World w, House plaintiff, House defendant, Ground g)
    {
        var judge = Bench(w, plaintiff.Id, defendant.Id);
        var b = new OfficeBusiness { Id = SuitId(w, plaintiff.Id, defendant.Id, g.Matter), Kind = Case, HouseA = plaintiff.Id, HouseB = defendant.Id, RightId = g.RightId, Matter = g.Matter, Weight = g.Weight, Stake = g.Stake, Held = true, PlaintiffId = plaintiff.Id, HolderId = judge?.Id ?? "" };
        return SuitOdds(w, b, plaintiff.Id, judge);
    }
    /// <summary>The odds in words: "67 in 100 that it goes your way".</summary>
    public static string SuitOddsSays(int chance) => $"{SchemeSystem.In100(chance)} that it goes your way";
    /// <summary>The house's chance in a hundred with an advocate hired or witnesses gathered for its side, said on the button before it is
    /// paid for (the playtest of 2026-12, politician C7: "no odds are shown before paying").</summary>
    public static int SuitOddsWith(World w, OfficeBusiness b, string houseId, string what)
    {
        int hired = b.Hired, seen = b.Witnesses;
        try { if (what == Hire) b.Hired = HireEdge; else b.Witnesses = WitnessEdge; return SuitOdds(w, b, houseId).chance; }
        finally { b.Hired = hired; b.Witnesses = seen; }
    }
    /// <summary>What it would do to the odds, in words: " With it, 60 in 100 that it goes your way, where it is 45 now." or " It would not
    /// move the odds: 45 in 100 that it goes your way."</summary>
    public static string WithSays(int now, int with, string way) => with == now ? $" It would not move the odds: {SchemeSystem.In100(now)} {way}." : $" With it, {SchemeSystem.In100(with)} {way}, where it is {now} now.";
    /// <summary>The other side's best pleader, said before the player sends anybody (the persona loop, round 3: "who pleads better is shown
    /// only after I commit a pleader"): "House Brannock's best pleader is Oren Brannock, law and oratory 2".</summary>
    public static string OpposingSays(World w, string houseId) =>
        Advocate(w, houseId) is { } a ? $"{w.House(houseId)?.Name}'s best pleader is {a.Name}, law and oratory {Craft(a)}" : $"{w.House(houseId)?.Name ?? "The other house"} has nobody of age to plead";

    /// <summary>Why the house may not hire an advocate or gather witnesses for its side of a held suit now, or null.</summary>
    public static string? SuitActRefusal(World w, Character? head, OfficeBusiness? b, string what, ActionPools pools)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house acts in a suit";
        if (b == null || !b.Held || b.Kind != Case || b.Choice.Length > 0 || (b.HouseA != house.Id && b.HouseB != house.Id) || house.Id != w.Protagonist?.HouseId) return "no such suit is waiting";
        if (ChargeSystem.AbroadSays(w, head, head.Id == w.ProtagonistId) is { } away) return away;
        return what switch
        {
            Hire => b.Hired > 0 ? "an advocate is hired already" : house.Treasury.Credits < HireCredits ? $"needs {Money.Credits(HireCredits)} in the treasury" : null,
            Witnesses => b.Witnesses > 0 ? "witnesses are gathered already" : pools.Agents < WitnessAgents ? $"{WitnessAgents} agent this year ({pools.Agents} left)" : null,
            _ => "no such thing"
        };
    }
    /// <summary>An advocate hired (credits) or witnesses gathered (an agent) for the house's side of a held suit: each adds to what its side
    /// pleads with, as in a trial, and the house is told the odds as they now stand.</summary>
    public static void SuitAct(World w, Character head, OfficeBusiness b, string what, ActionPools? pools)
    {
        var house = w.House(head.HouseId)!; var other = w.House(OtherIn(b, house.Id));
        if (what == Hire) { house.Treasury.Credits -= HireCredits; b.Hired = HireEdge; }
        else
        {
            if (pools != null) pools.Agents -= WitnessAgents; b.Witnesses = WitnessEdge;
            bool seen = Hash($"{b.Id}:witnesses:{house.Id}") % WitnessTracedOneIn == 0;
            if (seen && other != null && Economy.HeadOf(w, other) is { } otherHead) RegardBook.Move(w, otherHead.Id, head.Id, -WitnessTracedRegard, RegardBook.Suit, "", $"Your agents gathered witnesses against {other.Name} in a suit, in year {w.Turn}.");
            if (seen && other != null) w.Tell("warn", $"It was seen whose agents found the witnesses: the head of {other.Name} thinks {WitnessTracedRegard} worse of you.", "senate:ladder");
        }
        w.Log($"{house.Name} {(what == Hire ? "hired an advocate" : "had its agents gather witnesses")} for its side of the suit with {other?.Name} over {MatterOf(b)}.");
        w.Tell("info", $"{(what == Hire ? "An advocate is hired" : "Your agents have found witnesses")} for your side of the suit with {other?.Name} over {MatterOf(b)}: your side pleads with law and oratory {SuitPleading(w, b, house.Id)} against {Craft(Advocate(w, OtherIn(b, house.Id)))}. Now {SuitOddsSays(SuitOdds(w, b, house.Id).chance)}.", "senate:ladder");
    }
}
