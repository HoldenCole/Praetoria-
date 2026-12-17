using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Systems;

/// <summary>
/// What a magistrate did is answered for (docs/LADDER.md, "The courts"). A bent act in office (money taken from the accounts, a
/// gift taken to rule, a ruling against the law for a friend) is written on a RECORD that outlasts the year. While they sit they
/// cannot be touched. Once their term is over, any house may PROSECUTE them before a sitting praetor, and the verdict is that
/// praetor's: the upright convict on the record; one who thinks well of the accused's house lets them go; one who is for sale
/// finds for the richer house; before the rest it is the advocates' skill. Other houses prosecute too, and the people of the
/// player's house are not excepted. And a sitting praetor can be BOUGHT: the upright refuse and say so; one who takes it finds for
/// the buyer whenever that house is before them, until it comes out. RNG-free.
/// </summary>
public static partial class LadderSystem
{
    public const int RecordYears = 8, ProsecuteInfluence = 2, FineCredits = 10, ConvictLegitimacy = 4, BribeCredits = 15, BribeLegitimacy = 5, ProsecuteAt = -30;
    public const string TookAccounts = "accounts", TookGift = "gift", BentRuling = "ruling", Bribed = "bribe";
    public const string ProsecutionWonFlag = "prosecution_won", ProsecutionLostFlag = "prosecution_lost", BribeRefusedFlag = "bribe_refused", BribeOutFlag = "bribe_came_out", KinAcquittedFlag = "kin_acquitted";

    private static string TriedKey(string houseId) => "prosecuted_in:" + houseId;
    private static string BoughtFlag(string praetorId, string houseId) => $"bought:{praetorId}:{houseId}";

    /// <summary>Write down what was done, so that it can be answered for when the term is over.</summary>
    private static void Record(World w, Character who, OfficeBusiness b, string choice, bool answered)
    {
        string what = choice == Favour ? TookAccounts : choice == Gift ? TookGift : BentRuling;
        string against = b.Kind == Case && b.WinnerId.Length > 0 ? (b.WinnerId == b.HouseA ? b.HouseB : b.HouseA) : "";
        w.OfficeRecord.Add(new OfficeDeed { Id = "deed_" + b.Id, CharacterId = who.Id, HouseId = who.HouseId, RungId = b.RungId, Turn = w.Turn, What = what, AgainstId = against, Answered = answered });
    }

    /// <summary>The year of the count that coin spent in a year was spent toward: that year's, where one is held at its end, else the next
    /// (the playtest of 2026-12, I22: one count was "year 19" in the charges of the houses that paid the year before it, "year 20" in the
    /// player's).</summary>
    public static int CountYearOf(OfficeCatalog offices, int turn) { int every = Math.Max(1, offices.LadderEvery); return (turn + every - 1) / every * every; }

    public static string DeedSays(World w, OfficeCatalog offices, OfficeDeed d)
    {
        string office = offices.Rung(d.RungId)?.Name.ToLowerInvariant() ?? d.RungId, against = w.House(d.AgainstId)?.Name ?? "";
        return d.What switch
        {
            TookAccounts => $"took money out of the Reach's accounts as {office} in year {d.Turn}",
            TookGift => $"took a gift to rule as {office} in year {d.Turn}" + (against.Length > 0 ? $", against {against}" : ""),
            Bribed => $"bought a praetor in year {d.Turn}",
            BoughtElection when d.RungId == ConsulCount && against.Length > 0 => $"bought votes for {against} at the consuls' count of year {d.Turn}",
            BoughtElection => $"bought votes to be made {office} at the count of year {CountYearOf(offices, d.Turn)}",
            ForeignGoldSystem.Deed => ForeignGoldSystem.DeedSays(w, d),
            ReachPeace.Deed => ReachPeace.DeedSays(w, d),
            SchemeSystem.SecretDeed => SchemeSystem.SecretSays(w, d),   // a secret another house's agents dug up (docs/LIFE.md, "Schemes")
            _ => $"ruled against the law for a friend as {office} in year {d.Turn}" + (against.Length > 0 ? $", against {against}" : "")
        };
    }

