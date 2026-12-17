using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 2 of the persona loop, brief E (rivals): agents as a menu with spying, theft and a guard, each with its odds in the same
/// words ("35 in 100"); the knife's odds of being done and of being traced, and its news at once; an opposition that censures, charges and
/// sues a player it hates, told with its cause, never in the first two years nor every year; an answer to a scheme found; a charge as a trial
/// at the year's end, with an advocate, witnesses, a judge leaned on, flight, and a verdict moment; the fine paid to the house that brought
/// it, a line in the year's book; the question before a charge; a secret put on a named one of the house with its year; the long reply of
/// one convicted; pacts between houses and the marriage that binds; and "your rival" only of a real rival.</summary>
public class R2RivalsETests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static OfficeCatalog Offices => Content.Offices;

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && !w.AtWar(mine.Id, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, params string[] natures)
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = h.Id, Age = 40, Sex = "male", CareerTrack = "law", CareerRank = 2 }; foreach (var n in natures) c.NatureTraits.Add(n);
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Sit(World w, Character c, string rung = LadderSystem.Praetor) { w.Magistrates.RemoveAll(m => m.CharacterId == c.Id); w.Magistrates.Add(new OfficeHolding { OfficeId = rung, HouseId = c.HouseId, CharacterId = c.Id, SinceTurn = w.Turn }); }
    private static OfficeDeed Deed(World w, Character who, string what = LadderSystem.TookAccounts, string rung = "quaestor", string against = "")
    {
        var d = new OfficeDeed { Id = "deed_" + who.Id + "_" + w.OfficeRecord.Count, CharacterId = who.Id, HouseId = who.HouseId, RungId = rung, Turn = w.Turn, What = what, AgainstId = against }; w.OfficeRecord.Add(d); return d;
    }
    private static (Character thief, Character judge, OfficeDeed deed) OnTheRecord(World w, House mine, string judgeNature = "Just")
    {
        var others = Others(w, mine); w.Magistrates.Clear(); w.OfficeRecord.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        var thief = Person(w, others[0], "e_thief"); var judge = judgeNature.Length > 0 ? Person(w, others[1], "e_judge", judgeNature) : Person(w, others[1], "e_judge"); Sit(w, judge);
        others[0].Treasury.Credits = Math.Max(others[0].Treasury.Credits, 200);
        return (thief, judge, Deed(w, thief, LadderSystem.TookGift, LadderSystem.Praetor, others[2].Id));
    }
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;
    private static void Marry(World w, Character a, Character b)
    {
        w.Marriages.Add(new Marriage { A = a.Id, B = b.Id, Since = w.Turn });
        foreach (var (x, y) in new[] { (a, b), (b, a) }) { var r = w.Relationship(x.Id, y.Id); r.Bond = BondType.Marriage; r.BondStrength = 50; }
    }
    private static List<Character> Targets(World w, House mine, int n) =>
        w.LivingCharacters().Where(c => c.HouseId != mine.Id && !World.Outsider(c.HouseId) && c.Age >= 18 && !c.Flags.Contains(DynastySystem.HiddenFlag)).OrderBy(c => c.Id, StringComparer.Ordinal).Take(n).ToList();

    // ---------------- E-01: agents as a menu: spy, steal, guard; the odds in one way of saying them ----------------

    [Fact]
    public void E01_every_scheme_on_a_person_says_its_agents_years_and_odds_in_100_and_the_pool_says_what_agents_do()
    {
        var (_, w, me, mine, ctx) = Start(); var t = Targets(w, mine, 1)[0]; w.PoolsFor(me.Id).Agents = 5;
        Assert.Contains(SchemeSystem.Spy, SchemeSystem.Kinds); Assert.Contains(SchemeSystem.Steal, SchemeSystem.Kinds);
        foreach (var kind in SchemeSystem.Kinds)
        {
            string note = SchemeSystem.NoteOf(w, kind, me, t);
            Assert.Matches(@"^1 agent · \d+ years? to its end · \d+ in 100 works · \d+ in 100 traced$", note);   // the years to its end (the playtest of 2026-12, D5)
            Assert.DoesNotContain("%", note);
            Assert.Null(new SchemeCommand(me.Id, SchemeCommand.Start, t.Id, kind).Refusal(ctx));
            Assert.True(SchemeSystem.Does(kind, t).Length > 0);
        }
        foreach (var word in new[] { "spy", "steal", "guard", "accident", "traced" }) Assert.Contains(word, SchemeSystem.AgentsDo);
        Assert.Equal("35 in 100", SchemeSystem.In100(35));
    }

    [Fact]
    public void E01_spies_in_a_house_learn_its_heads_plans_and_a_theft_takes_from_its_treasury()
    {
        var (_, w, me, mine, _) = Start(); me.Skills["intrigue"] = 10;
        var targets = Targets(w, mine, 30); int credits = mine.Treasury.Credits;
        for (int i = 0; i < targets.Count; i++) SchemeSystem.Start(w, me, targets[i], i % 2 == 0 ? SchemeSystem.Spy : SchemeSystem.Steal).Progress = 99;
        w.Turn++; SchemeSystem.Tick(w);
        var spied = w.Houses.Values.Where(h => h.Id != mine.Id && SchemeSystem.SpiedUntil(w, mine.Id, h.Id) > 0).ToList();
        Assert.NotEmpty(spied);
        Assert.All(spied, h => Assert.Equal(w.Turn + SchemeSystem.SpyYears, SchemeSystem.SpiedUntil(w, mine.Id, h.Id)));
        var lines = SchemeSystem.Learned(w, mine, spied[0], k => k);
        Assert.Contains(lines, l => l.Contains(Economy.HeadOf(w, spied[0])!.Name + " thinks") && (l.Contains("plan against your house") || l.Contains("means to move against your house")));
        Assert.Contains(lines, l => l.Contains("hulls") || l.Contains("hull"));
        Assert.Empty(SchemeSystem.Learned(w, mine, Others(w, mine).First(h => SchemeSystem.SpiedUntil(w, mine.Id, h.Id) == 0), k => k));   // nothing of a house nobody spies on
        Assert.True(w.Counter("schemes_stolen") > 0);
        Assert.True(mine.Treasury.Credits > credits || Resource.All.Any(r => r != Resource.Credits && mine.Treasury.Get(r) > 0));
    }

    [Fact]
    public void E01_agents_kept_home_make_a_scheme_against_the_house_less_likely_to_work_and_likelier_found_for_the_year()
    {
        var (tc, w, me, mine, ctx) = Start(); var enemy = Economy.HeadOf(w, Others(w, mine)[0])!; enemy.Skills["intrigue"] = 5; w.PoolsFor(me.Id).Agents = 5;
        int works = SchemeSystem.Works(w, SchemeSystem.Discredit, enemy, me), found = SchemeSystem.Found(w, enemy, me), traced = SchemeSystem.Traced(w, enemy, me);
        var guard = new SchemeCommand(me.Id, SchemeCommand.Guard, mine.Id);
        Assert.Null(guard.Refusal(ctx)); Assert.True(tc.Executor.TryExecute(guard, ctx));
        Assert.Equal(1, SchemeSystem.GuardOf(w, mine.Id)); Assert.Equal(4, w.PoolsFor(me.Id).Agents);
        Assert.Equal(Math.Max(SchemeSystem.WorkLeast, works - SchemeSystem.GuardWorks), SchemeSystem.Works(w, SchemeSystem.Discredit, enemy, me));
        Assert.True(SchemeSystem.Found(w, enemy, me) > found || found >= SchemeSystem.FoundMost);
        Assert.True(SchemeSystem.Traced(w, enemy, me) > traced || traced >= SchemeSystem.TraceMost);
        for (int i = 1; i < SchemeSystem.GuardMost; i++) Assert.True(tc.Executor.TryExecute(new SchemeCommand(me.Id, SchemeCommand.Guard, mine.Id), ctx));
        Assert.Contains("kept home already", new SchemeCommand(me.Id, SchemeCommand.Guard, mine.Id).Refusal(ctx));
        Assert.Contains("6 in 100", SchemeSystem.GuardSays(w, mine.Id));
        w.Turn++; Assert.Equal(0, SchemeSystem.GuardOf(w, mine.Id));   // they go back to other work when the year ends
    }

    // ---------------- E-02: the knife: both odds, in words, and the news at once ----------------

    [Fact]
    public void E02_the_knife_says_the_odds_it_is_done_and_traced_and_what_came_of_it_is_told_at_once()
    {
        var (tc, w, me, mine, ctx) = Start(); var t = Targets(w, mine, 3).Last(); w.PoolsFor(me.Id).Agents = 5;
        int done = AssassinateCommand.DoneIn100(w, me, t), traced = AssassinateCommand.TracedIn100(w, me, t);
        Assert.Equal($"{done} in 100 that it is done; {traced} in 100 that it is traced to you", AssassinateCommand.OddsSays(w, me, t));
        Assert.InRange(traced, 100 - done, 100);   // a miss is always traced
        int news = w.News.Count; string name = t.Name;
        Assert.True(tc.Executor.TryExecute(new AssassinateCommand(me.Id, t.Id, Content.Friction), ctx));
        Assert.Contains(w.News.Skip(news), n => n.Text.StartsWith(name + " is dead. ", StringComparison.Ordinal) || n.Text.StartsWith("The attempt on " + name + " failed", StringComparison.Ordinal));
        Assert.DoesNotContain(" %", string.Join("\n", w.News.Select(n => n.Text)));
    }

    // ---------------- E-03: an opposition ----------------

    [Fact]
    public void E03_a_hated_player_meets_censures_charges_and_suits_at_least_three_in_twenty_years_never_more_than_two_a_year_and_none_in_the_first_two()
    {
        var (tc, w, me, mine, _) = Start(); var per = new List<int>(); var told = new List<string>(); int twice = 0;
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++)
        {
            foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id)))
                if (Economy.HeadOf(w, h) is { } head && w.Protagonist is { } p) w.Relationship(head.Id, p.Id).Disposition = -80;
            int before = Opposition.Acts(w), news = w.News.Count;
            tc.EndTurn(); tc.BeginTurn();
            per.Add(Opposition.Acts(w) - before);
            var year = w.News.Skip(news).Select(n => n.Text).ToList(); told.AddRange(year);
            // a motion against the house is told once, with its count and why: never a second line restating it (the brief said it twice)
            twice += year.Count(t => t.Contains("moves to censure your house") || t.Contains("moves that the Senate censure your house")) > year.Count(t => t.Contains("moves that the Senate censure your house") && t.Contains("It is counted")) ? 1 : 0;
        }
        Assert.Equal(0, twice);
        Assert.Equal(0, per[0]); Assert.Equal(0, per[1]);
        Assert.True(per.Sum() >= 3, $"acts by year: {string.Join(",", per)}");
        Assert.All(per, n => Assert.InRange(n, 0, Opposition.MostAYear));
        // each told with its cause
        // round 2, B-08: the cause is said in words, never a figure ("counts your slights against him", "took up X's quarrel with you")
        Assert.Contains(told, t => (t.Contains("moves that the Senate censure your house") || t.Contains(" charges ") || t.Contains("brings a suit against your house") || t.Contains("goes to law against"))
            && System.Text.RegularExpressions.Regex.IsMatch(t, @"(moves that the Senate censure your house[^.]*\. It is counted[^.]*|charges [^.]+|brings a suit against your house[^.]+|goes to law against [^.]+)\. [^.]*\byour?\b"));
        // one censure at a time: the notice of it is never said twice in a year
        Assert.All(told.Where(t => t.StartsWith("Your house is under the Senate's censure", StringComparison.Ordinal)).GroupBy(t => t), g => Assert.Single(g));
    }

    [Fact]
    public void E03_at_the_default_settings_the_opposition_acts_in_twenty_years_but_not_every_year()
    {
        var (tc, w, _, _, _) = Start("the_circling_heir", 1); var years = new List<int>();
        for (int y = 0; y < 20 && !w.IsDynastyDead; y++) { int before = Opposition.Acts(w); tc.EndTurn(); tc.BeginTurn(); if (Opposition.Acts(w) > before) years.Add(y); }
        Assert.True(Opposition.Acts(w) >= 1, "no act of the opposition in twenty years");
        Assert.True(years.Count < 20);
    }

    [Fact]
    public void E03_the_house_the_player_censured_charged_or_sued_answers_it_and_a_provoked_house_is_likelier_to_act()
    {
        var (_, w, me, mine, _) = Start(); var them = Others(w, mine)[0]; var head = Economy.HeadOf(w, them)!;
        int calm = Opposition.Chance(w, them, head, -40, "");
        RegardBook.Move(w, head.Id, me.Id, -10, RegardBook.Suit);
        Assert.Equal(RegardBook.Suit, Opposition.Provoked(w, head, me));
        Assert.Equal(calm + Opposition.ChanceProvoked, Opposition.Chance(w, them, head, -40, RegardBook.Suit));
        w.Turn += Opposition.ProvokedYears + 1; Assert.Equal("", Opposition.Provoked(w, head, me));   // and in time it is forgotten
    }

    // ---------------- E-04: answering a scheme found ----------------

    [Fact]
    public void E04_a_scheme_found_against_the_house_is_a_report_with_four_answers()
    {
        var (tc, w, me, mine, ctx) = Start();
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id)))
            if (Economy.HeadOf(w, h) is { } head) { w.Relationship(head.Id, me.Id).Disposition = -80; head.Skills["intrigue"] = 0; }
        mine.Duties.RemoveAll(d => true);
        var spy = Person(w, mine, "e_spymaster"); spy.Skills["intrigue"] = 10; mine.Duties.Add(new Duty { Role = HouseholdSystem.Spymaster, HolderId = spy.Id, Since = w.Turn });
        for (int y = 0; y < 60 && SchemeSystem.Waiting(w).Count == 0; y++) { w.Turn++; SchemeSystem.Tick(w); }
        var f = Assert.Single(SchemeSystem.Waiting(w).Take(1)); var oh = w.House(f.OwnerHouseId)!;
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Key == Questions.Scheme + ":" + f.Id);
        Assert.Equal("Agents of " + oh.Name, q.Title);
        Assert.Equal(new[] { SchemeSystem.Expose, SchemeSystem.Buy, SchemeSystem.InKind, SchemeSystem.Known }, q.Answers.Select(a => a.Id).ToArray());
        Assert.Contains("They ", q.Body);
        Assert.Contains("in 100 that it works", q.Answers.Single(a => a.Id == SchemeSystem.InKind).Says);
        // let it be known: free, the schemer thinks the worse of you, and the next is likelier found
        var owner = w.Char(f.OwnerId)!; int regard = Regard(w, owner, me), found = SchemeSystem.Found(w, owner, me);
        Assert.True(tc.Executor.TryExecute(q.Answers.Single(a => a.Id == SchemeSystem.Known).Command!, ctx));
        Assert.Equal(SchemeSystem.Known, f.Answer); Assert.True(Regard(w, owner, me) < regard || regard <= -100);
        Assert.True(SchemeSystem.Found(w, owner, me) > found);
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Key == q.Key);
        // unanswered, it lapses after the year it is asked in
        var g = new SchemeFound { Id = "found_e_late", OwnerId = owner.Id, OwnerHouseId = oh.Id, TargetId = me.Id, Kind = SchemeSystem.Discredit, Turn = w.Turn };
        w.SchemesFound.Add(g); SchemeSystem.Tick(w); Assert.Equal("", g.Answer); w.Turn++; SchemeSystem.Tick(w); Assert.Equal("lapsed", g.Answer);
    }

    [Fact]
    public void E04_exposed_in_the_Senate_bought_off_or_answered_in_kind_each_does_what_it_says_and_a_secret_says_which_deed()
    {
        var (tc, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var owner = Economy.HeadOf(w, them)!; w.Turn = Math.Max(w.Turn, 8);
        var steward = Person(w, mine, "e_steward"); mine.Duties.RemoveAll(d => d.Role == HouseholdSystem.Steward); mine.Duties.Add(new Duty { Role = HouseholdSystem.Steward, HolderId = steward.Id, Since = w.Turn });
        var deed = new OfficeDeed { Id = "deed_found_e", CharacterId = steward.Id, HouseId = mine.Id, Turn = w.Turn, What = SchemeSystem.SecretDeed, Done = w.Turn - 3, Says = "sold a lane chart to a free company" };
        w.OfficeRecord.Add(deed);
        SchemeFound Found(string id) { var f = new SchemeFound { Id = id, OwnerId = owner.Id, OwnerHouseId = them.Id, TargetId = me.Id, Kind = SchemeSystem.Secret, Turn = w.Turn - 1, Worked = true, DeedId = deed.Id }; w.SchemesFound.Add(f); return f; }
        var a = Found("found_e_a");
        Assert.Contains($"your steward {steward.Name} sold a lane chart to a free company in year {w.Turn - 3}", SchemeSystem.AfterSays(w, a));
        // exposed: 1 influence, their legitimacy, and the chamber leans away from their motions this year
        w.PoolsFor(me.Id).Influence = 5; int legit = them.Legitimacy;
        Assert.True(tc.Executor.TryExecute(new SchemeCommand(me.Id, SchemeCommand.Answer, a.Id, SchemeSystem.Expose), ctx));
        Assert.Equal(4, w.PoolsFor(me.Id).Influence); Assert.Equal(Math.Max(0, legit - SchemeSystem.ExposeLegitimacy), them.Legitimacy);
        Assert.Equal(-SchemeSystem.ExposeLean, SchemeSystem.ExposedLean(w, mine.Id, them.Id));
        // bought: credits, the deed struck from the record, and no agents on the house for years
        var b = Found("found_e_b"); mine.Treasury.Credits = 100;
        Assert.True(tc.Executor.TryExecute(new SchemeCommand(me.Id, SchemeCommand.Answer, b.Id, SchemeSystem.Buy), ctx));
        Assert.Equal(100 - SchemeSystem.BuyCredits, mine.Treasury.Credits); Assert.DoesNotContain(w.OfficeRecord, d => d.Id == deed.Id);
        Assert.Equal(w.Turn + SchemeSystem.BoughtYears, w.Counter(SchemeSystem.BoughtKey(owner.Id)));
        // in kind: a scheme of yours on the schemer
        var c = Found("found_e_c"); w.PoolsFor(me.Id).Agents = 3;
        Assert.True(tc.Executor.TryExecute(new SchemeCommand(me.Id, SchemeCommand.Answer, c.Id, SchemeSystem.InKind), ctx));
        Assert.NotNull(SchemeSystem.Against(w, me.Id, owner.Id)); Assert.Equal(2, w.PoolsFor(me.Id).Agents);
        Assert.NotNull(new SchemeCommand(me.Id, SchemeCommand.Answer, c.Id, SchemeSystem.Known).Refusal(ctx));   // answered once
    }

    // ---------------- E-05, E-06, E-07, E-08: a charge is a trial at the year's end, its fine goes to the house that brought it ----------------

    [Fact]
    public void E05_a_charge_is_a_trial_at_the_years_end_and_each_side_may_hire_an_advocate_or_gather_witnesses()
    {
        var (tc, w, me, mine, ctx) = Start(); var (thief, judge, deed) = OnTheRecord(w, mine, "");
        var bh = Economy.HeadOf(w, w.House(judge.HouseId)!)!; var ah = Economy.HeadOf(w, w.House(thief.HouseId)!)!; w.Relationship(bh.Id, ah.Id).Disposition = 0;   // no friend of the accused
        mine.Treasury.Credits = 100; w.PoolsFor(me.Id).Influence = 5; w.PoolsFor(me.Id).Agents = 3;
        Assert.True(tc.Executor.TryExecute(new ProsecutionCommand(me.Id, ProsecutionCommand.Prosecute, deed.Id, Offices), ctx));
        var trial = Assert.Single(w.Indictments); Assert.Equal("", trial.Outcome); Assert.Equal(w.Turn, trial.HearTurn); Assert.False(deed.Answered);
        Assert.Contains(trial, LadderSystem.TrialsOf(w, mine.Id)); Assert.Contains(trial, LadderSystem.TrialsOf(w, thief.HouseId));
        Assert.Contains(w.History, h => h.Text.Contains("The trial was set for the year's end, before " + judge.Name));
        Assert.Equal("at the end of this year", LadderSystem.HearsSays(w, trial));
        int before = LadderSystem.TrialOdds(w, trial).chance, credits = mine.Treasury.Credits, pleads = LadderSystem.ProsecutionAt(w, trial);
        Assert.True(tc.Executor.TryExecute(new TrialCommand(me.Id, LadderSystem.Hire, trial.Id), ctx));
        Assert.Equal(LadderSystem.HireEdge, trial.ProsecutionHired); Assert.Equal(credits - LadderSystem.HireCredits, mine.Treasury.Credits);
        Assert.Contains("hired already", new TrialCommand(me.Id, LadderSystem.Hire, trial.Id).Refusal(ctx));
        Assert.True(tc.Executor.TryExecute(new TrialCommand(me.Id, LadderSystem.Witnesses, trial.Id), ctx));
        Assert.Equal(2, w.PoolsFor(me.Id).Agents); Assert.Equal(LadderSystem.WitnessEdge, trial.Witnesses);
        int after = LadderSystem.TrialOdds(w, trial).chance;
        Assert.Equal(pleads + LadderSystem.HireEdge + LadderSystem.WitnessEdge, LadderSystem.ProsecutionAt(w, trial));
        Assert.True(after >= before, $"{before} then {after}");
        Assert.Matches(@"^\d+ in 100 that it is found proved$", LadderSystem.TrialOddsSays(w, trial));
        LadderSystem.HearDue(w, Offices);
        Assert.NotEqual("", trial.Outcome); Assert.Equal(w.Turn, trial.HeardTurn); Assert.Empty(LadderSystem.TrialsOf(w, mine.Id));
    }

    [Fact]
    public void E05_one_of_the_house_charged_may_go_into_exile_before_the_verdict_and_it_is_proved_in_the_absence()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); w.Magistrates.Clear(); w.OfficeRecord.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        var kin = Person(w, mine, "e_kin"); var judge = Person(w, others[1], "e_judge", "Just"); Sit(w, judge);
        var deed = Deed(w, kin, LadderSystem.TookGift, LadderSystem.Praetor, others[2].Id); var accuser = others[0];
        var c = LadderSystem.Indict(w, Offices, Economy.HeadOf(w, accuser)!, deed, "It has not forgotten year 1.");
        Assert.Contains(w.News, n => n.Text.Contains("charges ") && n.Text.Contains(kin.Name) && n.Text.Contains("the house answers for it") && n.Text.EndsWith("It has not forgotten year 1.", StringComparison.Ordinal));
        mine.Treasury.Credits = 100; int theirs = accuser.Treasury.Credits;
        var exile = new AnswerChargeCommand(me.Id, c.Id, ChargeSystem.ExileAnswer, tc.Charges);
        Assert.Null(exile.Refusal(ctx)); Assert.True(tc.Executor.TryExecute(exile, ctx));
        Assert.Equal(ChargeSystem.Exiled, c.Outcome);
        Assert.Equal(100 - LadderSystem.FineCredits, mine.Treasury.Credits); Assert.Equal(theirs + LadderSystem.FineCredits, accuser.Treasury.Credits);
        Assert.Contains(w.Judgments, j => j.Kind == "charge" && j.WinnerId == accuser.Id && j.LoserId == mine.Id && j.How.Contains("absence"));
    }

    [Fact]
    public void E05_the_verdict_on_the_head_of_a_house_the_player_charged_is_a_card_with_the_accused_and_the_praetor()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); w.Magistrates.Clear(); w.OfficeRecord.Clear(); w.Indictments.Clear(); w.Judgments.Clear();
        var them = others.First(h => !ChargeSystem.Powerful(w, Economy.HeadOf(w, h))); var head = Economy.HeadOf(w, them)!; head.NatureTraits.Add("Honorable");   // an honourable head does not flee
        var bench = others.First(h => h.Id != them.Id); var judge = Person(w, bench, "e_judge", "Just"); Sit(w, judge);
        var deed = Deed(w, head, LadderSystem.TookGift, LadderSystem.Praetor, others.First(h => h.Id != them.Id && h.Id != bench.Id).Id);
        them.Treasury.Credits = Math.Max(them.Treasury.Credits, 200); w.PoolsFor(me.Id).Influence = 5;
        var trial = LadderSystem.Indict(w, Offices, me, deed); Assert.Equal(w.Turn, trial.HearTurn);
        trial.ProsecutionHired = 10;   // before an upright praetor a prosecution that out-pleads the defence by four or more is sure (round 3: the upright weigh the pleading)
        LadderSystem.HearDue(w, Offices); Assert.Equal(LadderSystem.Proved, trial.Outcome);
        w.Turn++;
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Key == "prosecuted:" + trial.Id);
        Assert.Equal(YearMoments.CardAt, m.Weight); Assert.Equal(head.Name + " is convicted", m.Title);
        Assert.Equal(head.Id, m.Lead[0].Id); Assert.Contains(m.Around, f => f.Id == judge.Id);
        Assert.Contains("paid your house", m.Text);
        Assert.Contains(YearMoments.Cards(w, Content), x => x.Key == m.Key);
        Assert.DoesNotContain(YearMoments.For(w, Content), x => x.Title == "Your charge is proved");   // one moment, not two
    }

    [Fact]
    public void E06_a_proved_charge_pays_the_fine_to_the_house_that_brought_it_and_the_years_book_has_the_line_and_closes()
    {
        var (tc, w, me, mine, ctx) = Start(); var (thief, judge, deed) = OnTheRecord(w, mine); var them = w.House(thief.HouseId)!;
        w.PoolsFor(me.Id).Influence = 5; thief.NatureTraits.Add("Honorable");
        Assert.True(tc.Executor.TryExecute(new ProsecutionCommand(me.Id, ProsecutionCommand.Prosecute, deed.Id, Offices), ctx));
        tc.EndTurn(); tc.BeginTurn();
        var trial = w.Indictments.Single(c => c.DeedId == deed.Id); Assert.Equal(LadderSystem.Proved, trial.Outcome);
        var ruling = Assert.Single(w.Judgments, j => j.Kind == "charge" && j.WinnerId == mine.Id);
        Assert.Equal(LadderSystem.FineCredits, ruling.Sum);
        var acc = YearInBrief.Accounts(w, Resource.Credits)!; var lines = TurnStages.Besides(w, acc.Besides);
        var line = Assert.Single(lines, l => l.What.StartsWith("By order of the court, from " + them.Name, StringComparison.Ordinal));
        Assert.Equal((long)LadderSystem.FineCredits * Money.PerUnit, line.By);
        var check = YearInBrief.Closes(w); Assert.NotNull(check); Assert.True(check!.Closes, check.Says((w.Turn - 1).ToString(), w.Turn.ToString()));
    }

    [Fact]
    public void E08_the_question_before_a_charge_says_its_cost_what_the_house_will_think_and_the_trial_it_sets()
    {
        var (_, w, _, mine, _) = Start(); var (thief, judge, deed) = OnTheRecord(w, mine);
        var (title, text) = LadderSystem.BringSays(w, deed, mine.Id);
        Assert.Equal($"Bring the charge against {thief.Name}?", title);
        Assert.StartsWith($"{LadderSystem.ProsecuteInfluence} influence. {w.House(thief.HouseId)!.Name} will think −{LadderSystem.ProvedRegard} of you if it is proved, −{LadderSystem.LetGoRegard} if not. ", text);
        Assert.Contains($"The trial is before {judge.Name}, praetor, who is upright", text); Assert.Contains("at the end of this year", text);
        Assert.DoesNotContain("—", text);
    }

    // ---------------- E-09: a secret is put on a named one of the house, with its year ----------------

    [Fact]
    public void E09_a_secret_dug_up_is_put_on_a_named_one_of_the_house_with_a_year_and_the_charge_names_him()
    {
        var (_, w, me, mine, _) = Start(); var them = Others(w, mine)[0]; var owner = Economy.HeadOf(w, them)!;
        var steward = Person(w, mine, "e_steward"); mine.Duties.RemoveAll(d => d.Role == HouseholdSystem.Steward); mine.Duties.Add(new Duty { Role = HouseholdSystem.Steward, HolderId = steward.Id, Since = w.Turn });
        w.Turn = Math.Max(w.Turn, 8);
        var s = new Scheme { Id = "e_secret", Kind = SchemeSystem.Secret, OwnerId = owner.Id, TargetId = me.Id, Since = w.Turn - 3 };
        var (who, _, done) = SchemeSystem.SecretOf(w, s, me);
        Assert.Equal(mine.Id, who.HouseId); Assert.NotEqual(Economy.HeadOf(w, mine)!.Id, who.Id);   // the head only when nobody else fits
        Assert.InRange(done, w.Turn - 5, w.Turn - 1);
        Assert.Equal("your steward " + steward.Name, SchemeSystem.NameOf(w, steward));
        // a real deed of the house is preferred: a killing never proven
        LifeSystem.Note(w, steward, LifeSystem.BloodKind, "Had Test Victim of House Elsewhere killed. Nothing was proven.");
        var (who2, says2, _) = SchemeSystem.SecretOf(w, s, me);
        Assert.Equal(steward.Id, who2.Id); Assert.Equal("had Test Victim of House Elsewhere killed", says2);
        // and the charge names him
        w.Magistrates.Clear(); var judge = Person(w, Others(w, mine)[1], "e_judge", "Just"); Sit(w, judge);
        var deed = new OfficeDeed { Id = "deed_e_secret", CharacterId = steward.Id, HouseId = mine.Id, Turn = w.Turn, What = SchemeSystem.SecretDeed, Done = done, Says = "sold a lane chart to a free company" };
        w.OfficeRecord.Add(deed); int news = w.News.Count;
        LadderSystem.Indict(w, Offices, owner, deed);
        Assert.Contains(w.News.Skip(news), n => n.Text.Contains($"charges your steward {steward.Name}, who sold a lane chart to a free company in year {done}") && n.Text.Contains("the house answers for it"));
    }

    // ---------------- E-10: the long reply ----------------

    [Fact]
    public void E10_one_the_player_convicted_writes_the_long_reply_once_within_ten_years_with_the_callback()
    {
        var (tc, w, me, mine, ctx) = Start(); var (thief, judge, deed) = OnTheRecord(w, mine); thief.NatureTraits.Add("Honorable");
        w.PoolsFor(me.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new ProsecutionCommand(me.Id, ProsecutionCommand.Prosecute, deed.Id, Offices), ctx));
        LadderSystem.HearDue(w, Offices); Assert.Equal(LadderSystem.Proved, w.Indictments.Single().Outcome);
        Assert.Contains(LadderSystem.LongReplyChar, thief.Flags);
        int since = w.Turn; var told = new List<string>();
        for (int y = 1; y <= LadderSystem.ReplyYears; y++)
        {
            w.Turn = since + y; int news = w.News.Count;
            Opposition.Tick(w, tc.Senate, Offices);
            told.AddRange(w.News.Skip(news).Select(n => n.Text));
        }
        Assert.Equal(1, w.Counter("long_replies"));
        Assert.Contains(told, t => t.Contains($"{thief.Name} has written his long reply:"));

        Assert.DoesNotContain(LadderSystem.LongReplyChar, thief.Flags);
    }

    [Fact]
    public void E10_one_who_dies_owing_the_long_reply_leaves_it_to_an_heir()
    {
        var (tc, w, me, mine, _) = Start(); var them = Others(w, mine)[0];
        var convicted = Person(w, them, "e_convicted"); var son = Person(w, them, "e_son"); son.FatherId = convicted.Id; son.Age = 20;
        LadderSystem.MarkReply(w, convicted); Assert.Contains(LadderSystem.LongReplyChar, convicted.Flags);
        DynastySystem.Die(w, convicted.Id, "of a fever");
        Opposition.Tick(w, tc.Senate, Offices);
        Assert.Contains(LadderSystem.LongReplyChar, son.Flags); Assert.DoesNotContain(LadderSystem.LongReplyChar, convicted.Flags);
    }

    // ---------------- E-11: pacts between houses, and the marriage that binds ----------------

    [Fact]
    public void E11_a_house_bound_to_yours_by_a_marriage_of_its_heads_close_kin_will_not_make_war_on_you()
    {
        var (_, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var head = Economy.HeadOf(w, them)!;
        var daughter = Person(w, them, "e_daughter"); daughter.Sex = "female"; daughter.FatherId = head.Id; daughter.Age = 22;
        var son = Person(w, mine, "e_son"); son.Age = 24;
        Assert.Null(HousePacts.MarriageBar(w, them.Id));
        Assert.Contains("will not make war on your house", HousePacts.MarriageSays(w, daughter));
        Marry(w, son, daughter);
        var bar = HousePacts.MarriageBar(w, them.Id); Assert.NotNull(bar);
        w.PoolsFor(head.Id).Influence = 9;
        var war = new DeclareWarCommand(head.Id, mine.Id, Content.Fleets);
        Assert.Equal(HousePacts.BarSays(w, bar!), war.Refusal(ctx));
        Assert.Contains("will not make war on you while the marriage stands", war.Refusal(ctx));
    }

    [Fact]
    public void E11_a_pact_is_made_with_a_house_that_thinks_well_of_yours_and_an_attack_on_either_calls_the_other()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); var friend = others[0]; var attacker = others[1];
        var fh = Economy.HeadOf(w, friend)!; w.PoolsFor(me.Id).Influence = 5;
        w.Relationship(fh.Id, me.Id).Disposition = 10;
        var offer = new PactCommand(me.Id, PactCommand.Offer, friend.Id);
        Assert.Contains($"+{HousePacts.RegardAt}", offer.Refusal(ctx));
        w.Relationship(fh.Id, me.Id).Disposition = 40;
        Assert.Null(offer.Refusal(ctx)); Assert.True(tc.Executor.TryExecute(offer, ctx));
        var pact = HousePacts.Between(w, mine.Id, friend.Id); Assert.NotNull(pact); Assert.Equal(w.Turn + HousePacts.Years, pact!.Until);
        Assert.Equal(5 - HousePacts.Influence, w.PoolsFor(me.Id).Influence);
        Assert.Contains("has a pact already", new PactCommand(me.Id, PactCommand.Offer, others[2].Id).Refusal(ctx));
        Assert.Contains("a pact stands", new DeclareWarCommand(me.Id, friend.Id, Content.Fleets).Refusal(ctx));
        // the friend is attacked: the player is asked, in the year's reports
        HousePacts.Attacked(w, attacker.Id, friend.Id);
        Assert.Same(pact, HousePacts.Call(w));
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Pact);
        Assert.Equal(new[] { PactCommand.Join, PactCommand.Refuse }, q.Answers.Select(a => a.Id).ToArray());
        Assert.True(tc.Executor.TryExecute(q.Answers[0].Command!, ctx));
        var joined = Assert.Single(w.Wars, x => x.Between(mine.Id, attacker.Id)); Assert.Equal(friend.Id, joined.ForAlly);
        Assert.Null(HousePacts.Call(w)); Assert.NotNull(HousePacts.Between(w, mine.Id, friend.Id));
    }

    [Fact]
    public void E11_a_house_of_the_Reach_keeps_its_pact_by_its_regard_and_means_and_one_that_refuses_breaks_it()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine).Where(h => FleetSystem.StrengthOf(w, h.Id) > 0).ToList();
        var ally = others.OrderByDescending(h => FleetSystem.StrengthOf(w, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        var defender = others.First(h => h.Id != ally.Id); var aggressor = others.First(h => h.Id != ally.Id && h.Id != defender.Id && !w.AtWar(h.Id, ally.Id) && FleetSystem.Truce(w, ally.Id, h.Id) == null);
        var ah = Economy.HeadOf(w, ally)!; var dh = Economy.HeadOf(w, defender)!;
        w.Relationship(ah.Id, dh.Id).Disposition = 50;
        var pact = HousePacts.Make(w, ally, defender);
        HousePacts.Attacked(w, aggressor.Id, defender.Id);
        Assert.Equal(HousePacts.Joins(w, ally.Id, aggressor.Id, defender.Id) || w.AtWar(ally.Id, aggressor.Id), w.AtWar(ally.Id, aggressor.Id));
        if (w.AtWar(ally.Id, aggressor.Id)) Assert.Equal(defender.Id, w.Wars.Single(x => x.Between(ally.Id, aggressor.Id)).ForAlly);
        // a second pact, with an ally that thinks ill of the defender: it refuses, and the pact is broken
        var w2 = Start().w; var o2 = Others(w2, w2.House(w2.Protagonist!.HouseId)!);
        var a2 = o2[0]; var d2 = o2[1]; var g2 = o2[2]; var a2h = Economy.HeadOf(w2, a2)!; var d2h = Economy.HeadOf(w2, d2)!;
        w2.Relationship(a2h.Id, d2h.Id).Disposition = -40; int before = Regard(w2, d2h, a2h);
        var p2 = HousePacts.Make(w2, a2, d2); HousePacts.Attacked(w2, g2.Id, d2.Id);
        Assert.False(w2.AtWar(a2.Id, g2.Id)); Assert.False(p2.Stands(w2.Turn)); Assert.Equal(before + HousePacts.RefusedRegard, Regard(w2, d2h, a2h));
    }

    [Fact]
    public void E11_houses_of_the_Reach_make_pacts_among_themselves_now_and_then()
    {
        var (_, w, _, mine, _) = Start(); var others = Others(w, mine);
        var a = Economy.HeadOf(w, others[0])!; var b = Economy.HeadOf(w, others[1])!;
        w.Relationship(a.Id, b.Id).Disposition = 60; w.Relationship(b.Id, a.Id).Disposition = 60;
        int withNew = 0, span = 3 * HousePacts.AiOneIn;
        for (int y = 0; y < span; y++) { int n = w.Pacts.Count; w.Turn++; HousePacts.Tick(w); if (w.Pacts.Count > n) withNew++; Assert.InRange(w.Pacts.Count - n, 0, 1); }
        Assert.NotEmpty(w.Pacts); Assert.InRange(withNew, 1, span - 1);   // now and then: at least once, one a year at most, and not every year
        Assert.All(w.Pacts, p => Assert.DoesNotContain(mine.Id, new[] { p.A, p.B }));
    }

    // ---------------- E-12: "your rival" only of a real rival ----------------

    [Fact]
    public void E12_one_is_your_rival_only_when_the_game_made_them_so()
    {
        var (_, w, me, mine, _) = Start(); var others = Others(w, mine); var them = others[0];
        var hanne = Person(w, them, "e_hanne"); w.Relationship(hanne.Id, me.Id).Disposition = 10; w.Relationship(me.Id, hanne.Id).Disposition = 10;
        Assert.False(FeudSystem.IsRival(w, me, hanne));
        w.Relationship(hanne.Id, me.Id).Disposition = FeudSystem.RivalAt; Assert.True(FeudSystem.IsRival(w, me, hanne));   // an enemy
        w.Relationship(hanne.Id, me.Id).Disposition = -20; Assert.False(FeudSystem.IsRival(w, me, hanne));
        w.WorldFlags.Add(FeudSystem.ChosenRivalFlag + them.Id); Assert.True(FeudSystem.IsRival(w, me, hanne));   // the house chosen as the rival
        w.WorldFlags.Remove(FeudSystem.ChosenRivalFlag + them.Id);
        w.Feuds.Add(new BloodFeud { Id = "feud_e", WrongedId = them.Id, OwingId = mine.Id, VictimId = "x", VictimName = "X", How = "knife", Since = w.Turn });
        Assert.True(FeudSystem.IsRival(w, me, hanne));   // blood between the houses
        Assert.False(FeudSystem.IsRival(w, me, me));
    }

}
