using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The answer and the answers the game waits on (docs/STEAM_REVIEW.md, item 7; docs/WEB_CLIENT.md, "What came of an answer";
/// docs/EVENTS.md, "Answers the game waits on"). What came of an answer is every effect that applied, with its real figures, as the same
/// chips the choice showed; and a question the game is waiting on (a demand to step down, a suitor's offer, kin asking leave, a suit or a
/// charge awaiting a plea, and the rest) is a report of the year with its deadline, whose answers are the commands its window uses, and
/// which survives a save, a load and the undo's replay.</summary>
public class AnswersTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        house.Treasury.Credits = 400; house.Treasury.Influence = 40; w.PoolsFor(me.Id).Influence = 6;
        return (w, tc, house, me);
    }
    private static House Other(World w, House mine, int nth = 0) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id) && Economy.HeadOf(w, h) != null && !w.AtWar(mine.Id, h.Id))
            .OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();
    /// <summary>Someone grown and unwed of another house of the Reach at peace with yours.</summary>
    private static Character Free(World w, House mine) =>
        w.LivingCharacters().Where(c => c.HouseId != mine.Id && !World.Outsider(c.HouseId) && PolitySystem.InReach(w, c.HouseId) && !w.AtWar(mine.Id, c.HouseId) && c.Age >= 18 && c.Sex != "" && DynastySystem.Spouse(w, c) == null)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First();
    private static SeatDemand Demand(World w, House house)
    {
        var (planet, idx) = w.ProvincesOf(house.Id).First(x => x.h.OwnerId != house.Id);
        var d = new SeatDemand { Id = "demand_t", HoldingId = planet.Id, Province = idx, ById = planet.OwnerId, AgainstId = house.Id, ForId = planet.OwnerId, Turn = w.Turn };
        w.SeatDemands.Add(d); w.WorldFlags.Add(ProvinceSystem.DemandFlag);
        return d;
    }

    // ---------------- what came of an answer ----------------

    [Fact]
    public void WhatChanged_SaysThePoolsTheStoresLegitimacyStrainSkillsPeopleWorldsWarsAndRegard_WithTheirRealFigures()
    {
        var (w, tc, house, me) = Start();
        var other = Other(w, house); var otherHead = Economy.HeadOf(w, other)!;
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id);
        var lost = w.HoldingsOf(house.Id).First();
        w.Relationship(otherHead.Id, me.Id).Disposition = 10; house.Treasury.Coin = 0;
        var before = Changes.Take(w, Content);

        w.PoolsFor(me.Id).Influence -= 2; house.Treasury.Credits -= 3; house.Treasury.Coin += 5; house.Treasury.Materials += 4;
        house.Legitimacy -= 6; me.Stress += 5; me.Skills["oratory"] = me.Skill("oratory") + 1; me.Purse += 2;
        w.Relationship(otherHead.Id, me.Id).Disposition = 2;
        w.Wars.Add(new War { HouseA = house.Id, HouseB = other.Id, Since = w.Turn });
        kin.Alive = false;
        lost.OwnerId = other.Id; w.HoldingsChanged();
        w.Log("A line the chronicle wrote.");

        var items = Changes.Since(w, Content, before);
        StakeItem One(string kind, string? person = null) => Assert.Single(items, i => i.Kind == kind && (person == null || i.PersonId == person));
        var pool = One("pool:" + Pool.Influence); Assert.Equal(-2, pool.Amount); Assert.Equal("−2", pool.Figure); Assert.False(pool.Good);
        var credits = One("resource:credits"); Assert.Equal("−295", credits.Figure); Assert.Equal(Money.Exact(40000), credits.Before); Assert.Equal(Money.Exact(39705), credits.After);
        Assert.Equal("+4", One("resource:materials").Figure);
        Assert.Equal("+200", One("purse").Figure);
        var legit = One("legitimacy"); Assert.Equal("−6", legit.Figure); Assert.False(legit.Good);
        var strain = One("stress"); Assert.Equal("+5", strain.Figure); Assert.False(strain.Good);
        Assert.True(One("skill:oratory").Good);
        var regard = One("regard", otherHead.Id); Assert.Equal(-8, regard.Amount); Assert.Equal("10", regard.Before); Assert.Equal("2", regard.After);
        Assert.Contains(other.Name, One("war").Words);
        Assert.Equal(kin.Id, One("death").PersonId);
        Assert.Contains(lost.Name, One("world").Words);
        Assert.Equal(new[] { "A line the chronicle wrote." }, Changes.Written(w, before));
        // and nothing at all when nothing a chip shows has moved
        Assert.Empty(Changes.Since(w, Content, Changes.Take(w, Content)));
    }

    /* The review's finding: the box after an answer read only the treasury, legitimacy and strain, while the choice's chips showed more.
       Every chip a choice showed, whose figure was to move, is said again in what came of it, with the real figure. */
    [Fact]
    public void WhatCameOfAnAnswer_SaysAgainEveryChipTheChoiceShowed_WhoseFigureMoved()
    {
        int checkedChips = 0, answered = 0;
        foreach (var scenario in new[] { "the_old_lion", "the_new_man", "the_circling_heir" })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 3UL); var tc = new TurnController(w, Content, briefingBudget: 3);   // three reports a year: this reads the reports, not the pace of them
            for (int year = 0; year < 6 && !w.IsDynastyDead; year++)
            {
                tc.BeginTurn(); if (w.InAcademy) { tc.EndTurn(); continue; }
                for (int i = 0; i < tc.Briefing.Count; i++)
                {
                    var item = tc.Briefing[i]; if (item.Resolved) continue;
                    var card = CourtProjection.Build(tc, Content).Briefing.First(b => ReferenceEquals(b.Item, item));
                    var choice = card.Choices.FirstOrDefault(c => c.Available); if (choice == null) continue;
                    var before = Changes.Take(w, Content);
                    Assert.True(tc.Resolve(item, choice.Id)); answered++;
                    var came = Changes.Since(w, Content, before);
                    foreach (var chip in choice.Items.Where(c => c.Before.Length > 0 && c.After.Length > 0 && c.Before != c.After && (c.Kind.StartsWith("pool:") || c.Kind.StartsWith("resource:") || c.Kind is "legitimacy" or "stress" or "regard")))
                    {
                        Assert.Contains(came, c => c.Kind == chip.Kind && c.PersonId == chip.PersonId);
                        if (chip.Kind.StartsWith("pool:")) Assert.Equal(chip.Amount, came.First(c => c.Kind == chip.Kind).Amount);
                        checkedChips++;
                    }
                }
                tc.EndTurn();
            }
        }
        Assert.True(answered >= 30, $"answered {answered}"); Assert.True(checkedChips >= 20, $"checked {checkedChips} chips");
    }

    // ---------------- the answers the game waits on ----------------

    [Fact]
    public void ADemandToStepDown_IsAReportWithItsDeadline_AndItsAnswersAreTheCommandsOfItsWindow()
    {
        var (w, tc, house, me) = Start(); var d = Demand(w, house); var asker = w.House(d.ById)!;
        var q = Assert.Single(tc.Questions, x => x.Question!.Key == "seat:demand_t");
        Assert.Equal(Questions.Seat, q.Question!.Kind); Assert.Equal(w.Turn + Content.Holdings.Provinces.AnswerYears, q.Question.Due);
        Assert.Equal("Answer by the end of year " + (w.Turn + 1), Question.DueSays(q.Question.Due, w.Turn));
        Assert.Equal("Answer by the end of the year", Question.DueSays(w.Turn, w.Turn));
        Assert.Contains("that too is war with " + asker.Name, q.Question.Lapse);
        Assert.Equal(new[] { "step_down", "stand", ProvinceSystem.Coin, ProvinceSystem.Court, ProvinceSystem.Bench }.Where(a => a != ProvinceSystem.Court || !w.IsImperium), q.Question.Answers.Select(a => a.Id));
        Assert.IsType<AnswerSeatDemandCommand>(q.Question.Answers[0].Command); Assert.IsType<AnswerDemandOtherwiseCommand>(q.Question.Answers[2].Command);
        Assert.Contains(q.Question.Answers.First(a => a.Id == "stand").Items, i => i.Kind == "war");
        // it is not one of the deck's reports, so nothing that draws or counts the deck meets it
        Assert.DoesNotContain(tc.Briefing, b => b.Question != null);
        // the year's list shows it as a report waiting on an answer, with its deadline, and the alert for it opens it
        var m = CourtProjection.Build(tc, Content);
        var card = Assert.Single(m.Briefing, b => b.Item.Question?.Key == "seat:demand_t");
        Assert.True(card.Waiting); Assert.False(card.Resolved); Assert.Equal("Answer by the end of year " + (w.Turn + 1), card.Due);
        Assert.Equal(q.Question.Answers.Count, card.Choices.Count); Assert.Contains(card.Choices, c => c.Id == "stand" && c.Available);
        var alert = Alerts.For(w, Content, m, tc.Progression).Single(a => a.Kind == Alerts.Holdings && a.Text.Contains("asks you to give up"));
        Assert.Equal(Alerts.Report + "seat:demand_t", alert.Go);
        // answered by standing: the same command as its window's, so it is war; the report says how it was answered for the rest of the year
        Assert.True(tc.Answer(q, "stand"));
        Assert.True(w.AtWar(house.Id, asker.Id)); Assert.Empty(w.SeatDemands);
        var after = Assert.Single(tc.Questions, x => x.Question!.Key == "seat:demand_t"); Assert.Same(q, after); Assert.True(after.Resolved); Assert.Equal("stand", after.ChosenId);
        Assert.EndsWith("Stand, and fight.", CourtProjection.Build(tc, Content).Briefing.Single(b => b.Item.Question?.Key == "seat:demand_t").Answer);
        Assert.False(tc.Answer(q, "step_down"));   // once
    }

    [Fact]
    public void AQuestionAnsweredInItsOwnWindow_LeavesTheList_AndBuildingTheQuestionsChangesNothing()
    {
        var (w, tc, house, me) = Start(); var d = Demand(w, house);
        string before = SaveSystem.Serialize(w);
        Assert.NotEmpty(tc.Questions); Questions.Of(tc, Content); CourtProjection.Build(tc, Content);
        Assert.Equal(before, SaveSystem.Serialize(w));   // read only
        Assert.True(tc.Executor.TryExecute(new AnswerSeatDemandCommand(me.Id, d.Id, true, Content.Holdings), new CommandContext(w, WorldBuilder.RngFor(w))));
        Assert.DoesNotContain(tc.Questions, x => x.Question!.Key == "seat:demand_t");
    }

    [Fact]
    public void TheQuestions_SurviveASaveAndALoad_AnsweredOrNot_AndTheUndosReplayGivesTheSameYear()
    {
        var (w, tc, house, me) = Start(); var d = Demand(w, house);
        var suitor = Free(w, house);
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 16 && DynastySystem.Spouse(w, c) == null);
        w.Courtships.Add(new Courtship { Id = "court_t", SuitorId = suitor.Id, TargetId = kin.Id, Incoming = true, Since = w.Turn, Favour = 40, Consent = 50, Own = false });
        string opened = tc.SaveMidYear();
        Assert.Equal(new[] { "seat:demand_t", "suitor:court_t" }, tc.Questions.Select(q => q.Question!.Key));
        // the suitor is refused through the report; the demand still waits
        var suit = tc.QuestionOf("suitor:court_t")!; Assert.Equal(new[] { "accept", "refuse" }, suit.Question!.Answers.Select(a => a.Id));
        Assert.True(tc.Answer(suit, "refuse")); Assert.DoesNotContain(w.Courtships, c => c.Id == "court_t");
        string json = tc.SaveMidYear();
        var w2 = SaveSystem.Deserialize(json); var tc2 = new TurnController(w2, Content); tc2.Resume();
        Assert.Equal(tc.Questions.Select(q => (q.Question!.Key, q.Resolved, q.ChosenId)), tc2.Questions.Select(q => (q.Question!.Key, q.Resolved, q.ChosenId)));
        var refused = tc2.QuestionOf("suitor:court_t")!; Assert.True(refused.Resolved); Assert.Equal(suit.Question.Title, refused.Question!.Title);
        Assert.EndsWith("Refuse the suit.", CourtProjection.Build(tc2, Content).Briefing.Single(b => b.Item.Question?.Key == "suitor:court_t").Answer);   // the refusal said in full (the persona loop, round 3: "Refuse"), in the head's words and then the act
        Assert.False(tc2.QuestionOf("seat:demand_t")!.Resolved);   // still waiting, and still to be answered
        Assert.Equal(json, tc2.SaveMidYear());
        // the undo's replay: the year as it opened, the same answer given again by the question's key, is the same year
        var w3 = SaveSystem.Deserialize(opened); var tc3 = new TurnController(w3, Content); tc3.Resume();
        Assert.True(tc3.Answer(tc3.QuestionOf("suitor:court_t")!, "refuse"));
        Assert.Equal(json, tc3.SaveMidYear());
        // a year that ends clears them; what still stands is asked again in the new year
        tc.EndTurn(); tc.BeginTurn();
        Assert.DoesNotContain(tc.Questions, q => q.Question!.Key == "suitor:court_t");
    }

    [Fact]
    public void KinAskingLeave_AndASuitAndAChargeAwaitingAPlea_AreQuestionsWithTheWindowsAnswers()
    {
        var (w, tc, house, me) = Start(); w.FamilyAutonomy = 0;
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var beloved = Free(w, house); var them = w.House(beloved.HouseId)!;
        w.Courtships.Add(new Courtship { Id = "court_k", SuitorId = kin.Id, TargetId = beloved.Id, Own = true, Since = w.Turn - 2, AskingSince = w.Turn - 1, Favour = 70, Consent = 40, Wish = 100 });
        var leave = tc.QuestionOf("leave:court_k")!; Assert.NotNull(leave);
        Assert.Equal(w.Turn - 1 + CourtshipSystem.LeaveWaitYears, leave.Question!.Due);
        // the world changed (round 1, people and marriage, I-09): leave is given with the customary dowry, with none or with a rich one
        Assert.Equal(new[] { "give", "give_none", "give_rich", "wait", "forbid" }, leave.Question.Answers.Select(a => a.Id));
        Assert.True(tc.Answer(leave, "wait")); Assert.True(w.Courtships.Single(c => c.Id == "court_k").ToldToWait);

        // a suit another house has brought against yours, heard at the end of this year, and nobody yet to plead it
        w.Magistrates.Clear(); w.OfficeWork.Clear(); w.Indictments.Clear(); w.OfficeRecord.Clear();
        var judgeHouse = Other(w, house, 2); var judge = w.LivingCharacters().First(c => c.HouseId == judgeHouse.Id && c.Age >= 25);
        w.Magistrates.Add(new OfficeHolding { OfficeId = LadderSystem.Praetor, HouseId = judge.HouseId, CharacterId = judge.Id, SinceTurn = w.Turn });
        w.OfficeWork.Add(new OfficeBusiness { Id = "case_t", RungId = LadderSystem.Praetor, HolderId = judge.Id, Kind = LadderSystem.Case, Turn = w.Turn - 1, HouseA = them.Id, HouseB = house.Id,
            RightId = them.Id, Matter = "debt", Weight = LadderSystem.Arguable, Stake = 10, Held = true, PlaintiffId = them.Id });
        if (LadderSystem.Active(w, Content.Offices))
        {
            var suit = tc.QuestionOf("suit:case_t")!; Assert.NotNull(suit);
            Assert.Equal(w.Turn, suit.Question!.Due);
            Assert.Contains(suit.Question.Answers, a => a.Id.StartsWith("plead:") && a.Command is SuitCommand);
            Assert.Contains(suit.Question.Answers, a => a.Id == "settle" && a.Items.Any(i => i.Kind == "resource:credits" && i.Amount == -5));
            var plead = suit.Question.Answers.First(a => a.Id.StartsWith("plead:") && a.Refusal == null);
            Assert.True(tc.Answer(suit, plead.Id)); Assert.Equal(plead.Id["plead:".Length..], w.OfficeWork.Single(b => b.Id == "case_t").AdvocateId);
            Assert.True(tc.QuestionOf("suit:case_t")!.Resolved);

            // a charge against one of your house, with a deed on the record
            var deed = new OfficeDeed { Id = "deed_t", CharacterId = kin.Id, HouseId = house.Id, RungId = "quaestor", Turn = w.Turn - 1, What = LadderSystem.TookAccounts };
            w.OfficeRecord.Add(deed);
            w.Indictments.Add(new Indictment { Id = "charge_t", DeedId = deed.Id, AccuserId = them.Id, AccusedId = kin.Id, HouseId = house.Id, JudgeId = judge.Id, Turn = w.Turn });
            var charge = tc.QuestionOf("charge:charge_t")!; Assert.NotNull(charge);
            Assert.Equal(w.Turn + 1, charge.Question!.Due); Assert.Contains("A Charge Against", charge.Question.Title);
            Assert.Contains(charge.Question.Answers, a => a.Id == "admit" && a.Command is ChargeCommand && a.Items.Any(i => i.Kind == "legitimacy"));
            var m = CourtProjection.Build(tc, Content); var alert = Alerts.For(w, Content, m, tc.Progression).First(a => a.Kind == Alerts.Court && a.Text.Contains(kin.Name));
            Assert.Equal(Alerts.Report + "charge:charge_t", alert.Go);
        }
    }

    /* A judge's bench: the year's hearing waits on a ruling, and it is a question whose answers are the duties' own. */
    [Fact]
    public void AHearingBeforeYourBench_IsAQuestionAnsweredByTheDutysCommand()
    {
        var (w, tc, house, me) = Start("the_circling_heir");
        for (int year = 0; year < 4 && LadderSystem.DutyOf(w, me.Id, LadderSystem.Hearing, LadderSystem.Appeal) == null; year++) { tc.EndTurn(); tc.BeginTurn(); }
        var bench = LadderSystem.DutyOf(w, me.Id, LadderSystem.Hearing, LadderSystem.Appeal); Assert.NotNull(bench);
        var q = tc.QuestionOf(Questions.Bench + ":" + bench!.Id)!; Assert.NotNull(q);
        Assert.Equal(w.Turn, q.Question!.Due); Assert.Equal(LadderSystem.ChoicesOf(Content.Offices, bench), q.Question.Answers.Select(a => a.Id));   // a hearing's two choices that differ (persona playtest, round 2, D-15)
        Assert.All(q.Question.Answers, a => Assert.IsType<DutyCommand>(a.Command));
        var m = CourtProjection.Build(tc, Content);
        Assert.Equal(Alerts.Report + q.Question.Key, Alerts.For(w, Content, m, tc.Progression).First(a => a.Kind == Alerts.Duty && a.Text.Contains("bench")).Go);
        var open = q.Question.Answers.First(a => a.Refusal == null);
        Assert.True(tc.Answer(q, open.Id)); Assert.Equal(open.Id, bench.Choice); Assert.True(tc.QuestionOf(q.Question.Key)!.Resolved);
    }

    /* Every start, ten years: whatever the game waits on is a question with words a player can read, a deadline not past, every answer's
       refusal true to its command, and at least one way to answer it or to let it lie; and answering one, by its first open answer, does
       what its command does and leaves the year whole. */
    [Fact]
    public void EveryStart_AsksItsQuestionsPlainly_AndEachOpenAnswerIsACommandThatCanBeCarriedOut()
    {
        int seen = 0, answeredHere = 0; var kinds = new HashSet<string>();
        foreach (var scenario in new[] { "the_old_lion", "the_new_man", "the_fallen_house", "the_circling_heir", "the_imperial_court", "the_risen_officer" })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 5UL); var tc = new TurnController(w, Content);
            for (int year = 0; year < 10 && !w.IsDynastyDead; year++)
            {
                tc.BeginTurn();
                foreach (var key in tc.Questions.Select(x => x.Question!.Key).ToList())
                {
                    if (tc.QuestionOf(key) is not { Resolved: false } item) continue;   // as the world stands after the answers given before it this year
                    var q = item.Question!; seen++; kinds.Add(q.Kind);
                    Assert.True(q.Title.Length > 3 && q.Body.Length > 20, q.Key); Assert.True(q.Due >= w.Turn, q.Key + " is due in year " + q.Due);
                    foreach (var text in new[] { q.Title, q.Body, q.Facts, q.Lapse }.Concat(q.Answers.SelectMany(a => new[] { a.Label, a.Says, a.Refusal ?? "", a.Warn ?? "" })))
                        Assert.False(text.Contains('—') || text.Contains("(s)") || text.Contains("NaN") || text.Contains("  "), q.Key + ": " + text);
                    var ctx = new CommandContext(w, WorldBuilder.RngFor(w));
                    foreach (var a in q.Answers.Where(a => a.Command != null && a.Refusal == null)) Assert.True(a.Command!.CanExecute(ctx), q.Key + " " + a.Id + " is offered open, and its command would refuse it");
                    Assert.True(q.Answers.Count >= 2, q.Key);
                    if (q.Answers.FirstOrDefault(a => a.Refusal == null) is { } open && q.Kind != Questions.Seat)   // standing on a seat is war: not in a test that plays on
                    {
                        Assert.True(tc.Answer(item, open.Id), q.Key + " " + open.Id); answeredHere++;
                        Assert.True(item.Resolved);
                    }
                }
                tc.EndTurn();
            }
        }
        Assert.True(seen >= 20 && kinds.Count >= 4 && answeredHere >= 10, $"saw {seen} questions in sixty years of play, {answeredHere} answered ({string.Join(", ", kinds)})");
    }
}