    /// <summary>What could be brought before a court by this house: acts on the record that nobody has answered for, done by someone
    /// living, of another house, who no longer sits in the office they did it in.</summary>
    public static List<OfficeDeed> Chargeable(World w, string accuserHouseId) =>
        w.OfficeRecord.Where(d => !d.Answered && d.HouseId != accuserHouseId && !UnderCharge(w, d.Id) && w.Char(d.CharacterId) is { Alive: true } c && c.HouseId == d.HouseId && (ChargedAtOnce(d) || Seat(w, c.Id)?.OfficeId != d.RungId)
                    && !(d.What == ReachPeace.Deed && d.RungId.Length > 0 && OfficeSystem.Holding(w, d.RungId)?.CharacterId == c.Id))   // a consul who broke the Senate's peace is charged once out of the chair (C-15)
            .OrderByDescending(d => d.Turn).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();

    /// <summary>The praetor who would hear it: the longest sitting who is of neither house, and never the player's own head, whose rulings are
    /// the player's to make and who is not asked about a charge (the playtest of 2026-12, newcomer W15: "Talia Marren, praetor, lets Octavia
    /// Marrow go", in the year she was elected, and never asked).</summary>
    public static Character? Court(World w, OfficeDeed d, string accuserHouseId) =>
        w.Magistrates.Where(m => m.OfficeId == Praetor && m.HouseId != d.HouseId && m.HouseId != accuserHouseId && m.CharacterId != d.CharacterId && m.CharacterId != w.ProtagonistId)
            .OrderBy(m => m.SinceTurn).ThenBy(m => m.CharacterId, StringComparer.Ordinal).Select(m => w.Char(m.CharacterId)).FirstOrDefault(c => c is { Alive: true });

