using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// A charge is a trial (docs/LADDER.md, "A trial at the year's end"; the persona playtest, round 2, E-05: "a charge is decided the instant
/// you click"). A charge the player brings is heard at the end of the year it is brought, one brought against the player's house at the end
/// of the next; until then the Courts tab shows the trial: the praetor and what kind of judge they are, the prosecution's law and oratory
/// against the defence's, and the odds as they stand. Either side may lean on the judge (the praetor's bribe, <see cref="Buy"/>), hire an
/// advocate (credits: the side the stronger) or gather witnesses (an agent: the stronger again, and it may be seen whose agents they were).
/// A house of the Reach does the same by its means, and it is said when it does. Before the verdict the accused may flee into exile: the
/// charge is proved in their absence. A proved charge pays its fine to the house that brought it, and the year's book names it (E-06).
/// </summary>
public static partial class LadderSystem
{
    // what an advocate hired costs, in the books' hundreds, and what it adds to the side; what witnesses add, the agents they take, and
    // how often it is seen whose agents found them
    public const int HireCredits = 5, HireEdge = 2, WitnessEdge = 2, WitnessAgents = 1, WitnessTracedOneIn = 4, WitnessTracedRegard = 10;
    // a house of the Reach hires an advocate when it holds this many times the fee, and leans on a praetor who would take it when it holds
    // this many times the bribe, one time in this many
    public const int AiHireTimes = 4, AiLeanTimes = 3, AiLeanOneIn = 3;
    // the chance in a hundred an accused of another house flees before the verdict: from this, the more for the proud, the less for a head or
    // one who sits, and the more the surer the verdict; never more than this
    public const int FleeBase = 10, FleeProud = 15, FleeHead = 15, FleeSeat = 10, FleeMost = 45, FleeSureAt = 60;
    public const string Hire = "hire", Witnesses = "witnesses";
    /// <summary>What the head of the accused's house thinks the worse of the accuser's, when the charge is proved, and when it is not.</summary>
    public const int ProvedRegard = 25, LetGoRegard = 15;

    /// <summary>What bringing a charge means, said before it is brought (E-08): "Bring the charge against Castor Serval? 2 influence. House Thalen
    /// will think −25 of you if it is proved, −15 if not. The trial is before Cassia Sato, praetor, who is upright, at the end of this year."</summary>
    public static (string title, string text) BringSays(World w, OfficeDeed d, string accuserId)
    {
        var who = w.Char(d.CharacterId); var theirs = w.House(d.HouseId); var judge = Court(w, d, accuserId);
        bool powerful = ChargeSystem.Powerful(w, d);
        string title = $"Bring the charge against {who?.Name ?? "them"}?";
        string when = powerful ? "at the end of next year" : "at the end of this year";
        string text = $"{ProsecuteInfluence} influence. {theirs?.Name ?? "Their house"} will think {Counted.Figure(-ProvedRegard)} of you if it is proved, {Counted.Figure(-LetGoRegard)} if not. "
            + (judge != null ? $"The trial is before {judge.Name}, praetor, who is {Verdict(w, d, accuserId, judge).why}, {when}. As it stands, {SchemeSystem.In100(ChargeChance(w, d, accuserId, judge))} that it is found proved: "
                + $"{(Advocate(w, accuserId) is { } ours ? $"your best pleader, {ours.Name}, has law and oratory {Craft(ours)}" : "your house has nobody of age to plead")}, and {OpposingSays(w, d.HouseId)}." : $"The trial is {when}.")
            + RumourSays(d) + " Until then you may lean on the judge, hire an advocate, or gather witnesses under Trials at the year's end, and the accused's house may do the same.";
        return (title, text);
    }
    /// <summary>One the player's house had convicted: within <see cref="ReplyYears"/> years they answer it once (E-10, "the long reply").</summary>
    public const string LongReplyChar = "long_reply";
    public const int ReplyYears = 10;
    public static string ReplyKey(string characterId) => "long_reply_since:" + characterId;

    /// <summary>The year at whose end a charge is heard.</summary>
    public static int HearsIn(Indictment c) => c.HearTurn > 0 ? c.HearTurn : c.Turn + 1;
    /// <summary>A charge waiting that is heard at the end of this year.</summary>
    public static bool Due(World w, Indictment c) => c.Outcome.Length == 0 && HearsIn(c) <= w.Turn;
    /// <summary>"at the end of this year" or "at the end of next year", for a charge.</summary>
    public static string HearsSays(World w, Indictment c) => HearsIn(c) <= w.Turn ? "at the end of this year" : "at the end of next year";

