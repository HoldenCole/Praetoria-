using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The tutorial (docs/TUTORIAL.md): a saga begun from "Learn to play", with a coach who takes the player through the game one step
/// at a time on the real screen. A step is finished only by what the player really did (an act the command bus carried out in their name, a
/// window the client says was opened, a year reached) or, for a step that is only read, by pressing on. What it teaches is made to happen:
/// the mentor's report in the first year, a motion before the Senate in the second, raiders held a lane from the fleet for a battle the
/// house can win in the third. The place is kept with the saga, and the first years' list is never on the screen with it.</summary>
public class TutorialTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static TutorialCatalog Cat => Content.Tutorial;

    /// <summary>A tutorial saga as the client begins one (GameClient.StartTutorial): the start and seed of the content, the tutorial begun
    /// before the first year opens, and no first years' list.</summary>
    private static (World w, TurnController tc) Begin()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, Cat.Start), Cat.Seed);
        w.Mode = World.ModeContinue;
        Praetoria.Core.Galaxy.GalaxyGrowth.Grow(w, Content, "small", Cat.Shape);
        MoneySettings.Begin(w);
        TutorialSystem.Begin(w);
        var tc = new TurnController(w, Content); tc.Fleets.HandBattles = true;   // the client's default: the player's battles are fought by hand
        tc.BeginTurn();
        return (w, tc);
    }
    private static CommandContext Ctx(World w) => new(w, WorldBuilder.RngFor(w));
    private static bool Run(TurnController tc, ICommand c) => tc.Executor.TryExecute(c, Ctx(tc.World));
    private static void NextYear(TurnController tc) { tc.EndTurn(); tc.BeginTurn(); }
    private static CoachModel Coach(World w) => TutorialProjection.Build(w, Content)!;
    /// <summary>Put the coach on a step, as if the player had come to it.</summary>
    private static void At(World w, string id) => w.Tutorial!.Step = Cat.IndexOf(id);
    private static Fleet LionsFleet(World w) => w.Fleets.Values.Where(f => f.OwnerId == w.Protagonist!.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).First();

    [Fact]
    public void TheContent_IsWhole_AndTheCheckFindsNothingWrongWithIt()
    {
        Assert.False(Cat.IsEmpty);
        Assert.InRange(Cat.Steps.Count, 30, 45);
        Assert.Empty(ContentValidator.TutorialIssues(Content).Where(i => i.Severity == "error").Select(i => i.Where + ": " + i.Message));
        Assert.Equal(Cat.Steps.Count, Cat.Steps.Select(s => s.Id).Distinct().Count());
        // every part of the game the tutorial names is taught by a step of its own, and the parts come in the order the steps take them
        foreach (var (id, name) in Cat.Parts) { Assert.False(string.IsNullOrWhiteSpace(name)); Assert.Contains(Cat.Steps, s => s.Part == id); }
        Assert.Equal(5, Cat.Parts.Count);   // a year each
        // the things the brief asks it to teach are each finished by doing them, not by reading about them
        foreach (var end in new[] { "report", "seen:key", "year:2", "did:post", "did:defended", "did:law", "did:dealing", "seen:brief", "seen:character", "seen:dynasty", "did:heir", "seen:house:ledger", "did:build", "seen:senate", "did:vote", "did:whip",
                                    "seen:fleet", "seen:odds", "did:fleet", "did:buy", "seen:chronicle:house", "did:battle", "did:save" })
            Assert.Contains(Cat.Steps, s => s.Done.Split('|').Contains(end));
        Assert.NotEmpty(Cat.Summary.Aims);
        Assert.Equal("the_old_lion", Cat.Start);
    }

    [Fact]
    public void TheCheck_RefusesAStepItCannotRead()
    {
        var bad = new TutorialCatalog
        {
            Start = "the_old_lion", Mentor = Cat.Mentor, Parts = Cat.Parts, Summary = Cat.Summary,
            Steps = new[] { new TutorialStep("x", "map", "A step", "Say {nonsense}.", "Do it.", "did:dance", "", Array.Empty<string>(), "box", "") }
        };
        var db = ContentLoader.LoadFromDirectory(Root); db.Tutorial = bad;
        var errors = ContentValidator.TutorialIssues(db).Where(i => i.Severity == "error").Select(i => i.Message).ToList();
        Assert.Contains(errors, e => e.Contains("{nonsense}"));
        Assert.Contains(errors, e => e.Contains("did:dance"));
        Assert.Contains(errors, e => e.Contains("event, brief or battle"));
    }

    [Fact]
    public void ATutorialSaga_HasTheCoach_AndNeverTheFirstYearsList()
    {
        var (w, _) = Begin();
        Assert.Null(w.FirstSteps);
        Assert.Null(FirstStepsProjection.Build(w, Content));   // so the two are never on the screen at once
        var c = Coach(w);
        Assert.Equal(1, c.At); Assert.Equal(Cat.Steps.Count, c.Of); Assert.Equal("welcome", c.Id);
        Assert.Equal("Oswin Hesketh", c.MentorName);
        Assert.Contains("Proconsul", c.Say);   // the head is addressed by rank, never "my lord"
        Assert.True(c.Reading); Assert.True(c.CanGoOn);
        // a saga that is not a tutorial has no coach
        var plain = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1);
        Assert.Null(TutorialProjection.Build(plain, Content));
    }

    [Fact]
    public void TheCoach_GoesOnFromAReadStep_ButWaitsOnAStepThatAsksForSomething_UntilItIsDone()
    {
        var (w, _) = Begin();
        Assert.True(TutorialSystem.GoOn(w, Cat));   // the welcome is only read
        Assert.Equal("map", Coach(w).Id);
        Assert.False(Coach(w).CanGoOn);
        Assert.False(TutorialSystem.GoOn(w, Cat));   // a world must be picked first
        Assert.Equal("map", Coach(w).Id);
        Assert.True(TutorialSystem.Saw(w, FirstStepsSystem.MapPlace));
        Assert.True(Coach(w).Done); Assert.True(Coach(w).CanGoOn);
        Assert.True(TutorialSystem.GoOn(w, Cat));
        Assert.Equal("road", Coach(w).Id);
        Assert.Contains("map", w.Tutorial!.Finished);
        // back to read a step again, and on
        Assert.True(TutorialSystem.Back(w, Cat)); Assert.Equal("map", Coach(w).Id); Assert.True(Coach(w).Done);
        Assert.True(TutorialSystem.GoOn(w, Cat)); Assert.Equal("road", Coach(w).Id);
    }

    [Fact]
    public void Skip_LeavesAStepUndone_Minimise_FoldsTheCoach_Quit_EndsIt_AndTheSagaGoesOn()
    {
        var (w, tc) = Begin();
        At(w, "report");
        Assert.True(TutorialSystem.Skip(w, Cat));
        Assert.Equal("pools", Coach(w).Id);
        Assert.Contains("report", w.Tutorial!.Skipped); Assert.DoesNotContain("report", w.Tutorial.Finished);
        Assert.Equal(1, Coach(w).Skipped);
        TutorialSystem.Minimise(w, true); Assert.True(Coach(w).Minimised);
        TutorialSystem.Minimise(w, false); Assert.False(Coach(w).Minimised);
        TutorialSystem.Quit(w);
        Assert.Null(TutorialProjection.Build(w, Content));
        Assert.False(TutorialSystem.Running(w));
        Assert.False(TutorialSystem.Saw(w, "senate"));   // nothing is written down after it ends
        NextYear(tc); Assert.Equal(2, w.Turn);   // and the saga goes on as any other
        Assert.Null(w.FirstSteps);
    }

    [Fact]
    public void EveryStep_HasItsWordsFilledWithTheNamesOfThisSaga()
    {
        var (w, _) = Begin();
        for (int i = 0; i < Cat.Steps.Count; i++)
        {
            w.Tutorial!.Step = i; var c = Coach(w);
            foreach (var text in new[] { c.Title, c.Say, c.Do, c.Show, c.Hint }.Concat(c.Ring))
            {
                Assert.DoesNotContain("{", text);
                Assert.DoesNotContain("—", text); Assert.DoesNotContain("–", text);   // no dashes as punctuation
            }
            Assert.False(string.IsNullOrWhiteSpace(c.Say)); Assert.False(string.IsNullOrWhiteSpace(c.Do));
        }
        // the seat is the world the map opens on (the house's keep), not its most populous world
        At(w, "map"); Assert.Contains("Castellan Keep is here, at Anvil's Rest", Coach(w).Say); Assert.Contains("anvils_rest", Coach(w).Ring[0]);
        w.Tutorial!.Step = Cat.Steps.Count; var end = Coach(w);
        Assert.True(end.AtEnd); Assert.Equal(Cat.Summary.Aims.Count, end.Aims.Count);
        Assert.All(end.Aims.Append(end.EndSay).Append(end.Sign), a => Assert.DoesNotContain("{", a));
        Assert.Contains("Corvin", string.Join(" ", end.Aims));   // the heir by name
        TutorialSystem.Close(w); Assert.Null(TutorialProjection.Build(w, Content));
    }

    [Fact]
    public void TheFirstYear_BringsTheStewardsReport_AndAnsweringItFinishesTheReportStep()
    {
        var (w, tc) = Begin();
        Assert.Contains(tc.Briefing, b => b.Fired.Def.Id == "tutorial_shipwrights_bill");
        Assert.Single(tc.Briefing);   // in place of the year's report: a newcomer's first year has one report, the steward's
        At(w, "report"); Assert.False(Coach(w).Done);
        var item = tc.Briefing.Single(b => b.Fired.Def.Id == "tutorial_shipwrights_bill");
        var offered = tc.Offer(item);
        Assert.Equal(3, offered.Count(o => o.Available));   // three answers, each with its costs and gains
        long credits = w.House(w.Protagonist!.HouseId)!.Treasury.Credits;
        Assert.True(tc.Resolve(item, "pay_the_shipwrights"));
        Assert.Equal(credits - 3, w.House(w.Protagonist!.HouseId)!.Treasury.Credits);   // the chip's −300 credits is what it took (the treasury counts in hundreds)
        Assert.True(Coach(w).Done);
        // it comes once, and not in a saga that is not a tutorial
        NextYear(tc); Assert.DoesNotContain(tc.Briefing, b => b.Fired.Def.Id == "tutorial_shipwrights_bill");
        var plain = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), Cat.Seed);
        Assert.DoesNotContain(new TurnController(plain, Content).BeginTurn(), b => b.Fired.Def.Id == "tutorial_shipwrights_bill");
    }

    [Fact]
    public void ActsFinishTheirSteps_OnlyWhenThePlayerDoesThem()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!;
        At(w, "exchange"); Assert.False(Coach(w).Done);
        var other = w.Characters.Values.First(c => c.Alive && c.Id != p.Id);
        TutorialSystem.Acted(w, new BuyGoodCommand(other.Id, Resource.Materials, 1, Content.Trade));   // the household's purchase is not the player's
        Assert.False(Coach(w).Done);
        Assert.True(Run(tc, new BuyGoodCommand(p.Id, Resource.Materials, 1, Content.Trade)));
        Assert.True(Coach(w).Done);
        // a window or tab the client says was opened
        At(w, "ledger"); Assert.False(Coach(w).Done);
        TutorialSystem.Saw(w, "house"); Assert.False(Coach(w).Done);
        TutorialSystem.Saw(w, "house:ledger"); Assert.True(Coach(w).Done);
        // the heir confirmed
        At(w, "heir"); Assert.False(Coach(w).Done);
        var heir = DynastySystem.FindHeir(w, p)!;
        Assert.True(Run(tc, new AmbitionCommand(p.Id, AmbitionCommand.NameHeir, heir.Id, tc.Ambitions)));
        Assert.True(Coach(w).Done);
        // the save, which only the client sees
        At(w, "save"); Assert.False(Coach(w).Done);
        Assert.True(TutorialSystem.Did(w, TutorialSystem.Save)); Assert.True(Coach(w).Done);
        // a year reached
        At(w, "endyear"); Assert.False(Coach(w).Done);
        NextYear(tc); Assert.Equal("brief", Coach(w).Id); Assert.Contains("endyear", w.Tutorial!.Finished);   // the year turned, the coach is on
    }

    [Fact]
    public void TheSecondYear_HasTheTutorialsMotionBeforeTheSenate_ToReadVoteAndWhip()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!;
        var motion = w.Motions.Single(m => m.Id == w.Tutorial!.Motion);
        Assert.Equal("relief", motion.Kind); Assert.Equal("marrow", motion.ProposerHouseId); Assert.Equal(1, motion.ProposedTurn);
        NextYear(tc);
        Assert.True(motion.Open);   // still before the chamber, and counted as this year ends
        Assert.Contains(SenateSystem.Docket(w), m => m.Id == motion.Id && m.ProposedTurn < w.Turn);
        At(w, "senate"); Assert.Contains("House Marrow", Coach(w).Say); Assert.Contains("Relief", Coach(w).Say);
        At(w, "vote");
        Assert.Contains($"[data-motion=\"{motion.Id}\"]", string.Join(" ", Coach(w).Ring));
        Assert.True(Run(tc, new VoteCommand(p.Id, motion.Id, 1)));
        Assert.True(Coach(w).Done);
        At(w, "whip");
        var house = w.Houses.Values.Where(h => h.Id != p.HouseId && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal)
            .First(h => new LobbyCommand(p.Id, motion.Id, h.Id, 1).CanExecute(Ctx(w)));
        Assert.True(Run(tc, new LobbyCommand(p.Id, motion.Id, house.Id, 1)));
        Assert.True(Coach(w).Done);
        NextYear(tc);
        Assert.False(motion.Open);   // counted
    }

    [Fact]
    public void TheRaiders_AreHeldALaneFromTheFleet_AndTheBattleIsJoinedAndWon()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; var fleet = LionsFleet(w);
        var band = w.Fleets[TutorialSystem.RaidersId];
        Assert.Equal(Cat.RaidersAt, band.SystemId); Assert.Equal(PirateSystem.HouseId, band.OwnerId);
        Assert.Contains(Cat.RaidersAt, w.Galaxy!.Neighbors(fleet.SystemId));   // a lane away
        Assert.True(w.Intel.ContainsKey(band.Id));   // and known to the house, so the odds can be read
        Assert.Empty(w.Wars);   // no war stands: only the tutorial's own raiders are fought without one
        NextYear(tc);
        Assert.Equal(Cat.RaidersAt, w.Fleets[TutorialSystem.RaidersId].SystemId);   // held: they did not roam or melt away
        // the odds the staff gives, as the order bar reads them
        var odds = tc.Fleets.OddsAt(w, p.HouseId, new[] { fleet }, Cat.RaidersAt);
        Assert.NotNull(odds);
        At(w, "send");
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, fleet.Id, Cat.RaidersAt, Content.Fleets)));
        Assert.True(Coach(w).Done);
        NextYear(tc);
        var battle = w.Joined.Single(b => b.HandOf == p.HouseId);
        Assert.Equal(Cat.RaidersAt, battle.SystemId);
        At(w, "fight"); Assert.Equal("battle:" + battle.Id, Coach(w).Show);
        int ours = battle.Attacker.HouseId == p.HouseId ? battle.Chance : 100 - battle.Chance;
        Assert.True(ours >= 60, $"the staff gives {ours} in 100");   // a battle the house can win
        Assert.True(Run(tc, new LeaveToAdmiralCommand(p.Id, battle.Id, tc.Fleets)));
        Assert.True(Coach(w).Done);
        Assert.False(w.Fleets.ContainsKey(TutorialSystem.RaidersId));   // scattered
        Assert.True(p.Alive);
        Assert.True(w.Fleets.ContainsKey(fleet.Id));
    }

    [Fact]
    public void TheBattleStep_IsDoneWhenTheBattleIsOver_NotAtItsFirstRound()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; var fleet = LionsFleet(w);
        NextYear(tc);
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, fleet.Id, Cat.RaidersAt, Content.Fleets)));
        NextYear(tc);
        var battle = w.Joined.Single(b => b.HandOf == p.HouseId);
        At(w, "fight");
        // a round told while the battle still stands is not the battle fought: the coach stays with the player through the rounds
        TutorialSystem.Acted(w, new PlayTacticCommand(p.Id, battle.Id, "line", tc.Fleets));
        Assert.False(Coach(w).Done);
        int rounds = 0;
        while (w.Joined.Contains(battle) && rounds < 5)
        {
            Assert.False(Coach(w).Done);
            // the line is played once a battle: a battle that runs past its first round is pressed after it
            Assert.True(Run(tc, new PlayTacticCommand(p.Id, battle.Id, rounds == 0 ? "line" : "press", tc.Fleets)));
            rounds++;
        }
        Assert.DoesNotContain(battle, w.Joined);
        Assert.True(Coach(w).Done);
    }

    [Fact]
    public void TheBattle_IsWonWhateverTheSeed()
    {
        // the staff's odds are good and the band is a single hull: across seeds, the house wins every time
        foreach (ulong seed in new ulong[] { 1, 7, 42, 1717, 9001 })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, Cat.Start), seed);
            TutorialSystem.Begin(w); var tc = new TurnController(w, Content); tc.Fleets.HandBattles = true; tc.BeginTurn();
            var p = w.Protagonist!; var fleet = LionsFleet(w);
            Assert.True(Run(tc, new MoveFleetCommand(p.Id, fleet.Id, Cat.RaidersAt, Content.Fleets)));
            NextYear(tc);
            var battle = w.Joined.Single(b => b.HandOf == p.HouseId);
            Assert.True(Run(tc, new LeaveToAdmiralCommand(p.Id, battle.Id, tc.Fleets)));
            Assert.False(w.Fleets.ContainsKey(TutorialSystem.RaidersId));
            Assert.True(p.Alive);
        }
    }

    [Fact]
    public void WithoutTheTutorial_RaidersAreNotFoughtWhereNoWarStands_AsBefore()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; var fleet = LionsFleet(w);
        TutorialSystem.Quit(w);
        Assert.Null(TutorialSystem.HeldRaiders(w));
        Assert.False(TutorialSystem.Holds(w, w.Fleets[TutorialSystem.RaidersId]));
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, fleet.Id, Cat.RaidersAt, Content.Fleets)));
        NextYear(tc);
        Assert.Empty(w.Joined);   // the tutorial's exception is the tutorial's alone
    }

    [Fact]
    public void TheHead_IsSparedADeathOfAge_WhileTheTutorialRuns()
    {
        var (w, _) = Begin(); var p = w.Protagonist!;
        Assert.True(TutorialSystem.Spared(w, p));
        Assert.False(TutorialSystem.Spared(w, w.Characters.Values.First(c => c.Id != p.Id)));
        TutorialSystem.Quit(w);
        Assert.False(TutorialSystem.Spared(w, p));
    }

    [Fact]
    public void ThePlace_IsKeptInASave_BetweenYearsAndMidYear()
    {
        var (w, tc) = Begin();
        TutorialSystem.GoOn(w, Cat); TutorialSystem.Saw(w, "map"); TutorialSystem.GoOn(w, Cat);
        TutorialSystem.Skip(w, Cat); TutorialSystem.Minimise(w, true); TutorialSystem.Did(w, TutorialSystem.Save);
        var t = w.Tutorial!;
        void Same(Tutorial back)
        {
            Assert.Equal(t.Step, back.Step); Assert.Equal(t.Did.OrderBy(x => x), back.Did.OrderBy(x => x)); Assert.Equal(t.Seen.OrderBy(x => x), back.Seen.OrderBy(x => x));
            Assert.Equal(t.Finished.OrderBy(x => x), back.Finished.OrderBy(x => x)); Assert.Equal(t.Skipped.OrderBy(x => x), back.Skipped.OrderBy(x => x));
            Assert.Equal(t.Minimised, back.Minimised); Assert.Equal(t.Raiders, back.Raiders); Assert.Equal(t.Motion, back.Motion);
        }
        var mid = SaveSystem.Deserialize(tc.SaveMidYear()); Same(mid.Tutorial!);
        var tm = new TurnController(mid, Content); tm.Resume();
        Assert.Equal("treasury", TutorialProjection.Build(mid, Content)!.Id);
        var between = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Same(between.Tutorial!);
        // a plain saga's save carries none
        var plain = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1);
        Assert.Null(SaveSystem.Deserialize(SaveSystem.Serialize(plain)).Tutorial);
    }

    [Fact]
    public void Undo_TakesBackTheAct_NotThePlaceInTheTutorial()
    {
        var (w, tc) = Begin();
        var before = SaveSystem.Deserialize(tc.SaveMidYear());   // the year as it opened, as undo loads it
        TutorialSystem.GoOn(w, Cat); TutorialSystem.Saw(w, "map"); TutorialSystem.GoOn(w, Cat);
        TutorialSystem.Carry(w.Tutorial, before);
        Assert.Equal(w.Tutorial!.Step, before.Tutorial!.Step);
        Assert.Contains("map", before.Tutorial.Seen); Assert.Contains("welcome", before.Tutorial.Finished);
    }

    // ---------------- the affair: the tutorial's five years ----------------

    private static BriefingItem Report(TurnController tc, string id) => tc.Briefing.Single(b => b.Fired.Def.Id == id);
    /// <summary>To the year of the battle, the raiders beaten.</summary>
    private static (World w, TurnController tc) Beaten()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; var fleet = LionsFleet(w);
        NextYear(tc); NextYear(tc);
        Assert.True(tc.Resolve(Report(tc, "tutorial_two_haulers"), "pay_the_families"));
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, fleet.Id, Cat.RaidersAt, Content.Fleets)));
        NextYear(tc);
        var battle = w.Joined.Single(b => b.HandOf == p.HouseId);
        Assert.True(Run(tc, new LeaveToAdmiralCommand(p.Id, battle.Id, tc.Fleets)));
        return (w, tc);
    }

    [Fact]
    public void TheMapLesson_StandsByAGateOnTheGreatRoad_KeptByTheRival()
    {
        var (w, _) = Begin(); var g = w.Galaxy!;
        Assert.Contains(Cat.Gate, g.Chokepoints()); Assert.True(g.OnRoad(Cat.Gate)); Assert.True(g.OnRoad("anvils_rest"));
        Assert.Contains(Cat.Gate, g.Neighbors("anvils_rest"));
        Assert.Contains(w.Holdings.Values, h => h.SystemId == Cat.Gate && h.OwnerId == Cat.Rival);
        At(w, "road"); Assert.Contains("Cinder Gate", Coach(w).Do); Assert.False(Coach(w).Done);
        TutorialSystem.Saw(w, "key"); Assert.True(Coach(w).Done); Assert.Contains("House Oriel", Coach(w).After);
    }

    [Theory]
    [InlineData("box_before_the_senate", "The Senate asked")]
    [InlineData("box_for_a_price", "paid for her box")]
    [InlineData("box_in_the_strongroom", "out of the strongroom")]
    public void TheAffair_IsToldInItsYears_AndTheLastReportFollowsFromTheAnswerBefore(string answer, string told)
    {
        var (w, tc) = Beaten();
        // the captain's box comes with the battle won, in the same year
        Assert.True(TutorialSystem.Won(w));
        var box = Report(tc, "tutorial_captains_box");
        Assert.Equal(3, tc.Offer(box).Count(o => o.Available));
        Assert.True(tc.Resolve(box, answer));
        NextYear(tc);
        Assert.True(w.Char(Cat.Kin)!.Alive);   // spared a death of age while the tutorial runs
        var hand = Report(tc, "tutorial_the_hand");
        var text = Content.Text("tutorial_the_hand")!; int v = hand.Fired.Version;
        var words = Praetoria.Core.Events.TextRenderer.Substitute(text.BodyOf(v), new Praetoria.Core.Events.EvalContext(w, hand.Fired.Binding, new Praetoria.Core.Rng.SplitMix64Rng(1)));
        Assert.Contains(told, words); Assert.Contains("Bastien", words);
        Assert.True(tc.Resolve(hand, "hand_burned"));
        w.Tutorial!.Step = Cat.Steps.Count;
        var story = Coach(w).Story;
        Assert.Contains(story, l => l.Contains("Bastien Castellan")); Assert.Contains(story, l => l.Contains("paid the families")); Assert.All(story, l => Assert.DoesNotContain("{", l));
        // each comes once
        NextYear(tc); Assert.DoesNotContain(tc.Briefing, b => b.Fired.Def.Id.StartsWith("tutorial_"));
    }

    [Fact]
    public void TheSteward_SpeaksOfHowAThingWasDone_AndOnlyOnceItIs()
    {
        var (w, tc) = Begin();
        At(w, "report"); Assert.Equal("", Coach(w).After);
        Assert.True(tc.Resolve(Report(tc, "tutorial_shipwrights_bill"), "let_the_bill_wait"));
        Assert.Contains("It waits", Coach(w).After);
        NextYear(tc);
        At(w, "vote"); Assert.True(Run(tc, new VoteCommand(w.ProtagonistId, w.Tutorial!.Motion, -1)));
        Assert.StartsWith("Against", Coach(w).After);
        Assert.True(Run(tc, new VoteCommand(w.ProtagonistId, w.Tutorial!.Motion, 1)));   // a vote changed is spoken of as it stands
        Assert.StartsWith("For", Coach(w).After);
    }

    [Fact]
    public void ThePlayerWhoRunsAhead_IsMetWhereTheyAre()
    {
        var (w, tc) = Begin();
        At(w, "whip"); NextYear(tc); NextYear(tc);   // the motion is counted: there is nothing left to whip, and the year is turned
        Assert.Equal("counted", Coach(w).Id);
        Assert.Contains("Relief", Coach(w).Say);
        // the raiders not yet met in the year of the battle: the step stands, and says so
        NextYear(tc); At(w, "fight");
        Assert.Contains("send it, then end the year", Coach(w).Do);
        // and with no box found, the steps about it are passed over without a word
        Assert.True(TutorialSystem.Skip(w, Cat)); Assert.Equal("chronicle", Coach(w).Id);
        At(w, "houses"); Assert.True(TutorialSystem.Skip(w, Cat)); Assert.Equal("endyear4b", Coach(w).Id);   // the fourth year is ended all the same
        NextYear(tc); Assert.Equal("alerts", Coach(w).Id);
    }

    [Fact]
    public void Undo_TakesBackAnAnswer_SoTheStewardDoesNotSpeakOfIt()
    {
        var (w, tc) = Begin(); var before = SaveSystem.Deserialize(tc.SaveMidYear());
        Assert.True(tc.Resolve(Report(tc, "tutorial_shipwrights_bill"), "pay_in_materials"));
        TutorialSystem.Carry(w.Tutorial, before);
        Assert.DoesNotContain("answer:pay_in_materials", before.Tutorial!.Did);
    }

    // ---------------- the tutorial's proof (docs/TUTORIAL.md, "The proof"): nothing the steward says is untrue of what was done ----------------

    [Theory]
    [InlineData("corvin_castellan", "will be civil")]
    [InlineData("bastien_castellan", "a joke")]
    [InlineData("ysolde_castellan", "not the name the hall expected")]
    public void WhoeverIsNamedHeir_TheStewardKnowsWhoTheyAre(string heir, string says)
    {
        var (w, tc) = Begin(); NextYear(tc);
        At(w, "heir"); Assert.Contains("Corvin Castellan", Coach(w).Say);
        Assert.True(Run(tc, new AmbitionCommand(w.ProtagonistId, AmbitionCommand.NameHeir, heir, tc.Ambitions)));
        Assert.Contains(says, Coach(w).After);
        At(w, "dynasty"); Assert.Contains("Your son Corvin", Coach(w).Say); Assert.Contains("Your brother Bastien", Coach(w).Say);
    }

    [Fact]
    public void TheCount_IsToldAsThePlayerVoted()
    {
        foreach (var (stance, says) in new[] { (1, "Your seats were in that count"), (-1, "carried without us"), (0, "where you were") })
        {
            var (w, tc) = Begin(); NextYear(tc); var t = w.Tutorial!;
            if (stance != 0) Assert.True(Run(tc, new VoteCommand(w.ProtagonistId, t.Motion, stance)));
            t.Outcome = 1; At(w, "counted"); Assert.Contains(says, Coach(w).Say);
        }
    }

    [Fact]
    public void AMotionCarriedAgainstTheHouse_IsSpokenOf()
    {
        var (w, _) = Begin(); At(w, "counted");
        Assert.True(TutorialSystem.GoOn(w, Cat)); Assert.NotEqual("struck", Coach(w).Id);
        w.Tutorial!.Struck = "recall"; At(w, "counted"); Assert.True(TutorialSystem.GoOn(w, Cat));
        Assert.Equal("struck", Coach(w).Id); Assert.Contains("Recall", Coach(w).Say); Assert.Contains("two years", Coach(w).Say);
        Assert.Equal(2, CaesarSystem.RecallYears);
    }

    [Fact]
    public void TheOrdersAreGiven_OnlyWhenTheyAre()
    {
        var (w, tc) = Begin(); NextYear(tc); NextYear(tc); var fleet = LionsFleet(w);
        At(w, "endyear3"); Assert.Contains("no orders", Coach(w).Say);
        Assert.True(Run(tc, new MoveFleetCommand(w.ProtagonistId, fleet.Id, Cat.RaidersAt, Content.Fleets)));
        Assert.Contains("The orders are given", Coach(w).Say);
    }

    [Fact]
    public void AnAnswerUndone_LeavesTheReportToBeAnswered()
    {
        var (w, tc) = Begin(); var before = SaveSystem.Deserialize(tc.SaveMidYear()); At(w, "report");
        Assert.True(tc.Resolve(Report(tc, "tutorial_shipwrights_bill"), "pay_in_materials"));
        TutorialSystem.Carry(w.Tutorial, before);
        Assert.Equal("report", Coach(before).Id); Assert.False(Coach(before).Done);
    }

    [Fact]
    public void TheRaiders_FightUnderTheirOwnName_AndTheHeadIsNotTheirOwnAdmiral()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; NextYear(tc); NextYear(tc);
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, LionsFleet(w).Id, Cat.RaidersAt, Content.Fleets))); NextYear(tc);
        var battle = w.Joined.Single(b => b.HandOf == p.HouseId);
        var q = tc.Questions.Single(b => b.Question?.Kind == Questions.Battle).Question!;
        Assert.Contains("Greywater Raiders'", q.Body); Assert.DoesNotContain("Lawless", q.Body + q.Facts); Assert.Contains("Leave it to the captains", q.Answers[0].Label);
        Assert.Contains(Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression), x => x.Text.Contains("your fleet and the Greywater Raiders' are joined"));
        Assert.True(Run(tc, new LeaveToAdmiralCommand(p.Id, battle.Id, tc.Fleets)));
        var rec = w.Battles.Last(); Assert.Equal("The Greywater Raiders", rec.NameOf(w, PirateSystem.HouseId));
        Assert.Contains(w.History, h => h.Text.Contains("defeated the Greywater Raiders")); Assert.DoesNotContain(w.History, h => h.Text.Contains("Lawless"));
    }

    [Fact]
    public void ABattleLeftAYear_IsSpokenOf_AndWhatIsTickedOffIsTheBattle()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; NextYear(tc); NextYear(tc);
        Assert.Contains("The Greywater Raiders have 1 hull there", FleetSystem.Say(tc.Fleets.OddsAt(w, p.HouseId, new[] { LionsFleet(w) }, Cat.RaidersAt)!));
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, LionsFleet(w).Id, Cat.RaidersAt, Content.Fleets))); NextYear(tc);
        var fight = Cat.Steps.Single(s => s.Id == "fight");
        Assert.False(TutorialSystem.Holds(w, "waited")); Assert.Null(TutorialSystem.Line(w, fight.SayIf)); NextYear(tc);   // not a shot fired
        Assert.True(TutorialSystem.Holds(w, "waited")); Assert.Contains("the whole year", TutorialSystem.Line(w, fight.SayIf));
        var battle = w.Joined.Single(b => b.HandOf == p.HouseId); Assert.True(Run(tc, new PlayTacticCommand(p.Id, battle.Id, "withdraw", tc.Fleets)));
        Assert.True(TutorialSystem.Holds(w, "raiders !battle did:battle")); Assert.StartsWith("Fight the battle", TutorialSystem.Line(w, fight.DoIf));   // not "send the fleet", which was done
    }

    [Theory]
    [InlineData(true)]    // joined, and left two years running
    [InlineData(false)]   // the Options leave the player's battles to the captains
    public void ABattleTheCaptainsWinAsTheYearTurns_StillBringsTheBox(bool byHand)
    {
        var (w, tc) = Begin(); var p = w.Protagonist!; tc.Fleets.HandBattles = byHand; NextYear(tc); NextYear(tc);
        Assert.True(Run(tc, new MoveFleetCommand(p.Id, LionsFleet(w).Id, Cat.RaidersAt, Content.Fleets)));
        for (int i = 0; i < 4 && w.Fleets.ContainsKey(TutorialSystem.RaidersId); i++) NextYear(tc);
        Assert.False(w.Fleets.ContainsKey(TutorialSystem.RaidersId)); Assert.True(TutorialSystem.Won(w)); Assert.DoesNotContain("fought", w.Tutorial!.Did);
        Assert.Contains(tc.Briefing, b => b.Fired?.Def.Id == "tutorial_captains_box"); Assert.Equal(w.Turn, w.Tutorial.Drawn["tutorial_captains_box"]);
        var fight = Cat.Steps.Single(s => s.Id == "fight"); Assert.True(TutorialSystem.Holds(w, fight.Needs)); Assert.True(TutorialSystem.IsDone(w, fight));
        Assert.StartsWith("Won. You let the captains", TutorialSystem.Line(w, fight.After));
        NextYear(tc); Assert.True(w.Tutorial.Drawn.ContainsKey("tutorial_the_hand")); Assert.DoesNotContain(tc.Briefing, b => b.Fired?.Def.Id == "tutorial_captains_box");   // once, and the story goes on
    }

    [Fact]
    public void AHeadOfFortySixYears_IsNotTheFirstOfTheLine_AndAFourthGrandchildIsNotTheFirst()
    {
        var (w, tc) = Begin(); var p = w.Protagonist!;
        Assert.True(DynastySystem.OldLine(w)); Assert.Equal(46, DynastySystem.YearsSeated(w, p));
        for (int y = 0; y < 5; y++)
        {
            NextYear(tc);
            Assert.DoesNotContain(tc.Briefing, b => (Content.Text(b.Fired.Def.Id)?.Title ?? "").Contains("First Grandchild"));
        }
        Assert.Contains(ChronicleBook.Chapters(w, Content), c => c.Arc.Contains("fifty"));
    }
}