    /// <summary>Who pleads for a house: whoever of it knows most law and speaks best.</summary>
    public static Character? Advocate(World w, string houseId) =>
        w.LivingCharacters().Where(c => c.HouseId == houseId && c.Age >= DynastySystem.AgeOfMajority && !c.Flags.Contains(ChargeSystem.ExiledChar)).OrderByDescending(c => c.Skill("law") + c.Skill("oratory")).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    public static string? ProsecuteRefusal(World w, Character? head, OfficeDeed? d)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house brings a charge";
        if (ChargeSystem.AbroadSays(w, head, head.Id == w.ProtagonistId) is { } away) return away;
        if (!PolitySystem.InReach(w, house.Id)) return "the courts of the Reach are not yours to use";
        if (d == null || !Chargeable(w, house.Id).Contains(d)) return d != null && w.Char(d.CharacterId) is { } who ? $"there is nothing on the record to charge {Pronoun.Him(who)} with, or {Pronoun.He(who)} still {Pronoun.Verb(who, "sit", "sits")}" : "there is nothing on the record to charge, or the one who did it still sits";
        if (w.Counter(TriedKey(house.Id)) == w.Turn + 1) return "your house has brought a charge this year";
        return Court(w, d, house.Id) == null ? "no praetor sits who could hear it" : null;
    }

    /// <summary>How the praetor would find, and why: so that the one who brings the charge can see what they are walking into.</summary>
    /// <param name="defence">The law and oratory of whoever answers it. Left out, the accused's house is taken to send its best, as
    /// it does when a charge is heard the year it is brought; a charge that waited a year (docs/LADDER.md, "The docket") is answered
    /// only by whoever was sent, and by nobody if nobody was.</param>
    /// <param name="prosecution">What the prosecution brings beyond its best pleader: an advocate hired, witnesses gathered (E-05).</param>
    public static (bool guilty, string why) Verdict(World w, OfficeDeed d, string accuserHouseId, Character judge, int? defence = null, int prosecution = 0)
    {
        bool honest = judge.NatureTraits.Contains("Honorable") || judge.NatureTraits.Contains("Just");
        // the upright go by the record, and the record weighs: but a defence that out-pleads the prosecution can still raise a doubt
        // (the persona loop, round 3: "Now 100 in 100" while the defence out-pleaded the prosecution 2 to 0)
        if (honest) return (UprightChance(Craft(Advocate(w, accuserHouseId)) + prosecution, defence ?? Craft(Advocate(w, d.HouseId)), SchemeSystem.Rumour(d)) > (int)(Hash(d.Id + ":verdict") % 100), UprightWhy);
        var accused = w.House(d.HouseId); var accuser = w.House(accuserHouseId); var bench = w.House(judge.HouseId);
        if (BoughtBy(w, judge) is { } buyer && (buyer == d.HouseId || buyer == accuserHouseId)) return (buyer == accuserHouseId, "bought, and will find for whoever paid");
        if (Regard(w, bench, accused) >= 30) return (false, "a friend of the accused's house");
        bool grasping = judge.NatureTraits.Contains("Ruthless") || judge.NatureTraits.Contains("Cruel") || judge.Ambition == "amass_a_fortune";
        bool held = grasping && defence >= AdvocateHolds;   // one for sale does not dare sell it in open court against such a pleader
        if (grasping && !held) return ((accuser?.Treasury.Credits ?? 0) >= (accused?.Treasury.Credits ?? 0), "known to be for sale, and will find for " + RicherHouse(accuser, accused));
        int defend = defence ?? Craft(Advocate(w, d.HouseId));
        return (PleadedChance(w, d, accuserHouseId, defend, prosecution) > (int)(Hash(d.Id + ":verdict") % 100), held ? "neither free to sell it against such a pleader nor a friend: it will go by who pleads better" : "neither upright nor a friend: it will go by who pleads better");
    }

    /// <summary>What an upright praetor is said to do, in the verdict's words.</summary>
    public const string UprightWhy = "upright, and will go by the record and the pleading";
    /// <summary>Before an upright praetor the record counts for much: from 80 in 100, 5 more for each point the prosecution out-pleads the
    /// defence (sure at 4 points) and 5 less for each point the defence out-pleads it, never under 20.</summary>
    public const int UprightBase = 80, UprightStep = 5, UprightLeast = 20, UprightMost = 100;
    /// <summary>In a hundred, how likely a charge is found proved before an upright praetor, from the two sides' law and oratory, all told.</summary>
    public static int UprightChance(int prosecution, int defence, bool rumour = false) => rumour
        ? Math.Clamp(RumourBase + (prosecution - defence) * UprightStep, RumourLeast, RumourMost)
        : Math.Clamp(UprightBase + (prosecution - defence) * UprightStep, UprightLeast, UprightMost);
    /// <summary>A rumour on the record (<see cref="SchemeSystem.Rumour"/>) weighs little (round 4, politician W9: an invented forgery "100 in
    /// 100 proved"): before the upright from 30 in 100, not 80, and never more than 60; before one who goes by the pleading 30 less than a
    /// deed, and never more than 60.</summary>
    public const int RumourBase = 30, RumourLeast = 5, RumourMost = 60, RumourDoubt = 30;
    /// <summary>In a hundred, how likely a charge is found proved before a praetor who goes by the pleading, a rumour weighed as one.</summary>
    public static int PleadedChance(World w, OfficeDeed d, string accuserHouseId, int defence, int prosecution = 0) =>
        SchemeSystem.Rumour(d) ? Math.Clamp(ProvedChance(w, accuserHouseId, defence, prosecution) - RumourDoubt, 0, RumourMost) : ProvedChance(w, accuserHouseId, defence, prosecution);
    /// <summary>" It is a rumour: nothing on the record bears it out, and before a praetor who goes by the record or the pleading it is never
    /// more than 60 in 100 proved." for a rumour; "" for a deed.</summary>
    public static string RumourSays(OfficeDeed d) => SchemeSystem.Rumour(d) ? $" It is a rumour: nothing on the record bears it out, and before a praetor who goes by the record or the pleading it is never more than {RumourMost} in 100 that it is found proved." : "";
    /// <summary>In a hundred, how likely a charge is found proved before this praetor, as the verdict reckons it: the upright and those who go
    /// by the pleading by the two sides' law and oratory; the bought, a friend and one for sale surely one way.</summary>
    public static int ChargeChance(World w, OfficeDeed d, string accuserHouseId, Character judge, int? defence = null, int prosecution = 0)
    {
        var (guilty, why) = Verdict(w, d, accuserHouseId, judge, defence, prosecution); int defend = defence ?? Craft(Advocate(w, d.HouseId));
        return why == UprightWhy ? UprightChance(Craft(Advocate(w, accuserHouseId)) + prosecution, defend, SchemeSystem.Rumour(d))
            : why.StartsWith("neither", StringComparison.Ordinal) ? PleadedChance(w, d, accuserHouseId, defend, prosecution) : guilty ? 100 : 0;
    }

    /// <summary>Which house a praetor for sale finds for, named, with both treasuries to the single credit: "the richer house, House Serval
    /// (224,000 against House Thalen's 9,000)" (persona playtest round 1, H-17: "it never says which house is the richer"). The first wins a
    /// tie, as the verdict reckons it.</summary>
    public static string RicherHouse(House? first, House? second)
    {
        if (first == null || second == null) return "the richer house";
        var (rich, poor) = first.Treasury.Credits >= second.Treasury.Credits ? (first, second) : (second, first);
        return $"the richer house, {rich.Name} ({Money.Held(rich.Treasury)} against {poor.Name}'s {Money.Held(poor.Treasury)})";
    }

    /// <summary>The charge is brought and heard. Whichever way it goes, it is not heard twice.</summary>
    /// <param name="judge">The praetor who hears it: whoever would hear it now, unless one is named.</param>
    /// <param name="held">The charge as it waited a year, when it is one against the player's house: it is answered by whoever
    /// was sent to plead it, and the house is told how it went.</param>
    public static bool Prosecute(World w, OfficeCatalog offices, Character head, OfficeDeed d, Character? judge = null, Indictment? held = null)
    {
        // what a court does with an old wrong is set against the office it was done in, and felt where the accused's house lives
        _trustOffice = d.RungId; _trustRegion = HomeRegion(w, d.HouseId) ?? "";
        try { return ProsecuteIt(w, offices, head, d, judge ?? Court(w, d, head.HouseId)!, held); } finally { TrustDone(); }
    }
    private static bool ProsecuteIt(World w, OfficeCatalog offices, Character head, OfficeDeed d, Character judge, Indictment? held)
    {
        var accuser = w.House(head.HouseId)!; var who = w.Char(d.CharacterId)!; var accused = w.House(d.HouseId);
        var defender = held != null ? PleaderOf(w, held) : null;
        if (held != null) AiLeans(w, held, judge);   // a house of the Reach against the player's leans on the praetor before the verdict, if it can (E-05)
        var (guilty, why) = Verdict(w, d, accuser.Id, judge, held != null ? DefenceAt(w, held) : null, held != null ? ProsecutionEdge(held) : 0); bool bent = !guilty && !why.StartsWith("neither", StringComparison.Ordinal) && why != UprightWhy;
        // the trial as it stood when heard, and the praetor who heard it, kept for the verdict's card (the persona loop, round 3: the card named
        // the praetor the charge was given to, and the brief the one who heard it)
        if (held != null) { held.JudgeId = judge.Id; held.HeardAt = ChargeChance(w, d, accuser.Id, judge, DefenceAt(w, held), ProsecutionEdge(held)); held.HeardProsecution = ProsecutionAt(w, held); held.HeardDefence = DefenceAt(w, held); }
        d.Answered = true; AnswerTwins(w, offices, d); if (held == null) { w.WorldCounters[TriedKey(accuser.Id)] = w.Turn + 1; ChargeSystem.Brought(w, accuser.Id, d, null); } w.WorldCounters["prosecutions"] = w.Counter("prosecutions") + 1;
        var mine = w.Protagonist; bool ours = mine != null && accuser.Id == mine.HouseId, theirs = mine != null && d.HouseId == mine.HouseId;
        var pleader = Advocate(w, accuser.Id) ?? head;
        string charges = held != null ? $"The charge {accuser.Name} brought against {who.Name}{(accused == null || who.Name.EndsWith(" " + accused.Name, StringComparison.Ordinal) ? "" : " of " + accused.Name)}, who {DeedSays(w, offices, d)}, is heard{(defender != null ? $", and {(defender.Id == who.Id ? $"{Pronoun.He(who)} {Pronoun.Verb(who, "answer", "answers")} it {Pronoun.Himself(who)}" : defender.Name + " answers it")}" : ", and nobody answers it")}."
            : $"{accuser.Name} charges {who.Name} of {accused?.Name}, who {DeedSays(w, offices, d)}.";
        int fine = guilty ? Payable(accused, FineCredits) : 0; string pays = PaidOf(fine, FineCredits);   // what is paid is what is reported (persona playtest E1: a fine of 1,000 taken as 200)
        if (held != null)
        {
            held.Outcome = guilty ? Proved : LetGo; held.HeardTurn = w.Turn;   // the verdict is one of the year's moments (docs/EVENTS.md, "The big moments")
            if (defender != null && HouseholdSystem.IsAdvocateOf(w, d.HouseId, defender.Id)) HouseholdSystem.AdvocateHeard(w, !guilty);
            if (defender != null && !guilty) LifeSystem.Note(w, defender, "office", defender.Id == who.Id ? "Answered a charge in open court, and was let go." : $"Answered the charge against {who.Name}, and {Pronoun.He(who)} {Pronoun.Was(who)} let go.");
            if (!guilty && defender?.Id != who.Id) LifeSystem.Note(w, who, "office", $"Was charged by {accuser.Name} with what {Pronoun.He(who)} did in office, and let go.");
            if (theirs) w.Tell(guilty ? "warn" : "good", (guilty ? $"{judge.Name}, praetor, finds the charge against {who.Name} proved. {who.Name} may not stand for {BarYears} years, and the house pays {pays}. The fine goes to {accuser.Name}." : $"{judge.Name}, praetor, lets {who.Name} go: the charge {accuser.Name} brought is not proved.") + Presentation.Questions.JudgeTie(w, mine!, judge), "senate:ladder", who.Id);   // a praetor of the head's own kin is said so (the playtest of 2026-12, B9)
            // the player's own charge, heard at the year's end (E-05): what came of it, and what the other side did
            else if (ours) w.Tell(guilty ? "good" : "warn", (guilty ? $"{judge.Name}, praetor, finds your charge against {who.Name} of {accused?.Name} proved. {accused?.Name} pays you {pays}" : $"{judge.Name}, praetor, lets {who.Name} of {accused?.Name} go: your charge is not proved")
                + (held.DefenceDid.Length > 0 ? $". {accused?.Name} {held.DefenceDid}" : ""), "senate:ladder", who.Id);
        }
        // a charge heard the year it was brought that touches the house is told as well, so that every verdict the year's brief counts
        // is in its news once (the persona loop, round 3: the court's line and the treasury's said one fine twice)
        else if (theirs) w.Tell(guilty ? "warn" : "good", (guilty ? $"{judge.Name}, praetor, finds the charge {accuser.Name} brought against {who.Name} proved. {who.Name} may not stand for {BarYears} years, and the house pays {pays}. The fine goes to {accuser.Name}." : $"{judge.Name}, praetor, lets {who.Name} go: the charge {accuser.Name} brought is not proved.") + Presentation.Questions.JudgeTie(w, mine!, judge), "senate:ladder", who.Id);
        else if (ours) w.Tell(guilty ? "good" : "warn", guilty ? $"{judge.Name}, praetor, finds your charge against {who.Name} of {accused?.Name} proved. {accused?.Name} pays you {pays}" : $"{judge.Name}, praetor, lets {who.Name} of {accused?.Name} go: your charge is not proved", "senate:ladder", who.Id);
        if (guilty)
        {
            // a seat won at this year's count is lost again, and said in the same line: the brief tells it in order (persona playtest round 1, H-13)
            var lost = Seat(w, who.Id) is { } sat ? offices.Rung(sat.OfficeId)?.Name.ToLowerInvariant() : null; bool fresh = Seat(w, who.Id)?.SinceTurn == w.Turn;
            if (held != null) held.Lost = string.Join(" and ", new[] { lost != null ? $"the seat of {lost}" : "" }.Concat(w.Offices.Where(o => o.CharacterId == who.Id).Select(o => offices.Def(o.OfficeId)?.Name ?? "").Where(n => n.Length > 0).Select(n => $"the office of {n}")).Where(x => x.Length > 0));
            Unseat(w, who.Id); PutOut(w, who, offices.Rung(d.RungId)?.Name.ToLowerInvariant() is { } putOutOf ? (d.What == BoughtElection ? "a candidate for " : "") + putOutOf : "", d.What == BoughtElection ? CountYearOf(offices, d.Turn) : d.Turn); OfficeSystem.Barred(w, offices, who); w.WorldCounters[ScandalKey(d.HouseId)] = w.Turn;   // votes bought were bought as a candidate, before the seat (the playtest of 2026-12, W26: "what he did as praetor" before he sat)
            if (accused != null)
            {
                LegitimacyBook.Move(w, accused, -ConvictLegitimacy, LegitimacyBook.Courts, "Convicted of what one of the house did in office");
                // the fine goes to the house that brought the charge, and both books name it (the persona playtest, round 2, E-06: "its money never arrives")
                PayFine(w, accused, accuser, who, fine);
                Judged(w, judge.Name, accuser.Id, accused.Id, fine, null, $"{who.Name} {DeedSays(w, offices, d)}, and it was found proved", "charge", set: FineCredits);
            }
            LegitimacyBook.Move(w, accuser, 2, LegitimacyBook.Courts, "A prosecution won"); PolicySystem.Sway(w, accuser.Id, "commons", 2); MoveTrust(w, 1); Shift(w, accused, accuser, -ProvedRegard, RegardBook.Suit);
            bool election = d.What == BoughtElection;
            who.Flags.Add(ExposedChar); LifeSystem.Note(w, who, LifeSystem.Disgrace, election ? "Was convicted of buying an election." : d.What == ReachPeace.Deed ? "Was convicted of breaking the Senate's peace." : $"Was convicted of what {Pronoun.He(who)} did in office."); LifeSystem.Note(w, pleader, "office", $"Prosecuted {who.Name} and won.");
            if (ours)
            {
                Mark(w, ProsecutionWonFlag); MarkReply(w, who);   // one the player had convicted answers it once, in time (E-10)
                // the report of it names who, and of which house (the persona playtest, B-19)
                Presentation.Said.Keep(w, Presentation.Said.ChargeProved, accused != null ? $"{who.Name} of {accused.Name}" : who.Name);
                Presentation.Said.Keep(w, Presentation.Said.ChargeProvedWho, who.Name);
                Presentation.Said.Keep(w, Presentation.Said.ChargeProvedHouse, accused?.Name ?? $"{who.Name}'s house");
            }
            // what is written for one removed from office is about what was done in it: a bought election is told plainly instead
            if (theirs && election) w.Tell("warn", $"{who.Name} is convicted of buying the election: no office for {Counted.Years(BarYears)}, the house pays {pays}, and it is talked of", "senate:ladder");
            else if (theirs) Mark(w, who.Id == mine!.Id ? ExposedFlag : KinExposedFlag);
            w.WorldCounters["convictions"] = w.Counter("convictions") + 1;
            w.Log($"{charges} {judge.Name}, praetor, found it proved. {who.Name} may not stand for {BarYears} years, and {accused?.Name} paid {pays}."
                + (lost != null ? $" {who.Name} lost the seat of {lost} {Pronoun.He(who)} {(fresh ? "had just been elected to" : "held")}." : ""));
        }
        else
        {
            LegitimacyBook.Move(w, accuser, -1, LegitimacyBook.Courts, "A prosecution lost"); Shift(w, accused, accuser, -LetGoRegard, RegardBook.Suit); if (bent) MoveTrust(w, -1);
            if (ours) Mark(w, ProsecutionLostFlag); if (theirs) Mark(w, KinAcquittedFlag);
            w.Log($"{charges} {judge.Name}, praetor, let {who.Name} go{(bent ? ", and it was understood why" : "")}.");
        }
        ChargeSystem.Heard(w, held, who, accuser, guilty);   // a charge against the powerful: what an acquittal costs, and what a conviction asks of one who commands
        return guilty;
    }

    // ---------------- a praetor in the pocket ----------------

    /// <summary>The house that has bought this praetor, while they sit.</summary>
    public static string? BoughtBy(World w, Character praetor)
    {
        string prefix = $"bought:{praetor.Id}:";
        return w.WorldFlags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).Select(f => f[prefix.Length..]).FirstOrDefault();
    }
    /// <summary>The house a bought praetor finds for, when it is before them.</summary>
    private static string? BoughtWinner(World w, OfficeBusiness b, Character judge) => BoughtBy(w, judge) is { } buyer && (b.HouseA == buyer || b.HouseB == buyer) ? buyer : null;

    public static string? BuyRefusal(World w, Character? head, Character? praetor)
    {
        var house = head != null ? w.House(head.HouseId) : null; if (head?.Alive != true || house == null || Economy.HeadOf(w, house)?.Id != head.Id) return "only the head of a house makes such an offer";
        if (ChargeSystem.AbroadSays(w, head, head.Id == w.ProtagonistId) is { } away) return away;
        if (praetor?.Alive != true || Seat(w, praetor.Id)?.OfficeId != Praetor) return "they are not a sitting praetor";
        if (praetor.HouseId == house.Id) return "they are of your own house";
        if (BoughtBy(w, praetor) != null) return "they are spoken for";
        return (house.Id == w.Protagonist?.HouseId ? head.Purse : house.Treasury.Credits) >= BribeCredits ? null : $"needs {Money.Credits(BribeCredits)} of your own";
    }
    /// <summary>Would they take it? The upright never; one who is for sale always; the rest only from a house they do not think ill of.</summary>
    public static bool WouldTake(World w, Character head, Character praetor)
    {
        if (praetor.NatureTraits.Contains("Honorable") || praetor.NatureTraits.Contains("Just")) return false;
        if (praetor.NatureTraits.Contains("Ruthless") || praetor.NatureTraits.Contains("Cruel") || praetor.Ambition == "amass_a_fortune") return true;
        return (w.GetRelationship(praetor.Id, head.Id)?.Disposition ?? 0) >= 0 && Hash(praetor.Id + ":takes") % 2 == 0;
    }
    /// <summary>The offer is made. True if it was taken.</summary>
    public static bool Buy(World w, Character head, Character praetor)
    {
        var house = w.House(head.HouseId)!; bool ours = house.Id == w.Protagonist?.HouseId; bool honest = praetor.NatureTraits.Contains("Honorable") || praetor.NatureTraits.Contains("Just");
        if (!WouldTake(w, head, praetor))
        {
            RegardBook.Move(w, praetor.Id, head.Id, -((honest ? 20 : 5)), RegardBook.Suit);
            if (!honest) { w.Log($"{praetor.Name}, praetor, did not take what {head.Name} offered, and said nothing of it."); return false; }
            // the upright say so, in open court
            LegitimacyBook.Move(w, house, -BribeLegitimacy + 1, LegitimacyBook.Scandal, "An offer to a praetor, told in open court"); w.WorldCounters[ScandalKey(house.Id)] = w.Turn; MoveTrust(w, 2);
            if (ours) Mark(w, BribeRefusedFlag);
            w.Log($"{praetor.Name}, praetor, said in open court what {head.Name} of {house.Name} offered. Nothing was taken. Everything was heard."); return false;
        }
        if (ours) head.Purse -= BribeCredits; else house.Treasury.Credits -= BribeCredits;
        if (w.House(praetor.HouseId) is { } theirs) { theirs.Treasury.Credits += BribeCredits; Presentation.TurnStages.Note(w, theirs, $"What {house.Name} paid {praetor.Name}, praetor, to come to an understanding", BribeCredits); }
        w.WorldFlags.Add(BoughtFlag(praetor.Id, house.Id)); w.WorldCounters["praetors_bought"] = w.Counter("praetors_bought") + 1;
        w.OfficeRecord.Add(new OfficeDeed { Id = $"deed_bribe_{w.Turn}_{praetor.Id}", CharacterId = head.Id, HouseId = house.Id, RungId = Praetor, Turn = w.Turn, What = Bribed, AgainstId = "", Answered = false });
        w.Log($"{head.Name} and {praetor.Name}, praetor, come to an understanding. Nothing was written down."); return true;
    }
    /// <summary>A bought ruling comes out: the buyer falls with the praetor.</summary>
    private static void BribeOut(World w, string buyerId, Character praetor)
    {
        var buyer = w.House(buyerId); if (buyer == null) return;
        LegitimacyBook.Move(w, buyer, -BribeLegitimacy, LegitimacyBook.Scandal, "A bought ruling came out"); w.WorldCounters[ScandalKey(buyer.Id)] = w.Turn; MoveTrust(w, -2);
        foreach (var d in w.OfficeRecord.Where(d => d.What == Bribed && d.HouseId == buyerId)) d.Answered = true;
        if (buyer.Id == w.Protagonist?.HouseId) Mark(w, BribeOutFlag);
        w.Log($"It came out whose money {praetor.Name} had taken: {buyer.Name}'s. The house was thought the less of, and its people would find it harder at the count.");
    }

    // ---------------- the year ----------------

    /// <summary>The record is pruned; a praetor who no longer sits is nobody's; and one house that hates another enough, and finds
    /// something on the record against one of its people, brings a charge. One such a year in the whole Reach. A charge against
    /// one of the player's house is not heard the year it is brought: it waits a year (docs/LADDER.md, "The docket"), and those
    /// that waited are heard first.</summary>
    private static void Courts(World w, OfficeCatalog offices)
    {
        w.OfficeRecord.RemoveAll(d => (w.Turn - d.Turn > RecordYears && !UnderCharge(w, d.Id) && !ChargeSystem.Threatened(w, d.Id)) || w.Char(d.CharacterId) is not { Alive: true });   // a house that said it will charge it keeps it remembered
        HearCharges(w, offices);
        foreach (var f in w.WorldFlags.Where(f => f.StartsWith("bought:", StringComparison.Ordinal)).ToList())
        {
            var parts = f.Split(':'); if (parts.Length < 3 || w.Char(parts[1]) is not { Alive: true } pr || Seat(w, pr.Id)?.OfficeId != Praetor) w.WorldFlags.Remove(f);
        }
        var mine = w.Protagonist?.HouseId;
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal))
        {
            var head = Economy.HeadOf(w, h); if (head == null) continue;
            var d = Chargeable(w, h.Id).FirstOrDefault(x => Regard(w, h, w.House(x.HouseId)) <= ProsecuteAt && Court(w, x, h.Id) != null && !ChargeSystem.Waits(w, h.Id, x.CharacterId));   // a general it has said it will charge on laying the command down is let be until then
            if (d == null || ProsecuteRefusal(w, head, d) != null) continue;
            if (d.HouseId == mine || ChargeSystem.Powerful(w, d)) Indict(w, offices, head, d); else Prosecute(w, offices, head, d);   // a charge against the powerful waits a year, whoever is charged
            return;
        }
    }
}