    /// <summary>What the prosecution brings beyond the accuser's best pleader: an advocate hired and witnesses gathered.</summary>
    public static int ProsecutionEdge(Indictment c) => c.ProsecutionHired + c.Witnesses;
    /// <summary>The prosecution's law and oratory, all told.</summary>
    public static int ProsecutionAt(World w, Indictment c) => Craft(Advocate(w, c.AccuserId)) + ProsecutionEdge(c);
    /// <summary>The defence's law and oratory, all told: whoever the house sent to plead it, an advocate hired and witnesses gathered.</summary>
    public static int DefenceAt(World w, Indictment c) => DefenceOf(w, PleaderOf(w, c)) + c.DefenceHired + c.DefenceWitnesses;

    /// <summary>How the trial stands: the chance in a hundred it is found proved, and the judge's part in it (the verdict's own words).</summary>
    public static (int chance, string why) TrialOdds(World w, Indictment c)
    {
        var d = DeedOf(w, c); var judge = JudgeOf(w, c); if (d == null || judge == null) return (0, "no praetor sits who could hear it");
        int defence = DefenceAt(w, c), prosecution = ProsecutionEdge(c);
        return (ChargeChance(w, d, c.AccuserId, judge, defence, prosecution), Verdict(w, d, c.AccuserId, judge, defence, prosecution).why);
    }
    /// <summary>The chance in a hundred it would be found proved with an advocate hired or witnesses gathered for the house's side, said
    /// before it is paid for (the playtest of 2026-12, politician C7: "no odds are shown before paying ... I paid 500 plus an agent to learn it").</summary>
    public static int TrialOddsWith(World w, Indictment c, string houseId, string what)
    {
        bool prosecution = c.AccuserId == houseId; int ph = c.ProsecutionHired, dh = c.DefenceHired, pw = c.Witnesses, dw = c.DefenceWitnesses;
        try
        {
            if (what == Hire) { if (prosecution) c.ProsecutionHired = HireEdge; else c.DefenceHired = HireEdge; }
            else if (prosecution) c.Witnesses = WitnessEdge; else c.DefenceWitnesses = WitnessEdge;
            return TrialOdds(w, c).chance;
        }
        finally { c.ProsecutionHired = ph; c.DefenceHired = dh; c.Witnesses = pw; c.DefenceWitnesses = dw; }
    }
    /// <summary>How an upright praetor weighs the record, in words: the panel said "the record, which weighs" and never how much (politician
    /// C7: "defence 4 against 2 still read 70 in 100 proved").</summary>
    public static string UprightRecordSays =>
        $"An upright praetor starts from the record: {UprightBase} in 100 that it is found proved with the two sides pleading alike, {UprightStep} in 100 less for each point the defence pleads the better, and {UprightStep} more for each point the prosecution does, never under {UprightLeast}.";
    /// <summary>The odds in words, as the panel and the tells say them: "55 in 100 that it is found proved".</summary>
    public static string TrialOddsSays(World w, Indictment c) => $"{SchemeSystem.In100(TrialOdds(w, c).chance)} that it is found proved";

