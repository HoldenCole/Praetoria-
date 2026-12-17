using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest's round 1, area H: offices, duties and the courts (docs/LADDER.md). The seat counts every use and the
/// scold agrees with the Duties tab; the seat line says what the seat did; a routine chore is kept every year as last year; each choice of
/// a duty or a year's business promises what it books; ruling on the law is worth something; a duty left undone is said; the office held
/// leads the header; a dead nominee is struck; one put out of office is named with the office of the deed; terms say the stake after a
/// counter-suit; the forecast counts the pleader; the richer house is named; casting out lapses a charge that day; a ruling for life
/// holds for that life; a debt sued over is named; chips say whose; a promise stops at +100; and a service career moves.</summary>
public class R1OfficesHTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; me.Age = Math.Min(me.Age, 45); me.Health = 100;
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.OfficeRecord.Clear(); w.Candidacies.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        mine.Treasury.Credits = 100; mine.Treasury.Influence = 5; w.PoolsFor(me.Id).Influence = 5;
        return (tc, w, me, mine, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && w.Wars.All(x => !x.Between(mine.Id, h.Id))).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        if (h.HeadId.Length == 0 && Economy.HeadOf(w, h) is { } leads) h.HeadId = leads.Id;
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Sit(World w, Character c, string rung = LadderSystem.Praetor) { w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = rung, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn }); }
    /// <summary>No office of any kind: the seat is used only by what the test does with it.</summary>
    private static void Unoffice(World w, Character me) { w.Offices.RemoveAll(o => o.CharacterId == me.Id); w.Magistrates.RemoveAll(m => m.CharacterId == me.Id); }
    private static void Calm(World w)
    {
        var heads = w.Houses.Values.Select(h => Economy.HeadOf(w, h)).Where(c => c != null).Select(c => c!).ToList();
        foreach (var a in heads) foreach (var b in heads) if (a.Id != b.Id) w.Relationship(a.Id, b.Id).Disposition = 20;
    }
    private static void Hate(World w, House of, House toward, int by = -50) => w.Relationship(Economy.HeadOf(w, of)!.Id, Economy.HeadOf(w, toward)!.Id).Disposition = by;
    private static void Tick(World w) => LadderSystem.Tick(w, Offices, Content.Policies);

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx, House them, Character judge) Quarrel()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); Calm(w); Hate(w, others[0], mine);
        var judge = Person(w, others[2], "judge", "Just"); Sit(w, judge);
        others[0].Treasury.Credits = 100; others[0].Treasury.Influence = 5;
        return (tc, w, me, mine, ctx, others[0], judge);
    }
    private static OfficeBusiness Against(World w, House mine, House them, Character judge, int weight, bool rightIsMine, int stake)
    {
        var b = new OfficeBusiness { Id = "case_against_" + w.OfficeWork.Count, RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = mine.Id,
            RightId = rightIsMine ? mine.Id : them.Id, Matter = "debt", Weight = weight, Stake = stake, Held = true, PlaintiffId = them.Id };
        w.OfficeWork.Add(b); return b;
    }
    /// <summary>A kinsman charged for taking a gift as praetor, the charge waiting to be heard (as PersonaCourtsETests).</summary>
    private static (TurnController tc, World w, Character me, House mine, Character kin, Indictment charge, int deedTurn) Charged()
    {
        var (tc, w, me, mine, _) = Start(); var others = Others(w, mine); Calm(w); Hate(w, others[0], mine);
        var judge = Person(w, others[2], "judge", "Just"); Sit(w, judge); var kin = Person(w, mine, "kin"); kin.Ambition = "";
        int deedTurn = w.Turn;
        w.OfficeRecord.Add(new OfficeDeed { Id = "deed_kin", CharacterId = kin.Id, HouseId = mine.Id, RungId = LadderSystem.Praetor, Turn = w.Turn, What = LadderSystem.TookGift, AgainstId = others[3].Id });
        Tick(w); w.Turn++; Sit(w, judge);
        w.OfficeWork.Clear(); w.Judgments.Clear();
        return (tc, w, me, mine, kin, w.Indictments.Single(), deedTurn);
    }
    /// <summary>Each chip a choice promised is among what it booked: the same kind, figure and person (what turns on chance is shown as odds).</summary>
    private static void Kept(IEnumerable<StakeItem> promised, List<StakeItem> booked, string what)
    {
        foreach (var p in promised.Where(p => p.Kind != "chance" && p.Amount != 0))
            Assert.True(booked.Any(b => b.Kind == p.Kind && b.Amount == p.Amount && b.PersonId == p.PersonId),
                $"{what}: promised {p.Kind} {p.Figure} ({p.Words}); booked {string.Join(", ", booked.Select(b => b.Kind + " " + b.Figure))}");
    }

    // ---------------- H-01: the seat counts every use ----------------

    [Fact]
    public void H01_a_vote_every_year_is_the_seat_used_and_no_year_is_scolded()
    {
        var (tc, w, me, mine, ctx) = Start(); Unoffice(w, me); var third = Others(w, mine)[0];
        w.Motions.RemoveAll(x => x.Open);
        w.Motions.Add(new Motion { Id = "h01_levy", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn });
        var (sat0, missed0) = LadderSystem.Attendance(w, me);
        Tick(w);   // the first year's seat duty
        for (int i = 0; i < 6; i++)
        {
            w.Turn++;
            Assert.True(tc.Executor.TryExecute(new VoteCommand(me.Id, "h01_levy", 1), ctx));   // a vote, and never the seat duty
            Assert.Equal(w.Turn, w.Counter(LadderSystem.SeatUsedKey(mine.Id)));
            Tick(w);
        }
        var (sat, missed) = LadderSystem.Attendance(w, me);
        Assert.Equal(sat0 + 6, sat); Assert.Equal(missed0, missed);   // the Duties tab's "You have sat" counts the votes
        Assert.Equal(0, w.Counter(LadderSystem.AbsentKey)); Assert.Equal(0, w.Counter(LadderSystem.AbsentRunKey)); Assert.False(w.HasFlag(LadderSystem.AbsentFlag));
        Assert.DoesNotContain(w.History, h => h.Text.Contains("been seen in the Senate"));
        // a magistracy held is the seat used too
        Sit(w, me, LadderSystem.Quaestor); Assert.True(LadderSystem.UsedSeat(w, me));
    }

    [Fact]
    public void H01_three_years_unused_are_remarked_on_in_years_that_agree_and_a_vote_takes_the_remark_back()
    {
        var (tc, w, me, mine, ctx) = Start(); Unoffice(w, me); var third = Others(w, mine)[0];
        var (_, missed0) = LadderSystem.Attendance(w, me);
        Tick(w);
        for (int i = 0; i < LadderSystem.AbsentYears; i++) { w.Turn++; Tick(w); }
        w.Turn++;   // the next year begins, with the remark to come
        Assert.True(w.HasFlag(LadderSystem.AbsentFlag)); Assert.Equal(LadderSystem.AbsentYears, w.Counter(LadderSystem.AbsentRunKey));
        Assert.Equal(missed0 + LadderSystem.AbsentYears, LadderSystem.Attendance(w, me).missed);
        // the report counts the years the rules counted, in words
        var ectx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        Assert.Equal("three years", TextRenderer.Substitute("{years:senate_absent_run}", ectx));
        // a vote before the report is drawn: the seat has been seen, and the remark is not made
        w.Motions.Add(new Motion { Id = "h01_late", Kind = "levy", ProposerHouseId = third.Id, ProposedTurn = w.Turn });
        Assert.True(tc.Executor.TryExecute(new VoteCommand(me.Id, "h01_late", -1), ctx));
        Assert.False(w.HasFlag(LadderSystem.AbsentFlag));
        // and at the year's end the year is sat, the run is over
        Tick(w); Assert.Equal(0, w.Counter(LadderSystem.AbsentRunKey)); Assert.Equal(missed0 + LadderSystem.AbsentYears, LadderSystem.Attendance(w, me).missed);
    }

    // ---------------- H-02: the seat line says what the seat did ----------------

    [Fact]
    public void H02_the_seat_line_waits_only_in_the_first_year_says_a_year_spent_and_why_a_house_has_no_seat()
    {
        var (tc, w, me, mine, ctx) = Start(); Unoffice(w, me);
        w.WorldCounters.Remove(LadderSystem.SatKey(me.Id)); w.WorldCounters.Remove(LadderSystem.MissedKey(me.Id));
        Assert.Equal("first", LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me).State);
        Tick(w); w.Turn++;
        Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.SeatKind, LadderSystem.CommitteeWork, Offices, Content.Policies), ctx));
        var spent = LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me);
        Assert.Equal("spent", spent.State); Assert.StartsWith("Your year in the Senate is spent: " + LadderSystem.DutyLabel(LadderSystem.CommitteeWork).ToLowerInvariant(), spent.Says);
        Assert.DoesNotContain("has not yet sat", spent.Says);
        // the year after, its duty closed and none waiting, the seat has sat: not "has not yet sat" again
        Tick(w); w.Turn++; LadderSystem.DutyOf(w, me.Id, LadderSystem.SeatKind)!.Choice = "left";
        var waiting = LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me);
        Assert.Equal("waiting", waiting.State); Assert.DoesNotContain("has not yet sat", waiting.Says);
        // a house with no seat owes no senator's year, and is told how one comes
        mine.Title = Praetoria.Core.Progression.Title.Knight; mine.Enrolled = false; mine.Orders.Clear(); me.CareerTrack = "military";
        Assert.False(OrderSystem.Seated(w, mine));
        var none = LadderSystem.SeatLine(w, Content.Titles, Content.Careers, me);
        Assert.Equal("unseated", none.State); Assert.Contains("no voice in the Senate", none.Says); Assert.Contains("votes with its seats", none.Says);   // round 4: the voice is the door, the seats are the votes Assert.Contains("Senate › Orders", none.Says);
    }

    // ---------------- H-03: a routine chore kept every year as last year ----------------

    [Fact]
    public void H03_the_works_kept_as_last_year_are_done_at_the_turn_with_one_line_and_no_report()
    {
        var (tc, w, me, mine, ctx) = Start(); Calm(w); Sit(w, me, LadderSystem.Aedile); mine.Treasury.Credits = 100; me.Purse = 100; mine.Legitimacy = 60;
        string region = w.Regions.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var works = new OfficeBusiness { Id = "h03_works", RungId = LadderSystem.Aedile, HolderId = me.Id, Kind = LadderSystem.Works, Turn = w.Turn, RegionId = region }; w.OfficeWork.Add(works);
        Assert.True(LadderSystem.Standable(LadderSystem.Works));
        Assert.Contains(Questions.Of(tc, Content), q => q.Key == Questions.Office + ":" + works.Id);   // off: it asks
        Assert.True(tc.Executor.TryExecute(new StandingDutyCommand(me.Id, LadderSystem.Works, true), ctx));
        Assert.Equal(LadderSystem.PlainChoice(LadderSystem.Works), LadderSystem.Standing(mine, LadderSystem.Works));   // kept before any choice: the plain work, said
        mine.StandingDuties[LadderSystem.Works] = LadderSystem.Grain;
        Assert.DoesNotContain(Questions.Of(tc, Content), q => q.Key == Questions.Office + ":" + works.Id);   // on, and routine: the report does not open
        int kept = w.Counter(LadderSystem.KeptCounter);
        Tick(w);
        Assert.Equal(LadderSystem.Grain, works.Choice); Assert.Equal(kept + 1, w.Counter(LadderSystem.KeptCounter));
        var line = Assert.Single(w.History, h => h.Text.StartsWith("You saw to the year's works as last year", StringComparison.Ordinal));
        Assert.Contains("grain for the squares", line.Text); Assert.Contains("legitimacy", line.Text);   // with what it did
    }

    [Fact]
    public void H03_a_hearing_kept_is_heard_as_last_year_and_a_case_with_the_house_in_it_still_asks()
    {
        var (tc, w, me, mine, ctx) = Start(); Calm(w); var other = Others(w, mine)[1];
        var hearing = new OfficeBusiness { Id = "h03_hearing", RungId = "bench", HolderId = me.Id, Kind = LadderSystem.Hearing, Turn = w.Turn - 1, HouseA = other.Id, EstateId = Content.Policies.Estates.First().Id, RightId = other.Id };
        w.OfficeWork.Add(hearing); mine.StandingDuties[LadderSystem.Hearing] = LadderSystem.Law;
        Assert.True(LadderSystem.Routine(w, hearing)); Assert.Null(LadderSystem.KeptFor(w, Offices, me, hearing).refusal);
        Tick(w);
        Assert.Equal(LadderSystem.Law, hearing.Choice);
        Assert.Contains(w.History, h => h.Text.StartsWith($"{me.Name} heard the case before {Pronoun.His(me)} bench as the year before", StringComparison.Ordinal));   // the chronicle in the third person (round 3)
        // a case between the house and another is not routine: it opens, with why
        Sit(w, me, LadderSystem.Praetor);
        var own = new OfficeBusiness { Id = "h03_case", RungId = LadderSystem.Praetor, HolderId = me.Id, Kind = LadderSystem.Case, Turn = w.Turn, HouseA = mine.Id, HouseB = other.Id, RightId = other.Id, Matter = "contract", Weight = LadderSystem.Arguable };
        w.OfficeWork.Add(own); mine.StandingDuties[LadderSystem.Case] = LadderSystem.Law;
        Assert.False(LadderSystem.Routine(w, own));
        Assert.Equal("there is something new in this one: your own house is a party to it", LadderSystem.KeptFor(w, Offices, me, own).refusal);
        Assert.Contains(Questions.Of(tc, Content), q => q.Key == Questions.Office + ":" + own.Id);
    }

    // ---------------- H-04: a choice promises what it books ----------------

    [Fact]
    public void H04_each_choice_of_the_seat_promises_the_figures_it_books()
    {
        int checkedChoices = 0, promising = 0;
        foreach (var ch in LadderSystem.DutyChoices(LadderSystem.SeatKind))
        {
            var (tc, w, me, mine, ctx) = Start(); mine.Legitimacy = 60; Tick(w); w.Turn++;
            var seat = LadderSystem.DutyOf(w, me.Id, LadderSystem.SeatKind)!;
            if (LadderSystem.DutyRefusal(w, Offices, me, LadderSystem.SeatKind, ch) != null) continue;
            var promised = LadderSystem.StakesOf(w, Content, seat, ch); if (promised.Count > 0) promising++;
            var before = Changes.Take(w, Content);
            Assert.True(tc.Executor.TryExecute(new DutyCommand(me.Id, LadderSystem.SeatKind, ch, Offices, Content.Policies), ctx));
            var booked = Changes.Since(w, Content, before);
            Kept(promised, booked, ch); checkedChoices++;
            // a choice that promises nothing books nothing a chip shows (an audit that finds the accounts in order, with trust where it starts)
            if (promised.Count == 0) Assert.DoesNotContain(booked, b => b.Kind is "legitimacy" or "trust" or "regard" || b.Kind.StartsWith("estate:", StringComparison.Ordinal));
        }
        Assert.True(checkedChoices >= 2); Assert.True(promising >= 2);
    }

    [Fact]
    public void H04_each_choice_of_the_works_promises_the_figures_it_books()
    {
        int checkedChoices = 0;
        foreach (var ch in LadderSystem.ChoicesFor(LadderSystem.Works))
        {
            var (tc, w, me, mine, ctx) = Start(); Calm(w); mine.Legitimacy = 60; mine.Treasury.Credits = 100; me.Purse = 100; Sit(w, me, LadderSystem.Aedile);
            string region = w.Regions.Keys.OrderBy(k => k, StringComparer.Ordinal).First(); RegionSystem.StateOf(w, region).Lawlessness = 60;
            var works = new OfficeBusiness { Id = "h04_works", RungId = LadderSystem.Aedile, HolderId = me.Id, Kind = LadderSystem.Works, Turn = w.Turn, RegionId = region }; w.OfficeWork.Add(works);
            var cmd = new LadderCommand(me.Id, LadderCommand.Decide, me.Id, ch, Offices); if (cmd.Refusal(ctx) != null) continue;
            var promised = LadderSystem.StakesOf(w, Content, works, ch);
            if (ch != LadderSystem.Nothing) Assert.NotEmpty(promised);
            var before = Changes.Take(w, Content);
            Assert.True(tc.Executor.TryExecute(cmd, ctx));
            Kept(promised, Changes.Since(w, Content, before), ch); checkedChoices++;
        }
        Assert.True(checkedChoices >= 3);
    }

    // ---------------- H-05: "The First Case" ----------------

    [Fact]
    public void H05_ruling_on_the_law_and_on_precedent_each_give_what_no_other_answer_does()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); var me = w.Protagonist!; w.House(me.HouseId)!.Legitimacy = 60;
        var ev = Content.Events.First(e => e.Id == "first_case"); var ectx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var chips = ev.Choices.ToDictionary(c => c.Id, c => ChoiceStakes.Items(c, ectx, me).Select(i => i.Kind).ToHashSet());
        Assert.Contains("legitimacy", chips["rule_by_law"]); Assert.Contains("skill:law", chips["rule_by_precedent"]);
        foreach (var (id, kinds) in chips.Where(kv => kv.Key != "rule_by_law")) Assert.DoesNotContain("legitimacy", kinds);
        foreach (var (id, kinds) in chips.Where(kv => kv.Key != "rule_by_precedent")) Assert.DoesNotContain("skill:law", kinds);
    }

    // ---------------- H-06: the work of a rank left undone is said ----------------

    [Fact]
    public void H06_returns_left_on_the_desk_are_said_in_the_brief_and_again_as_a_run()
    {
        var (_, w, me, _, _) = Start();
        w.OfficeWork.Add(new OfficeBusiness { Id = "h06_desk_1", RungId = "desk", HolderId = me.Id, Kind = LadderSystem.Desk, Turn = w.Turn - 1 });
        Tick(w);
        Assert.Contains(w.History, h => h.Text == $"The returns on {me.Name}'s desk went undone last year: the clerks closed them. It counted for nothing toward {Pronoun.His(me)} next step.");   // the chronicle in the third person (round 3)
        Assert.True(LadderSystem.RankLeftLastYear(w, me));
        // one work of a rank a year: the posting the year drew for this officer is set aside, and the desk is his again
        w.Turn++; w.OfficeWork.RemoveAll(b => b.HolderId == me.Id && b.Kind is LadderSystem.Desk or LadderSystem.Posting or LadderSystem.Brief or LadderSystem.Ledgers or LadderSystem.Watch);
        w.OfficeWork.Add(new OfficeBusiness { Id = "h06_desk_2", RungId = "desk", HolderId = me.Id, Kind = LadderSystem.Desk, Turn = w.Turn - 1 });
        Tick(w);
        Assert.Contains(w.History, h => h.Text == $"The returns on {me.Name}'s desk went undone again last year, the second year running: the clerks closed them.");
    }

    // ---------------- H-07: the office held leads the header ----------------

    [Fact]
    public void H07_the_header_names_the_greatest_office_held_now()
    {
        var (_, w, me, mine, _) = Start(); Unoffice(w, me);
        Assert.Equal("", LadderSystem.OfficeNow(w, Offices, me));
        Sit(w, me, LadderSystem.Praetor); Assert.Equal(Offices.Rung(LadderSystem.Praetor)!.Name, LadderSystem.OfficeNow(w, Offices, me));
        var consul = ElectionSystem.ConsulOffices(Offices).First();
        w.Offices.Add(new OfficeHolding { OfficeId = consul.Id, HouseId = mine.Id, CharacterId = me.Id, SinceTurn = w.Turn });
        Assert.Equal(consul.Name, LadderSystem.OfficeNow(w, Offices, me));   // an office of the Reach over a magistracy
    }

    // ---------------- H-12: a dead nominee is struck ----------------

    [Fact]
    public void H12_a_nominee_for_consul_who_dies_is_struck_from_the_list_with_a_line()
    {
        var (_, w, me, mine, _) = Start(); var nominee = Person(w, mine, "nominee");
        ElectionWatches.Named(w, mine.Id, nominee.Id); w.WorldFlags.Add(ElectionSystem.StandFlag(mine.Id));
        ElectionWatches.Struck(w, Offices); Assert.True(w.HasFlag(ElectionWatches.NomineeFlag(mine.Id, nominee.Id)));   // alive: nothing to strike
        nominee.Alive = false;
        ElectionWatches.Struck(w, Offices);
        Assert.False(w.HasFlag(ElectionWatches.NomineeFlag(mine.Id, nominee.Id)));
        var line = Assert.Single(w.History, h => h.Text.StartsWith("Test nominee's name was struck from the consular list: he was dead.", StringComparison.Ordinal));
        var now = OfficeSystem.Candidate(w, ElectionSystem.ConsulOffices(Offices).First(), mine.Id);
        if (now != null) { Assert.True(w.HasFlag(ElectionWatches.NomineeFlag(mine.Id, now.Id))); Assert.Contains("for the house in his place", line.Text); }
        else Assert.Contains("Nobody of the house can stand in his place", line.Text);
    }

    // ---------------- H-13: put out of office, named with the office of the deed ----------------

    [Fact]
    public void H13_one_put_out_of_office_is_named_with_the_office_and_year_of_the_deed()
    {
        var (_, w, _, mine, _) = Start(); var kin = Person(w, mine, "h13_kin");
        LadderSystem.PutOut(w, kin, "aedile", 15);
        Assert.Equal(("aedile", 15), LadderSystem.BarredAs(w, kin.Id));
        Assert.Equal(w.Turn + LadderSystem.BarYears, w.Counter(LadderSystem.BarredKey(kin.Id)));
        Assert.Equal("was put out of office for what he did as aedile in year 15", DisownSystem.Cause(w, kin));
    }

    [Fact]
    public void H13_a_seat_won_this_year_and_lost_to_a_conviction_for_an_earlier_office_is_said_in_order()
    {
        var (_, w, _, _, kin, charge, deedTurn) = Charged();
        Sit(w, kin, LadderSystem.Quaestor);   // elected at this year's count, before the courts sat
        Tick(w);
        Assert.Equal(LadderSystem.Proved, charge.Outcome); Assert.Null(LadderSystem.Seat(w, kin.Id));
        Assert.Contains(w.History, h => h.Text.Contains("found it proved") && h.Text.EndsWith("Test kin lost the seat of quaestor he had just been elected to.", StringComparison.Ordinal));
        Assert.Equal(("praetor", deedTurn), LadderSystem.BarredAs(w, kin.Id));
        Assert.Contains($"as praetor in year {deedTurn}", DisownSystem.Cause(w, kin));   // not "for what he did in it", of the quaestorship
    }

    // ---------------- H-15: terms say the stake after a counter-suit ----------------

    [Fact]
    public void H15_terms_after_a_counter_suit_are_half_of_the_doubled_stake_and_say_so()
    {
        var (_, w, me, mine, _, them, judge) = Quarrel();
        var suit = Against(w, mine, them, judge, LadderSystem.Arguable, rightIsMine: true, stake: 5);
        LadderSystem.Counter(w, me, suit); Assert.Equal(10, LadderSystem.StakeOf(suit));
        them.Treasury.Credits = 100; int had = mine.Treasury.Credits;
        LadderSystem.SettleOut(w, me, suit);
        Assert.Equal(had + 5, mine.Treasury.Credits);
        var j = w.Judgments.Last(); Assert.Equal(10, j.Stake); Assert.Equal(5, j.Sum); Assert.True(LadderSystem.OnTerms(j));
        Assert.Equal(", at half of the " + Money.Credits(10) + " that turned on the suit", LadderSystem.TermsHalf(j));
        Assert.Equal($"You came to terms with {them.Name}, at half of the {Money.Credits(10)} that turned on the suit: {them.Name} paid {Money.Credits(5)}", LadderSystem.RulingSays(w, j, mine.Id));
        Assert.Contains(w.History, h => h.Text.Contains("at half of the " + Money.Credits(10) + " that turned on it") && h.Text.Contains(them.Name + " paid " + Money.Credits(5)));
        // a finding is not terms, and says no half
        Assert.Equal("", LadderSystem.TermsHalf(new JudgmentRecord { Kind = "suit", Judge = judge.Name, How = "ruled on the law", Stake = 10 }));
    }

    // ---------------- H-16: the forecast counts the pleader sent ----------------

    [Fact]
    public void H16_the_forecast_turns_with_a_pleader_who_would_turn_the_law_and_says_what_one_who_would_not_lacks()
    {
        var (_, w, me, mine, _, them, judge) = Quarrel();
        foreach (var c in w.LivingCharacters().Where(c => c.HouseId == them.Id)) { c.Skills["law"] = 1; c.Skills["oratory"] = 1; }
        var suit = Against(w, mine, them, judge, LadderSystem.Doubtful, rightIsMine: false, stake: 10);
        Assert.Equal("The law is doubtful, and if it leans at all it leans against you.", LadderSystem.LawFor(w, suit, mine.Id));
        Assert.StartsWith("A praetor who goes by it gives neither house the whole, and splits it: you pay", LadderSystem.RuledSays(w, suit, mine.Id));   // terms, not the whole (the playtest of 2026-12, politician I6)
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(LadderSystem.LawFor(w, suit, mine.Id) + " " + LadderSystem.RuledSays(w, suit, mine.Id), "doubtful"));   // said once (the playthrough)
        var weak = Person(w, mine, "weak"); weak.Skills["law"] = 1; weak.Skills["oratory"] = 0;
        LadderSystem.SendPleader(w, me, suit, weak);
        Assert.EndsWith("Test weak pleads it with law and oratory 1; it would take 4 to turn it.", LadderSystem.LawFor(w, suit, mine.Id));
        Assert.StartsWith("A praetor who goes by it gives neither house the whole, and splits it: you pay", LadderSystem.RuledSays(w, suit, mine.Id));   // terms, not the whole (the playtest of 2026-12, politician I6)
        var able = Person(w, mine, "able"); able.Skills["law"] = 5; able.Skills["oratory"] = 2;
        LadderSystem.SendPleader(w, me, suit, able);
        Assert.True(LadderSystem.PleaderTurns(w, suit, mine.Id));
        Assert.EndsWith("With Test able pleading (law and oratory 7 against 2), it turns your way at the hearing.", LadderSystem.LawFor(w, suit, mine.Id));
        Assert.Equal($"A praetor who goes by it gives neither house the whole, and splits it: {them.Name} pays you {LadderSystem.HalfSays(suit)} credits, with the law turned.", LadderSystem.RuledSays(w, suit, mine.Id));   // the pleader named once, in the sentence before (round 3); terms, not the whole (politician I6)
    }

    // ---------------- H-17: the richer house, named ----------------

    [Fact]
    public void H17_the_richer_house_is_named_with_both_treasuries()
    {
        var (_, w, _, mine, _, them, _) = Quarrel(); mine.Treasury.Credits = 2240; them.Treasury.Credits = 90;
        string says = $"the richer house, {mine.Name} ({Money.Held(mine.Treasury)} against {them.Name}'s {Money.Held(them.Treasury)})";
        Assert.StartsWith($"the richer house, {mine.Name} (224,", says);
        Assert.Equal(says, LadderSystem.RicherHouse(mine, them)); Assert.Equal(says, LadderSystem.RicherHouse(them, mine));
        Assert.Equal("the richer house", LadderSystem.RicherHouse(mine, null));
    }

    // ---------------- H-19: casting out lapses a charge that day ----------------

    [Fact]
    public void H19_the_box_says_what_becomes_of_a_charge_and_casting_out_lapses_it_that_day()
    {
        var (_, w, me, mine, kin, charge, _) = Charged();
        Assert.Single(LadderSystem.ChargesAgainst(w, kin));
        Assert.Contains("lapses that day: he is no longer of your house, and your house pays nothing for it.", LadderSystem.ChargesOnLeaving(w, kin, leaves: true));
        Assert.Contains("still falls on the house: he stays of it.", LadderSystem.ChargesOnLeaving(w, kin, leaves: false));
        Assert.Contains("lapses that day", DisownSystem.CastOutSays(w, kin)); Assert.Contains("still falls on the house", DisownSystem.StrikeSays(w, kin));
        DisownSystem.CastOutOf(w, me, kin);
        Assert.Equal(LadderSystem.Lapsed, charge.Outcome); Assert.Empty(LadderSystem.ChargesAgainst(w, kin));
        Assert.Contains(w.News, n => n.Text == $"The charge against Test kin has lapsed and will not be heard: Test kin is no longer of {mine.Name}.");
        Assert.Equal("", LadderSystem.ChargesOnLeaving(w, kin, leaves: true));
    }

    // ---------------- H-20: a ruling for life holds for that life ----------------

    [Fact]
    public void H20_a_province_the_court_found_yours_for_life_is_not_asked_for_while_you_live()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); var me = w.Protagonist!; var house = w.House(me.HouseId)!; var ctx = new CommandContext(w, TestContent.Rng());
        var (planet, idx) = w.ProvincesOf(house.Id).First(x => x.h.OwnerId != house.Id); var asker = w.House(planet.OwnerId)!;
        var d = new SeatDemand { Id = "demand_h20", HoldingId = planet.Id, Province = idx, ById = asker.Id, AgainstId = house.Id, ForId = asker.Id, Turn = w.Turn };
        w.SeatDemands.Add(d); w.WorldFlags.Add(ProvinceSystem.DemandFlag); house.Treasury.Credits = 200; w.Pools[me.Id].Influence = 6;
        foreach (var t in new[] { "Ruthless", "Arrogant" }) Economy.HeadOf(w, asker)!.NatureTraits.Remove(t);
        var cmd = new AnswerDemandOtherwiseCommand(me.Id, d.Id, ProvinceSystem.Court, Content.Holdings, tc.Senate);
        Assert.Contains("yours for life, and may not be asked for again while you live", cmd.Says(w));
        Assert.True(tc.Executor.TryExecute(cmd, ctx));
        Assert.Equal(me.Id, ProvinceSystem.RuledFor(w, planet, idx)?.Id);
        // years on, the peace long over, the asker may not ask again while the one it was found for lives
        planet.Provinces[idx].SettledUntil = 0; asker.Treasury.Influence = 99; w.Turn += 20;
        Assert.Equal($"the praetor's court found it {house.Name}'s for life in year {w.Turn - 20}, and {me.Name} lives", ProvinceSystem.DemandRefusal(w, Content.Holdings, asker, planet, idx, asker.Id));
        me.Alive = false;
        Assert.Null(ProvinceSystem.RuledFor(w, planet, idx));
        Assert.DoesNotContain("for life", ProvinceSystem.DemandRefusal(w, Content.Holdings, asker, planet, idx, asker.Id) ?? "");
    }

    // ---------------- H-21: a debt sued over is a real one, named ----------------

    [Fact]
    public void H21_a_suit_over_a_debt_is_brought_only_where_one_house_owes_the_other_and_names_the_debt()
    {
        var (tc, w, me, mine, ctx, them, _) = Quarrel();
        mine.Debt = 0; them.Debt = 0; w.HouseLoans.Clear();
        Assert.Null(LadderSystem.DebtBetween(w, mine, them)); Assert.DoesNotContain("debt", LadderSystem.Fitting(w, mine, them));
        // the house lent to sues over it, never the one that owes (the playtest of 2026-12, dynast B8: "Sue them over the debt" offered
        // to the borrower, the law with it): here your house lent, and brings it
        w.HouseLoans.Add(new HouseLoan { LenderId = mine.Id, BorrowerId = them.Id, Lent = 30, Owed = 21, Since = 4 });
        string debt = $"{them.Name} borrowed {Money.Credits(30)} of {mine.Name} in year 4, and owes {Money.Credits(21)} still";
        Assert.Equal(debt, LadderSystem.DebtBetween(w, mine, them)); Assert.Equal(debt, LadderSystem.DebtBetween(w, them, mine));
        Assert.Contains("debt", LadderSystem.Fitting(w, mine, them));
        Assert.Equal(debt, LadderSystem.Grounds(w, mine, them).Single(g => g.Matter == "debt").Record);
        Assert.DoesNotContain(LadderSystem.Grounds(w, them, mine), g => g.Matter == "debt");
        Assert.True(tc.Executor.TryExecute(new BringSuitCommand(me.Id, them.Id, "debt", Offices), ctx), new BringSuitCommand(me.Id, them.Id, "debt", Offices).Refusal(ctx));
        var suit = LadderSystem.SuitsNaming(w, mine.Id).Single();
        Assert.Equal(debt, suit.Record); Assert.Equal($"a debt ({debt})", LadderSystem.MatterOf(suit));
        Assert.Equal(debt, LadderSystem.RecordOf(w, mine, them, "debt"));
    }

    // ---------------- H-22: chips say whose ----------------

    [Fact]
    public void H22_many_of_one_house_moved_alike_stand_in_one_chip_and_a_skill_and_a_step_say_from_and_to()
    {
        var (_, w, me, mine, _) = Start(); var them = Others(w, mine)[0]; var head = Economy.HeadOf(w, them)!;
        var kin = Enumerable.Range(1, 4).Select(i => Person(w, them, "h22_" + i)).ToList();
        StakeItem Regard(Character c, int d) => new("regard", "shaking-hands", d, (d > 0 ? "+" : "−") + Math.Abs(d), c.Name + " thinks " + (d > 0 ? "better" : "worse") + " of you", d > 0, "0", Counted.Figure(d), c.Id);
        var skill = new StakeItem("skill:tactics", "crossed-swords", 1, "+1", "Tactics +1", true, "0", "1");
        var step = new StakeItem("career", "upgrade", 1, "Step up", "A step up in the service", true, "Administrator", "Governor");
        var items = new List<StakeItem> { Regard(head, -10) }; items.AddRange(kin.Select(k => Regard(k, -2))); items.Add(skill); items.Add(step);
        var grouped = ChipLines.Grouped(w, items);
        Assert.Equal(4, grouped.Count); Assert.Equal(head.Id, grouped[0].PersonId);   // the head moved by another figure keeps a chip of their own
        var group = grouped[1]; Assert.Equal((them.Id, 4), ChipLines.Kin(group)); Assert.Equal(-2, group.Amount); Assert.Equal("−2", group.Figure);
        Assert.Equal($"regard each, 4 of {them.Name}", ChipLines.Beside(w, group));
        foreach (var k in kin) Assert.Contains(k.Name, group.Words);
        Assert.Equal(FigureWords.Of(skill) + ", 0 to 1", ChipLines.Beside(w, skill));
        Assert.Equal("to Governor", ChipLines.Beside(w, step));
        // two of a house are two chips
        Assert.Equal(3, ChipLines.Grouped(w, items.Take(3).ToList()).Count);
    }

    // ---------------- H-23: a promise stops at +100 ----------------

    [Fact]
    public void H23_a_regard_promised_to_one_at_the_top_of_the_scale_says_nothing_more_and_a_promise_near_it_stops_there()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7); var me = w.Protagonist!;
        var other = w.LivingCharacters().First(c => c.HouseId != me.HouseId);
        var ectx = new EvalContext(w, new Binding(me.Id).With("superior", other.Id), TestContent.Rng(), Content);
        var choice = new Choice { Id = "grant", Effects = new IEffect[] { new AdjustRelationshipEffect("superior", "self", 8) } };
        w.Relationship(other.Id, me.Id).Disposition = 100;
        var top = Assert.Single(ChoiceStakes.Items(choice, ectx, me), i => i.Kind == "regard");
        Assert.Equal(0, top.Amount); Assert.Equal("0", top.Figure); Assert.Contains("already thinks as well of you as anyone can (+100)", top.Words); Assert.Equal(other.Id, top.PersonId);
        w.Relationship(other.Id, me.Id).Disposition = 96;
        var near = Assert.Single(ChoiceStakes.Items(choice, ectx, me), i => i.Kind == "regard");
        Assert.Equal(4, near.Amount); Assert.Equal("+4", near.Figure); Assert.Equal("100", near.After);
        // and what the person wants is said by its token
        me.Ambition = "amass_a_fortune";
        Assert.Equal(AmbitionSystem.Wants("amass_a_fortune", me), TextRenderer.Substitute("{self.want}", new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content)));
    }

    // ---------------- H-24: a service career that moves ----------------

    private static Character Officer(World w, Character me, House mine, int rank, int age)
    {
        me.CareerTrack = "military"; me.CareerRank = rank; me.Age = age; me.Flags.Remove(LifeSystem.RetiredChar);
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine.Id).OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        if (fleet == null) { var seat = w.Holdings.Values.First(h => h.IsPlanet); fleet = new Fleet { Id = "h24_fleet", OwnerId = mine.Id, Name = "Test", SystemId = seat.SystemId, Strength = 10 }; w.Fleets[fleet.Id] = fleet; }
        fleet.AdmiralId = me.Id; return me;
    }

    [Fact]
    public void H24_a_victory_in_command_promotes_at_the_year_end_or_says_why_not_and_the_next_step_says_what_it_needs()
    {
        var (_, w, me, mine, _) = Start(); Officer(w, me, mine, 1, LadderSystem.AgeFor(3));
        Assert.True(LadderSystem.InCommand(w, me));
        var needs = LadderSystem.NextStep(w, Content.Careers, me);
        var battle = Assert.Single(needs, n => n.Need == "a battle won in command"); Assert.StartsWith("0 of 1", battle.Have); Assert.False(battle.Met);
        Assert.StartsWith(Content.Careers.RankName("military", 2, w.Era) + ": a battle won in command (0 of 1)", LadderSystem.NextStepSays(w, Content.Careers, me));
        LadderSystem.WonInCommand(w, me);
        Assert.True(LadderSystem.NextStep(w, Content.Careers, me).Single(n => n.Need == "a battle won in command").Met);
        LadderSystem.CommandYear(w, Content.Careers);
        Assert.Equal(2, me.CareerRank); Assert.Equal(1, w.Counter(LadderSystem.VictoryStepCounter)); Assert.Equal(0, w.Counter(LadderSystem.WonInCommandKey(me.Id)));
        Assert.Contains(w.History, h => h.Text.Contains($"was made {Content.Careers.RankName("military", 2, w.Era)} for the victory won in command"));
        // too young for the next rung: the victory is noted, with when it raises him
        var (_, w2, me2, mine2, _) = Start(); Officer(w2, me2, mine2, 2, LadderSystem.AgeFor(1));
        LadderSystem.WonInCommand(w2, me2); LadderSystem.CommandYear(w2, Content.Careers);
        Assert.Equal(2, me2.CareerRank); Assert.Equal(1, w2.Counter(LadderSystem.WonInCommandKey(me2.Id)));
        Assert.Contains(w2.History, h => h.Text.Contains("The Admiralty noted") && h.Text.Contains($"would raise him to {Content.Careers.RankName("military", 3, w2.Era)} at {LadderSystem.AgeFor(2)}"));
    }

    [Fact]
    public void H24_years_in_command_count_as_the_years_work_at_the_rank()
    {
        var (_, w, me, mine, _) = Start(); Officer(w, me, mine, 1, LadderSystem.AgeFor(3));
        for (int i = 1; i < LadderSystem.ServedYears; i++) { LadderSystem.CommandYear(w, Content.Careers); Assert.Equal(1, me.CareerRank); Assert.Equal(i, w.Counter(LadderSystem.ServedKey(me.Id, 1))); }
        LadderSystem.CommandYear(w, Content.Careers);
        Assert.Equal(2, me.CareerRank);
        Assert.Contains(w.History, h => h.Text.Contains($"had had {Counted.Years(LadderSystem.ServedYears)} in command"));
    }
}