    /// <summary>Why a house may not do this in a trial now, or null.</summary>
    public static string? TrialRefusal(World w, Character? head, Indictment? c, string what, ActionPools pools)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house acts in a trial";
        if (c == null || c.Outcome.Length > 0 || (c.AccuserId != house.Id && c.HouseId != house.Id)) return "no such trial is waiting";
        if (ChargeSystem.AbroadSays(w, head, head.Id == w.ProtagonistId) is { } away) return away;
        bool prosecution = c.AccuserId == house.Id;
        return what switch
        {
            Hire => (prosecution ? c.ProsecutionHired : c.DefenceHired) > 0 ? "an advocate is hired already" : house.Treasury.Credits < HireCredits ? $"needs {Money.Credits(HireCredits)} in the treasury" : null,
            Witnesses => (prosecution ? c.Witnesses : c.DefenceWitnesses) > 0 ? "witnesses are gathered already" : pools.Agents < WitnessAgents ? $"{WitnessAgents} agent this year ({pools.Agents} left)" : null,
            _ => "no such thing"
        };
    }

    /// <summary>An advocate hired or witnesses gathered, for the side of the house: the player's or, by <see cref="AiTrial"/>, another's.</summary>
    public static void TrialAct(World w, Character head, Indictment c, string what, ActionPools? pools)
    {
        var house = w.House(head.HouseId)!; bool prosecution = c.AccuserId == house.Id, mine = house.Id == w.Protagonist?.HouseId;
        var other = w.House(prosecution ? c.HouseId : c.AccuserId); var otherHead = other != null ? Economy.HeadOf(w, other) : null;
        string who = w.Char(c.AccusedId)?.Name ?? "the accused", side = prosecution ? "the prosecution" : "the defence";
        if (what == Hire)
        {
            house.Treasury.Credits -= HireCredits;
            if (prosecution) c.ProsecutionHired = HireEdge; else c.DefenceHired = HireEdge;
            if (!mine) Did(c, prosecution, "hired an advocate");
            w.Log($"{house.Name} hired an advocate for {side} in the trial of {who}.");
            if (mine) w.Tell("info", $"An advocate is hired for {side} in the trial of {who}: your side is {HireEdge} the stronger. Now {TrialOddsSays(w, c)}", "senate:ladder", c.AccusedId);
            else if (other?.Id == w.Protagonist?.HouseId) w.Tell("warn", $"{house.Name} has hired an advocate for {side} in the trial of {who}. Now {TrialOddsSays(w, c)}", "senate:ladder", c.AccusedId);
            return;
        }
        if (pools != null) pools.Agents -= WitnessAgents;
        if (prosecution) c.Witnesses = WitnessEdge; else c.DefenceWitnesses = WitnessEdge;
        bool seen = Hash($"{c.Id}:witnesses:{house.Id}") % WitnessTracedOneIn == 0;   // the witnesses are heard all the same
        if (seen && otherHead != null) RegardBook.Move(w, otherHead.Id, head.Id, -WitnessTracedRegard, RegardBook.Charge, "", $"{(mine ? "Your" : house.Name + "'s")} agents gathered witnesses against {(prosecution ? who : "its charge")}, in year {w.Turn}.");
        if (!mine) Did(c, prosecution, "gathered witnesses");
        w.Log($"{house.Name}'s agents gather witnesses for {side} in the trial of {who}.");
        if (mine) w.Tell(seen ? "warn" : "info", $"Your agents have found witnesses for {side} in the trial of {who}: your side is {WitnessEdge} the stronger" + (seen && other != null ? $". It was seen whose agents they were: the head of {other.Name} thinks {WitnessTracedRegard} worse of you" : "") + $". Now {TrialOddsSays(w, c)}", "senate:ladder", c.AccusedId);
        else if (other?.Id == w.Protagonist?.HouseId) w.Tell("warn", $"{house.Name}'s agents have found witnesses for {side} in the trial of {who}. Now {TrialOddsSays(w, c)}", "senate:ladder", c.AccusedId);
    }
    private static void Did(Indictment c, bool prosecution, string what)
    {
        if (prosecution) c.ProsecutionDid = c.ProsecutionDid.Length == 0 ? what : c.ProsecutionDid + ", and " + what;
        else c.DefenceDid = c.DefenceDid.Length == 0 ? what : c.DefenceDid + ", and " + what;
    }

    /// <summary>A house of the Reach on either side of a trial that touches the player's house does what its means allow, the day the
    /// charge is brought: an advocate if it can spare the fee four times over, and witnesses one time in three.</summary>
    public static void AiTrial(World w, Indictment c)
    {
        string? mine = w.Protagonist?.HouseId; if (mine == null || (c.AccuserId != mine && c.HouseId != mine)) return;
        foreach (string id in new[] { c.AccuserId, c.HouseId })
        {
            if (id == mine || w.House(id) is not { } h || Economy.HeadOf(w, h) is not { Alive: true } head || ChargeSystem.Abroad(w, head)) continue;
            if (h.Treasury.Credits >= HireCredits * AiHireTimes && Hash($"{c.Id}:ai_hire:{id}") % 3 != 0) TrialAct(w, head, c, Hire, null);
            if (Hash($"{c.Id}:ai_witness:{id}") % 3 == 0) TrialAct(w, head, c, Witnesses, null);
        }
    }

    /// <summary>Before the verdict, a house of the Reach on the other side of the player's house leans on the praetor, if the praetor would
    /// take it, nobody has bought them, and the house can spare it: one time in three. Said in the verdict.</summary>
    private static void AiLeans(World w, Indictment c, Character judge)
    {
        string? mine = w.Protagonist?.HouseId; if (mine == null || (c.AccuserId != mine && c.HouseId != mine) || BoughtBy(w, judge) != null) return;
        string id = c.AccuserId == mine ? c.HouseId : c.AccuserId;
        if (w.House(id) is not { } h || Economy.HeadOf(w, h) is not { Alive: true } head || judge.HouseId == id || ChargeSystem.Abroad(w, head)) return;
        if (!WouldTake(w, head, judge) || h.Treasury.Credits < BribeCredits * AiLeanTimes || Hash($"{c.Id}:ai_lean") % AiLeanOneIn != 0) return;
        if (Buy(w, head, judge)) Did(c, c.AccuserId == id, "leaned on the judge");
    }

    /// <summary>Would an accused of a house of the Reach flee before an ordinary trial? Not the upright or the loyal, and only when the verdict
    /// looks sure; then a chance from their standing (E-05).</summary>
    public static bool Flees(World w, Indictment c)
    {
        var who = w.Char(c.AccusedId); if (who is not { Alive: true } || who.HouseId != c.HouseId || c.HouseId == w.Protagonist?.HouseId) return false;
        if (who.NatureTraits.Contains("Honorable") || who.NatureTraits.Contains("Just") || who.NatureTraits.Contains("Loyal")) return false;
        int sure = TrialOdds(w, c).chance; if (sure < FleeSureAt) return false;
        bool proud = who.NatureTraits.Contains("Proud") || who.NatureTraits.Contains("Arrogant") || who.NatureTraits.Contains("Vengeful") || who.AptitudeTraits.Contains("Paranoid");
        bool head = w.House(who.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == who.Id;
        int chance = Math.Clamp(FleeBase + (proud ? FleeProud : 0) - (head ? FleeHead : 0) - (Seat(w, who.Id) != null ? FleeSeat : 0) + (sure - FleeSureAt) / 2, 0, FleeMost);
        return Hash($"{c.Id}:flee") % 100 < (uint)chance;
    }

    /// <summary>One who fled before an ordinary trial: the charge is proved in their absence, and the house pays its fine to the house that
    /// brought it, as a conviction would (ChargeSystem.Exile has already sent them abroad and cost their house its legitimacy).</summary>
    public static void ProvedInAbsence(World w, Indictment c, Character who)
    {
        var accused = w.House(c.HouseId); var accuser = w.House(c.AccuserId); string? mine = w.Protagonist?.HouseId;
        int fine = Payable(accused, FineCredits);
        if (accused != null && accuser != null && accused.Id != accuser.Id) PayFine(w, accused, accuser, who, fine);
        if (accuser != null && accused != null) Judged(w, w.Char(c.JudgeId)?.Name ?? "", accuser.Id, accused.Id, fine, null, $"{who.Name} fled the Reach before the verdict, and it was proved in {Pronoun.His(who)} absence", "charge", set: FineCredits);
        w.WorldCounters["convictions"] = w.Counter("convictions") + 1;
        if (accuser?.Id == mine) { MarkReply(w, who); Mark(w, ProsecutionWonFlag); }
        w.Log($"The charge {accuser?.Name} brought against {who.Name} was proved in {Pronoun.His(who)} absence, and {accused?.Name} paid {PaidOf(fine, FineCredits)}.");
        if (accuser?.Id == mine) w.Tell("good", $"{who.Name} fled the Reach rather than face the court: the charge is proved in {Pronoun.His(who)} absence. {accused?.Name} pays you {PaidOf(fine, FineCredits)}", "senate:ladder", who.Id);
    }

    /// <summary>The fine of a proved charge, from the convicted house to the house that brought it, each named in the year's book (E-06).</summary>
    private static void PayFine(World w, House accused, House accuser, Character who, int fine)
    {
        if (fine <= 0) return;
        accused.Treasury.Credits -= fine; accuser.Treasury.Credits += fine;
        Presentation.TurnStages.Note(w, accused, $"By order of the court, to {accuser.Name}, for what {who.Name} did", -fine);
        Presentation.TurnStages.Note(w, accuser, $"By order of the court, from {accused.Name}", fine);
    }

    /// <summary>One the player's house had convicted carries it: within <see cref="ReplyYears"/> years, the long reply (E-10).</summary>
    public static void MarkReply(World w, Character who)
    {
        if (who.Id == w.ProtagonistId || who.HouseId == w.Protagonist?.HouseId) return;
        who.Flags.Add(LongReplyChar); w.WorldCounters[ReplyKey(who.Id)] = w.Turn;
    }

    /// <summary>The trials due this year heard, and nothing else of the courts' year: the hearing as the year's end has it.</summary>
    public static void HearDue(World w, OfficeCatalog offices) => HearCharges(w, offices);

    /// <summary>The trials that touch the house, waiting: brought by it or against its people, the soonest first.</summary>
    public static List<Indictment> TrialsOf(World w, string houseId) =>
        w.Indictments.Where(c => c.Outcome.Length == 0 && (c.AccuserId == houseId || c.HouseId == houseId)).OrderBy(c => HearsIn(c)).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
}
