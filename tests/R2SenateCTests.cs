using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 2, area C (the Senate and its votes): each bug fixed and each wish built has a test here that
/// fails without it, played the way the game plays it. The item each test answers is in its name (C-01 to C-29).</summary>
public class R2SenateCTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private sealed class G
    {
        public TurnController Tc = null!; public World W = null!; public Character Me = null!; public House Mine = null!;
        public CommandContext Ctx => new(W, WorldBuilder.RngFor(W));
        public SenateSystem Senate => Tc.Senate;
        public Character HeadOf(House h) => Economy.HeadOf(W, h)!;
        public bool Do(ICommand c) => Tc.Executor.TryExecute(c, Ctx);
        public bool Told(string part) => W.News.Any(n => n.Text.Contains(part));
    }

    /// <summary>The Old Lion in year four, with an empty docket and no favour, pledge or war of the house standing.</summary>
    private static G Start(ulong seed = 7, string scenario = "the_old_lion")
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); w.Turn = 4;
        w.Motions.Clear(); w.VotePledges.Clear(); w.News.Clear();
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WealthSystem.FavourPrefix, StringComparison.Ordinal)).ToList()) w.WorldCounters.Remove(k);
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!; mine.Treasury.Credits = 200; w.PoolsFor(me.Id).Influence = 30; me.Skills["oratory"] = 5;
        w.Wars.RemoveAll(x => x.Involves(mine.Id));
        return new G { Tc = tc, W = w, Me = me, Mine = mine };
    }
    private static List<House> Others(G g) => g.W.Houses.Values.Where(h => h.Id != g.Mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(g.W, h) != null && PolitySystem.InReach(g.W, h.Id))
        .OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Motion TheyMove(G g, House h, string kind = "levy", string target = "")
    {
        var m = g.Senate.Add(g.W, h.Id, kind, target); g.Senate.Tick(g.W); Only(g, m); return m;
    }
    private static void Only(G g, params Motion[] keep) => g.W.Motions.RemoveAll(m => m.Open && !keep.Contains(m));
    private static Motion IMove(G g, string kind = "levy", string target = "")
    {
        var cmd = new ProposeMotionCommand(g.Me.Id, kind, target, g.Senate); Assert.True(g.Do(cmd), cmd.Refusal(g.Ctx));
        return g.W.Motions.Last(m => m.Open && m.ProposerHouseId == g.Mine.Id);
    }
    private static void Session(G g) { g.W.Turn++; g.Senate.Tick(g.W); }
    /// <summary>A house's own reasons on a motion (its bench's platform counted, its leader not) brought to <paramref name="to"/>.</summary>
    private static void Own(G g, Motion m, House h, int to)
    {
        int own = g.Senate.RawLean(g.W, m, h.Id) + (FactionSystem.Of(g.W, h.Id) is { } f && Content.Motions.Def(m.Kind) is { } d ? SenateSystem.PlatformLean(f, d) : 0);
        m.Lobby[h.Id] = m.Lobby.GetValueOrDefault(h.Id) + to - own;
    }
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;

    // ------------------------------------------------------------------ C-01: a declared vote survives the year

    [Fact]
    public void C01_ADeclaredVote_SurvivesClientsReportsOfficeWhipsAndTheYear_AndIsSaidOnTheCardAndTheRoll()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0], "censure", o[1].Id);
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, -1)));
        Assert.Equal("Your house: against, declared", SenateSystem.DeclaredSays(m, g.Mine.Id));
        // another house's head whips or bribes the player's house: refused, and the vote stands
        var whip = new LobbyCommand(g.HeadOf(o[2]).Id, m.Id, g.Mine.Id, 1);
        Assert.Equal("its head has declared its vote, and it stands", whip.Refusal(g.Ctx)); Assert.False(g.Do(whip));
        Assert.False(g.Do(new LobbyCommand(g.HeadOf(o[3]).Id, m.Id, g.Mine.Id, 1, bribe: true)));
        // anything else that moves it (a bargain broken, a purse, the chancellor) is put back by the next command
        m.Votes.Remove(g.Mine.Id);
        // take a client, if any house will be one
        g.Mine.Treasury.Credits = 5000; g.Mine.Wealth = Math.Max(g.Mine.Wealth, 500);
        foreach (var h in o.Skip(4)) if (g.Do(new ClientCommand(g.Me.Id, ClientCommand.Take, h.Id, g.Tc.Orders))) break;
        Assert.Equal(-1, m.Votes[g.Mine.Id]);
        // stand for an office of the ladder
        foreach (var rung in Content.Offices.Defs.Select(x => x.Id)) if (g.Do(new LadderCommand(g.Me.Id, LadderCommand.Stand, g.Me.Id, rung, Content.Offices))) break;
        // the year turns: the count is at the end of the next one, and in it the reports are answered as they come
        g.Tc.EndTurn(); g.Tc.BeginTurn();
        Assert.True(m.Open); Assert.Equal(-1, m.Votes[g.Mine.Id]);
        foreach (var item in g.Tc.Briefing.Where(i => !i.Resolved && i.Question == null).ToList())
            foreach (var c in item.Fired.Def.Choices) if (g.Tc.Resolve(item, c.Id)) break;
        foreach (var h in o.Skip(4)) if (g.Do(new ClientCommand(g.Me.Id, ClientCommand.Take, h.Id, g.Tc.Orders))) break;
        Assert.Equal(-1, m.Votes[g.Mine.Id]);
        g.Tc.EndTurn();
        Assert.True(m.Resolved); Assert.Equal(-1, m.Votes[g.Mine.Id]);
        Assert.True(m.Seats.ContainsKey(g.Mine.Id));   // the roll call has it, as declared
        Assert.Equal("Your house: against, declared", SenateSystem.DeclaredSays(m, g.Mine.Id));
    }

    [Fact]
    public void C01_ABargainBrokenByTheOtherSide_LeavesThePlayersVoteAsDeclared()
    {
        var g = Start(); var o = Others(g);
        var theirs = TheyMove(g, o[0]);
        SenateSystem.Declare(g.W, theirs, g.Mine.Id, 1);
        theirs.Votes.Remove(g.Mine.Id); SenateSystem.KeepDeclared(g.W);
        Assert.Equal(1, theirs.Votes[g.Mine.Id]);
        Assert.True(g.W.Counter(SenateSystem.DeclaredKeptKey) > 0);
    }

    // ------------------------------------------------------------------ C-02: a shorter lever, and forecasts that forecast

    [Fact]
    public void C02_AMemberFollowsItsLeader_OnlyWithinOneOfNought_ElseItVotesItsOwnReasons()
    {
        var g = Start(); var o = Others(g); var leader = o[0]; var near = o[1]; var far = o[2];
        var f = FactionSystem.Form(g.W, leader.Id, new[] { near.Id, far.Id }, g.Mine.Id);
        g.W.Relationship(g.HeadOf(near).Id, g.HeadOf(leader).Id).Disposition = 10; g.W.Relationship(g.HeadOf(far).Id, g.HeadOf(leader).Id).Disposition = 10;
        var m = TheyMove(g, o[3]);
        int ls = g.Senate.LeaderStance(g.W, m, f); if (ls == 0) { Own(g, m, leader, -3); ls = g.Senate.LeaderStance(g.W, m, f); }
        Assert.NotEqual(0, ls);
        Own(g, m, near, 1); Own(g, m, far, 3 * -ls);
        Assert.Equal(1 + ls * FactionSystem.Discipline, g.Senate.Lean(g.W, m, near.Id));   // within one of nought: it follows
        Assert.Equal(3 * -ls, g.Senate.Lean(g.W, m, far.Id));                              // reasons of its own: it votes them
        Assert.Contains("follows", g.Senate.FollowsSays(g.W, m, near.Id)); Assert.Contains("does not follow", g.Senate.FollowsSays(g.W, m, far.Id));
        // one whip on the leader no longer carries a bench that has reasons of its own
        Assert.DoesNotContain(g.Senate.Why(g.W, m, far.Id), x => x.why.Contains("follows"));
    }

    [Fact]
    public void C02_AMemberColdToItsLeader_FollowsTheLeadersStanceLess_OnTheLineItHasSet()
    {
        var g = Start(); var o = Others(g); var leader = o[0]; var warm = o[1]; var cold = o[2];
        var f = FactionSystem.Form(g.W, leader.Id, new[] { warm.Id, cold.Id }, g.Mine.Id);
        g.W.Relationship(g.HeadOf(warm).Id, g.HeadOf(leader).Id).Disposition = 10;
        g.W.Relationship(g.HeadOf(cold).Id, g.HeadOf(leader).Id).Disposition = FactionSystem.ColdAt;
        var m = TheyMove(g, o[3]); m.Lines[f.Id] = -1;
        Own(g, m, warm, 0); Own(g, m, cold, 0);
        Assert.Equal(-FactionSystem.Discipline - SenateSystem.LineHold, g.Senate.Lean(g.W, m, warm.Id));   // a line holds one harder than a lean (C-24)
        Assert.Equal(-FactionSystem.DisciplineCold - SenateSystem.LineHold, g.Senate.Lean(g.W, m, cold.Id));
    }

    [Fact]
    public void C02_ALeaderWhoLeansTheWayYouVote_MovesItsOwnSeats_NotItsBench()
    {
        var g = Start(); var o = Others(g);
        // a client of the player's that leads a bench
        var client = o[0]; client.PatronId = g.Mine.Id; var member = o[1];
        var f = FactionSystem.Form(g.W, client.Id, new[] { member.Id }, g.Mine.Id);
        var m = TheyMove(g, o[2]);
        Own(g, m, client, 0);
        int before = g.Senate.LeaderStance(g.W, m, f);
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, before >= 0 ? -1 : 1)));
        Assert.Equal(before, g.Senate.LeaderStance(g.W, m, f));   // the leader's own vote may lean your way; its bench does not
    }

    [Fact]
    public void C02_TheCount_IsTheForecastOfTheMomentItIsTaken_WhoeverDeclaresFirst()
    {
        int checkedCounts = 0;
        foreach (ulong seed in new ulong[] { 3, 7, 11 })
        {
            var g = Start(seed); var o = Others(g);
            // the player leads a bench and leaves the house undeclared: its members are counted as they leaned in the forecast
            var f = FactionSystem.Form(g.W, g.Mine.Id, o.Take(3).Select(h => h.Id), g.Mine.Id);
            var m = TheyMove(g, o[4]);
            g.W.Turn++; g.Senate.OpenYear(g.W);
            Assert.Equal(g.W.Turn, m.OpenTurn);
            var (ff, fa) = g.Senate.Tally(g.W, m); Assert.Equal((ff, fa), (m.OpenFor, m.OpenAgainst));
            g.Senate.Tick(g.W);
            if (m.Vetoed || m.Chair != 0 || m.HeldOver || !m.Resolved) continue;
            Assert.Equal((ff, fa), (m.ForWeight, m.AgainstWeight)); checkedCounts++;
            Assert.Equal(1, g.W.Counter(SenateSystem.CountsForecastKey)); Assert.Equal(1, g.W.Counter(SenateSystem.CountsNearKey));
        }
        Assert.True(checkedCounts > 0);
    }

    [Fact]
    public void C02_ACountFarFromTheYearsForecast_NamesWhoMovedAndWhy()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]);
        g.W.Turn++; g.Senate.OpenYear(g.W);
        // the heaviest house not declared is turned after the year opened, by your whip
        var heavy = o.Where(h => h.Id != o[0].Id && !m.Votes.ContainsKey(h.Id)).OrderByDescending(h => g.Senate.Weight(g.W, h.Id)).First();
        int was = g.Senate.Stance(g.W, m, heavy.Id); int to = was > 0 ? -1 : 1;
        m.Lobby[heavy.Id] = to * 40; m.Lobbied.Add(g.Mine.Id + "→" + heavy.Id);
        // and, so that the count lands far from the forecast, three more of the heaviest as well
        foreach (var h in o.Where(h => h.Id != o[0].Id && h.Id != heavy.Id && !m.Votes.ContainsKey(h.Id)).OrderByDescending(h => g.Senate.Weight(g.W, h.Id)).Take(3)) m.Lobby[h.Id] = to * 40;
        g.Senate.Tick(g.W);
        Assert.True(m.Resolved);
        int off = Math.Max(Math.Abs(m.ForWeight - m.OpenFor), Math.Abs(m.AgainstWeight - m.OpenAgainst));
        Assert.True(off > SenateSystem.MovedFar, $"off {off}");
        Assert.Contains($"as the year opened it stood at {m.OpenFor} to {m.OpenAgainst}", m.Swing);
        Assert.Contains(heavy.Name, m.Swing); Assert.Contains("your whip turned it", m.Swing);
    }

    [Fact]
    public void C02_TheCard_SaysWhoIsWithinOneOfTurning_AndTheirSeats()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]);
        var a = o[1]; var b = o[2];
        foreach (var h in o.Skip(1)) if (!m.Votes.ContainsKey(h.Id)) m.Lobby[h.Id] = (g.Senate.Lean(g.W, m, h.Id) >= 0 ? 10 : -10);   // the rest have their minds made up
        m.Lobby[a.Id] = m.Lobby.GetValueOrDefault(a.Id) + 1 - g.Senate.Lean(g.W, m, a.Id); m.Lobby[b.Id] = m.Lobby.GetValueOrDefault(b.Id) - g.Senate.Lean(g.W, m, b.Id);
        var said = g.Senate.WaverersSays(g.W, m);
        Assert.StartsWith("Within one of turning: ", said);
        Assert.Contains(a.Name, said); Assert.Contains(b.Name, said);
        int seats = g.Senate.Waverers(g.W, m).Sum(x => x.seats);
        Assert.Contains($"({Counted.Seats(seats)})", said);
    }

    // ------------------------------------------------------------------ C-13: a motion whose subject is gone

    [Fact]
    public void C13_APeaceOnAWarAlreadyOver_IsWithdrawn_TheInfluenceGivenBack_NoFavourSpent()
    {
        var g = Start(); var o = Others(g); var enemy = o[0];
        g.W.Wars.Add(new War { HouseA = g.Mine.Id, HouseB = enemy.Id, Since = g.W.Turn });
        var peace = Content.Motions.Def("peace")!;
        int before = g.W.PoolsFor(g.Me.Id).Influence;
        var m = IMove(g, peace.Id, g.Mine.Id);
        int paid = before - g.W.PoolsFor(g.Me.Id).Influence; Assert.True(paid > 0); Assert.Equal(paid, m.Paid);
        // a house owes the player a favour: kept for the next motion, since nothing is counted
        var debtor = o[1]; g.W.WorldCounters[WealthSystem.FavourKey(debtor.Id, g.Mine.Id)] = 1;
        g.W.Wars.RemoveAll(x => x.Involves(g.Mine.Id));   // a white peace
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, 1)));   // any command: the motion is withdrawn at once
        Assert.True(m.Resolved); Assert.False(m.Passed); Assert.Equal("the war it named is over", m.Withdrawn);
        Assert.Equal(before, g.W.PoolsFor(g.Me.Id).Influence);
        Assert.True(WealthSystem.FavourOwed(g.W, debtor.Id, g.Mine.Id));
        Assert.True(g.Told("is withdrawn: the war it named is over"));
    }

    // ------------------------------------------------------------------ C-09: alerts to motions that cannot be moved

    [Fact]
    public void C09_EveryAlertToTheMotionsTab_HasAMotionThatCanBeMovedNow_ElseItSaysWhyAndWhen()
    {
        var g = Start(); var o = Others(g);
        g.W.WorldFlags.RemoveWhere(f => f == CaesarSystem.GreatNameFlag); g.W.CivilWar = null;
        // an office of the Reach stands vacant, and you have what it asks; the house's general has the laurels
        var office = Content.Offices.Defs.Where(d => !d.Elected && d.Requires.Length == 0).OrderBy(d => d.MinRank).First();
        if (office.Track.Length > 0) g.Me.CareerTrack = office.Track;
        g.Me.CareerRank = Math.Max(g.Me.CareerRank, office.MinRank);
        g.W.Offices.RemoveAll(h => h.OfficeId == office.Id);
        g.W.WorldFlags.Add("office_vacant:" + office.Id); g.W.WorldFlags.Add(CaesarSystem.LaurelsFlag);
        // the alert reads the general's victories as they stand, not the flag of the year's end (round 4, area G, I40)
        var general = CaesarSystem.GeneralOf(g.W, g.Mine)!; g.W.WorldCounters[CaesarSystem.LaurelKey(general.Id)] = CaesarSystem.TriumphLaurels;
        Assert.NotNull(OfficeSystem.Candidate(g.W, office, g.Mine.Id));

        void EveryOneMovable(CourtModel model)
        {
            foreach (var a in Alerts.For(g.W, Content, model, g.Tc.Progression).Where(a => a.Go == "senate:move"))
            {
                Assert.True(model.Senate is { MayPropose: true, Embargoed: false, MoveBarred: null }, a.Text);
                if (a.Text.Contains("triumph")) Assert.True(Alerts.TriumphMovable(model), a.Text);
                if (a.Text.Contains("stands vacant")) Assert.Null(new ProposeMotionCommand(g.Me.Id, "commission", g.Mine.Id, g.Senate, office.Id).Refusal(g.Ctx));
            }
        }
        var model = CourtProjection.Build(g.Tc, Content);
        EveryOneMovable(model);
        var vacant = Alerts.For(g.W, Content, model, g.Tc.Progression).Single(a => a.Text.Contains("stands vacant"));
        Assert.Equal("senate:move", vacant.Go);
        // your own house is in the Commission's list, and in Recognition's (PDX: "46 houses and not mine")
        Assert.Contains(model.Senate!.Proposals.Single(p => p.KindId == "commission").Targets, t => t.Id == g.Mine.Id);
        Assert.Contains(model.Senate!.Proposals.Single(p => p.KindId == "recognition").Targets, t => t.Id == g.Mine.Id);

        // the docket full: no alert sends you to a motion you cannot move; the triumph says when
        g.Senate.Add(g.W, o[0].Id, "levy", ""); g.Senate.Add(g.W, o[1].Id, "levy", "");
        model = CourtProjection.Build(g.Tc, Content);
        EveryOneMovable(model);
        var alerts = Alerts.For(g.W, Content, model, g.Tc.Progression);
        Assert.DoesNotContain(alerts, a => a.Go == "senate:move");
        Assert.DoesNotContain(alerts, a => a.Text.Contains("stands vacant"));
        Assert.Contains(alerts, a => a.Text.Contains("A triumph is yours to ask for when a place opens on the docket"));
    }

    // ------------------------------------------------------------------ C-10: the nudge to rise says the forecast

    [Fact]
    public void C10_TheNudgeToPetition_SaysTheForecast_AndIsQuietWhenItWouldFailByMoreThanAThird()
    {
        var g = Start(); var prog = g.Tc.Progression; var next = prog.NextTitle(g.W, g.Mine.Id)!;
        var road = new PathOption("petition", "Petition the Senate", "", true);
        // a road the Senate does not vote is said as it was
        Assert.StartsWith("You could rise to", Alerts.RiseSays(g.W, g.Mine, prog, next.NameIn(g.W.Era), new PathOption("seize", "Seize it by force", "", true)));
        // the next rung the Senate votes: Legate or above (move the house up to it where it starts below)
        while (!prog.Voted(next)) { g.Mine.Title = next.Id; next = prog.NextTitle(g.W, g.Mine.Id)!; }
        // every head of the chamber warm to you: the nudge says the petition's count
        foreach (var h in Others(g)) g.W.Relationship(g.HeadOf(h).Id, g.Me.Id).Disposition = 100;
        var (yes, no) = g.Senate.Forecast(g.W, g.Mine.Id, ProgressionSystem.PetitionKind, g.Mine.Id, titleId: next.Id);
        string? says = Alerts.RiseSays(g.W, g.Mine, prog, next.NameIn(g.W.Era), road);
        Assert.NotNull(says);
        Assert.Contains($"{yes} to {no}", says);
        Assert.Contains("as the houses lean today it would", says);
        // every head cold: it would fail by more than a third of the chamber, and the nudge is not given
        foreach (var h in Others(g)) g.W.Relationship(g.HeadOf(h).Id, g.Me.Id).Disposition = -100;
        (yes, no) = g.Senate.Forecast(g.W, g.Mine.Id, ProgressionSystem.PetitionKind, g.Mine.Id, titleId: next.Id);
        Assert.True((no - yes) * 3 > g.Senate.ChamberSeats(g.W), $"{yes} to {no} of {g.Senate.ChamberSeats(g.W)}");
        Assert.Null(Alerts.RiseSays(g.W, g.Mine, prog, next.NameIn(g.W.Era), road));
        Assert.Null(g.Senate.PetitionOdds(g.W, g.Mine.Id, next.Id));
    }

    // ------------------------------------------------------------------ C-04, C-05, C-14: one figure said one way

    [Fact]
    public void C05_TheGreatWar_IsSaidOnTheStageClock_AsTheOfficeCardShowsIt()
    {
        var g = Start(); var gc = g.Tc.GreatCrisis; Assert.False(gc.IsEmpty);
        g.W.WorldCounters[GreatCrisisSystem.ClockCounter] = 24; g.W.WorldCounters[GreatCrisisSystem.StageCounter] = -1;
        var (clock, at, stage) = gc.StageClock(g.W);
        var card = CourtProjection.Build(g.Tc, Content).GreatCrisis!;
        Assert.Equal(card.Clock, clock); Assert.Equal(card.NextAt, at);   // the Senate's header and the Office card read the same pair
        Assert.Equal($"24 of {at}, where {stage} begin", gc.ClockSays(g.W));
        Assert.DoesNotContain("of 100", gc.NearnessSays(g.W));
    }

    [Fact]
    public void C14_ABench_IsDividedOnlyWhenBothSidesAreAboveNought()
    {
        Assert.Equal("the Sword: 6 for, 30 standing aside", CourtProjection.BenchSays("the Sword", 6, 0, 36));
        Assert.Equal("the Sword: 6 against, 30 standing aside", CourtProjection.BenchSays("the Sword", 0, 6, 36));
        Assert.Equal("the Sword divided, 10 for and 8 against of 36", CourtProjection.BenchSays("the Sword", 10, 8, 36));
        Assert.Equal("the Sword for, 30 of 36 seats", CourtProjection.BenchSays("the Sword", 30, 0, 36));
        Assert.Equal("the Sword abstain, 36 seats", CourtProjection.BenchSays("the Sword", 0, 0, 36));
    }

    // ------------------------------------------------------------------ C-11: a province asked back on true grounds

    [Fact]
    public void C11_AHouseWhoseOnlyHullsAreALevyGoingHome_IsNotYourMatch_AndAsksNothingBack()
    {
        var g = Start(); var w = g.W; w.Wars.Clear(); foreach (var n in w.Nations) n.AtWar = false; var cat = Content.Holdings;
        var (far, idx) = w.ProvincesOf(g.Mine.Id).First(x => x.h.OwnerId != g.Mine.PatronId); var over = w.House(far.OwnerId)!;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == over.Id || f.OwnerId == g.Mine.Id).ToList()) w.Fleets.Remove(f.Id);
        // your one hull; its levy of twelve, raised for a war now over, goes home at this year's end
        w.Fleets["mine_1"] = new Fleet { Id = "mine_1", OwnerId = g.Mine.Id, Name = "Test", SystemId = far.SystemId, Strength = 1 };
        var levyWorld = w.HoldingsOf(over.Id).First(h => h.IsPlanet && h.Provinces.Count > 1);
        string levyId = ProvinceSystem.LevyPrefix + ProvinceSystem.Target(levyWorld.Id, 1);
        w.Fleets[levyId] = new Fleet { Id = levyId, OwnerId = over.Id, Name = "Levy", SystemId = levyWorld.SystemId, Strength = 12 };
        Assert.Equal(12, FleetSystem.StrengthOf(w, over.Id));
        Assert.Equal(0, ProvinceSystem.Arms(w, cat, over.Id)); Assert.Equal(1, ProvinceSystem.Arms(w, cat, g.Mine.Id));
        // defied as often as it bears: it is not your match, so it does not ask
        w.WorldCounters[ProvinceSystem.DefiedKey(over.Id, g.Mine.Id)] = cat.Provinces.Defiances; w.SeatDemands.Clear();
        ProvinceSystem.Tick(w, cat);
        Assert.DoesNotContain(w.SeatDemands, d => d.ById == over.Id && d.AgainstId == g.Mine.Id);
        Assert.False(w.Fleets.ContainsKey(levyId));   // and the levy went home
        // the rule, as the chamber says it, names the other road too
        Assert.Contains("may also ask for a province for itself with no cause", ProvinceSystem.BackRule(0, 2));
    }

    // ------------------------------------------------------------------ C-17, C-19: houses keep account

    [Fact]
    public void C17_AHouseRemembersWhoVotedDownItsPetitionForARank_AndTheCensuredWhoVotedForIt()
    {
        var g = Start(); var o = Others(g); var asker = o[0]; var head = g.HeadOf(asker);
        g.Mine.PatronId = ""; if (FactionSystem.Of(g.W, g.Mine.Id) is { } bench) bench.Members.Remove(g.Mine.Id);
        var next = g.Tc.Progression.NextTitle(g.W, asker.Id) ?? Content.Titles.ById(asker.Title)!;
        var m = g.Senate.Add(g.W, asker.Id, ProgressionSystem.PetitionKind, asker.Id, titleId: next.Id); Only(g, m);
        Assert.Contains("will remember who voted it down", Assert.Single(VoteStakes.Of(g.W, g.Senate, m, Content.Holdings), s => s.Kind == "mover").Why);
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, -1)));
        foreach (var h in o) m.Lobby[h.Id] = -50;   // it falls
        int before = Regard(g.W, head, g.Me);
        Session(g); Session(g);
        Assert.True(m.Resolved); Assert.False(m.Passed);
        Assert.Equal(before - SenateSystem.PetitionKilledRegard, Regard(g.W, head, g.Me));
        Assert.Contains(RegardBook.Notes(g.W, head.Id, g.Me.Id), n => (n.Deeds ?? new List<RegardDeed>()).Any(d => d.Text.Contains("Voted down our petition for the rank of")));

        // the house a censure names keeps account of a vote for it, carried or not
        var target = o[1]; var th = g.HeadOf(target); int was = Regard(g.W, th, g.Me);
        var c = g.Senate.Add(g.W, o[2].Id, "censure", target.Id); Only(g, c);
        Assert.True(g.Do(new VoteCommand(g.Me.Id, c.Id, 1)));
        Session(g); Session(g);
        Assert.True(c.Resolved);
        Assert.Equal(was - SenateSystem.CensureVotedRegard, Regard(g.W, th, g.Me));
    }

    [Fact]
    public void C19_AClient_MindsHowItsPatronVotesOnItsOwnMotion_AndTheBlockIsNeverEmpty()
    {
        var g = Start(); var o = Others(g); var client = o[0]; client.PatronId = g.Mine.Id; var ch = g.HeadOf(client);
        var m = g.Senate.Add(g.W, client.Id, "levy", ""); Only(g, m);
        var stake = Assert.Single(VoteStakes.Of(g.W, g.Senate, m, Content.Holdings), s => s.HouseId == client.Id);
        Assert.Equal("client", stake.Kind); Assert.True(stake.Counts);
        Assert.Equal(SenateSystem.ClientBackedRegard, stake.IfFor); Assert.Equal(-SenateSystem.ClientFailedRegard, stake.IfAgainst);
        Assert.Contains($"If you vote against it: −{SenateSystem.ClientFailedRegard} with its head", stake.Says);
        int before = Regard(g.W, ch, g.Me);
        Assert.True(g.Do(new VoteCommand(g.Me.Id, m.Id, -1)));
        Session(g); Session(g); Assert.True(m.Resolved);
        Assert.Equal(before - SenateSystem.ClientFailedRegard, Regard(g.W, ch, g.Me));
    }

    // ------------------------------------------------------------------ C-18: a censure weighs

    [Fact]
    public void C18_ACensureCarried_BarsMotionsAndTheConsulship_WeakensTheHeadsOratory_AndIsSaidInItsCarriesLine()
    {
        var g = Start(); var o = Others(g); var target = o[0]; var th = g.HeadOf(target); th.Skills["oratory"] = 6;
        Assert.Contains("moves no motion and may not stand for consul", CourtProjection.MotionDoes(Content.Motions.Def("censure")!));
        // a house whose member was lately removed for taking money is the easier to censure
        g.W.WorldCounters[LadderSystem.ScandalKey(target.Id)] = g.W.Turn - 1;
        var c = g.Senate.Add(g.W, o[1].Id, "censure", target.Id); Only(g, c);
        Assert.Contains(g.Senate.Why(g.W, c, o[2].Id), x => x.why == $"its member was removed for taking money in year {g.W.Turn - 1}" && x.by == 1);
        foreach (var h in o) c.Lobby[h.Id] = h.Id == target.Id ? 0 : 50;
        Session(g); Session(g);
        Assert.True(c.Passed);
        Assert.True(SenateSystem.Censured(g.W, target.Id));
        Assert.Equal(6 - SenateSystem.CensureOratory, SenateSystem.Oratory(g.W, th));
        Assert.False(ElectionSystem.Eligible(g.W, Content.Offices, target.Id));
        Assert.Contains("under the Senate's censure until year", ProposeMotionCommand.Barred(g.W, target, g.Senate) ?? "");
        // its bench keeps its distance from what it asks
        if (FactionSystem.Of(g.W, target.Id) is { } bench && bench.Members.FirstOrDefault(x => x != target.Id) is { } mate)
        {
            var rec = new Motion { Id = "rec_c18", Kind = "recognition", ProposerHouseId = o[1].Id, TargetId = target.Id, ProposedTurn = g.W.Turn };
            Assert.Contains(g.Senate.Why(g.W, rec, mate), x => x.by == -1 && x.why.Contains("under the Senate's censure"));
        }
        // it lifts after its years
        g.W.Turn += SenateSystem.CensureYears; Assert.False(SenateSystem.Censured(g.W, target.Id));
    }

    // ------------------------------------------------------------------ C-21: the price of standing aside

    [Fact]
    public void C21_EachVoteButton_SaysWhatItCostsWithEachHouseThatMinds()
    {
        var stakes = new[]
        {
            new VoteStake("pledge", "harker", "House Harker", "#fff", "to which you gave your word", 1, 5, -15, -5),
            new VoteStake("patron", "aurelian", "House Aurelian", "#fff", "your patron", 1, 5, -15, 0),
        };
        Assert.Equal("\nStand aside: House Harker −5", VoteStakes.PriceSays(stakes, 0));
        Assert.Equal("\nVote against it: House Harker −15, House Aurelian −15", VoteStakes.PriceSays(stakes, -1));
        Assert.Equal("\nNobody minds if you stand aside", VoteStakes.PriceSays(stakes.Skip(1), 0));
    }

    // ------------------------------------------------------------------ C-24: the tools of a bench's leader

    /// <summary>The player's house leads a bench of five, the others added from houses that lead none.</summary>
    private static Faction Lead(G g)
    {
        var mates = Others(g).Where(h => !g.W.Factions.Any(f => f.LeaderHouseId == h.Id)).Take(4).Select(h => h.Id).ToList();
        return FactionSystem.Form(g.W, g.Mine.Id, mates, g.Mine.Id);
    }

    [Fact]
    public void C24_TheLeaderSetsTheLine_ThoseWithinTwoVoteIt_TheRestAreNamedWithWhy_AndAHouseThatBreaksItTwiceMayBeExpelled()
    {
        var g = Start(); var bench = Lead(g); var mates = bench.Members.Where(id => id != g.Mine.Id).Select(id => g.W.House(id)!).ToList();
        foreach (var h in mates) g.W.Relationship(g.HeadOf(h).Id, g.Me.Id).Disposition = 10;
        var mover = Others(g).First(h => !bench.Members.Contains(h.Id) && g.Senate.MayPropose(g.W, h.Id));
        var follower = mates[0]; var rebel = mates[1];
        Motion Moved()
        {
            var m = TheyMove(g, mover);
            Own(g, m, follower, -2); Own(g, m, rebel, -6); foreach (var x in mates.Skip(2)) Own(g, m, x, 0);
            return m;
        }
        var m1 = Moved();
        Assert.Equal("only a bench's leader sets its line", new SetLineCommand(g.HeadOf(rebel).Id, m1.Id, 1, g.Senate).Refusal(g.Ctx));
        var line = new SetLineCommand(g.Me.Id, m1.Id, 1, g.Senate); Assert.Null(line.Refusal(g.Ctx));
        string says = g.Senate.LineSays(g.W, m1, bench, 1);
        Assert.Contains($"{rebel.Name} will not follow: ", says); Assert.DoesNotContain(follower.Name, says);
        int inf = g.W.PoolsFor(g.Me.Id).Influence;
        Assert.True(g.Do(line));
        Assert.Equal(inf - SenateSystem.LineInfluence, g.W.PoolsFor(g.Me.Id).Influence);
        Assert.Equal(1, m1.Lines[bench.Id]);
        Assert.True(g.Senate.Lean(g.W, m1, follower.Id) > 0);   // two the other way of itself: it votes the line
        Assert.True(g.Senate.Lean(g.W, m1, rebel.Id) < 0);      // six: its own reasons
        Assert.Equal("the line is set for it already", line.Refusal(g.Ctx));
        Assert.True(g.Told($"{rebel.Name} will not follow"));
        // the count marks the house that broke the line, once; it may not be expelled yet
        Session(g); Session(g); Assert.True(m1.Resolved);
        Assert.Equal(m1.ResolvedTurn, g.W.Counter(SenateSystem.LineBrokeLastKey(rebel.Id))); Assert.Equal(0, g.W.Counter(SenateSystem.LineBrokeLastKey(follower.Id)));
        var expel = new ExpelFromBenchCommand(g.Me.Id, rebel.Id);
        if (!bench.Members.Contains(rebel.Id)) bench.Members.Add(rebel.Id);   // (a house that defies its bench may leave it of itself at a count: kept here to be expelled)
        Assert.Equal($"only a house that has voted against the bench's line twice in {Counted.Years(SenateSystem.ExpelWithinYears)} may be expelled", expel.Refusal(g.Ctx));
        // a second time, and it may
        if (!bench.Members.Contains(rebel.Id)) bench.Members.Add(rebel.Id);   // (a house that defies its bench may leave it of itself at a count: kept here to be expelled)
        var m2 = Moved(); Assert.True(g.Do(new SetLineCommand(g.Me.Id, m2.Id, 1, g.Senate)));
        Session(g); Session(g); Assert.True(m2.Resolved);
        if (!bench.Members.Contains(rebel.Id)) bench.Members.Add(rebel.Id);
        Assert.True(SenateSystem.BrokeTwice(g.W, rebel.Id));
        Assert.Null(expel.Refusal(g.Ctx));
        Assert.Contains($"Its head thinks {SenateSystem.ExpelledRegard} the worse of you", g.Senate.ExpelSays(g.W, bench, rebel));
        int rebelWas = Regard(g.W, g.HeadOf(rebel), g.Me), followerWas = Regard(g.W, g.HeadOf(follower), g.Me);
        Assert.True(g.Do(expel));
        Assert.DoesNotContain(rebel.Id, bench.Members);
        Assert.Equal(rebelWas - SenateSystem.ExpelledRegard, Regard(g.W, g.HeadOf(rebel), g.Me));
        Assert.Equal(followerWas + SenateSystem.ExpelSeenRegard, Regard(g.W, g.HeadOf(follower), g.Me));   // it kept the line, and sees the one that did not go
    }

    [Fact]
    public void C24_TheLeaderNamesTheBenchsNominee_ThePassedOverThinkTheWorse_AndTheElectionPutsItForward()
    {
        var g = Start(); var bench = Lead(g);
        int Weight(string id) => g.Senate.Weight(g.W, id);
        var may = bench.Members.Where(id => id != g.Mine.Id && ElectionSystem.Eligible(g.W, Content.Offices, id)).OrderByDescending(Weight).ThenBy(id => id, StringComparer.Ordinal).ToList();
        Assert.True(may.Count >= 2, "two of the bench may stand");
        var heavy = g.W.House(may[0])!; var light = g.W.House(may[^1])!;
        if (Weight(heavy.Id) == Weight(light.Id)) heavy.SphereInfluence["senate"] = heavy.SphereInfluence.GetValueOrDefault("senate") + 3;
        Assert.Equal("your own house stands by your own word, on the Offices tab", new NameNomineeCommand(g.Me.Id, g.Mine.Id, g.Senate).Refusal(g.Ctx));
        var name = new NameNomineeCommand(g.Me.Id, light.Id, g.Senate); Assert.Null(name.Refusal(g.Ctx));
        Assert.Contains(heavy.Name, g.Senate.NomineeSays(g.W, bench, light)); Assert.Contains($"each head thinks {SenateSystem.PassedOverRegard} the worse of you", g.Senate.NomineeSays(g.W, bench, light));
        Assert.DoesNotContain((light.Id, (string?)bench.Id), ElectionSystem.Nominees(g.W, Content.Offices, Weight));   // the weightiest goes forward, unnamed
        int was = Regard(g.W, g.HeadOf(heavy), g.Me);
        Assert.True(g.Do(name));
        Assert.Equal(light.Id, SenateSystem.NamedNominee(g.W, bench));
        Assert.Equal(was - SenateSystem.PassedOverRegard, Regard(g.W, g.HeadOf(heavy), g.Me));
        Assert.Contains((light.Id, (string?)bench.Id), ElectionSystem.Nominees(g.W, Content.Offices, Weight));
        Assert.Equal("it is the bench's nominee already", name.Refusal(g.Ctx));
    }

    // ------------------------------------------------------------------ C-26: a committee's chair orders its business

    [Fact]
    public void C26_TheChairOfACommittee_HoldsAMotionInItsFieldOver_OrBringsItOnFirst_OnceAYear()
    {
        var g = Start(); var o = Others(g);
        g.Mine.Committee = LadderSystem.Purse; g.W.WorldCounters[LadderSystem.StandingKey(g.Mine.Id)] = LadderSystem.StandingMax;
        Assert.Equal(g.Mine.Id, LadderSystem.ChairOf(g.W, LadderSystem.Purse)?.Id);
        var other = g.Senate.Add(g.W, o[1].Id, "censure", o[2].Id); var levy = g.Senate.Add(g.W, o[0].Id, "levy", ""); Only(g, levy, other);
        g.W.Turn++;   // both are counted at the end of this year: the censure, moved first, would be counted first
        Assert.Equal(LadderSystem.Purse, g.Senate.ChairsFor(g.W, g.Mine.Id, levy)); Assert.Null(g.Senate.ChairsFor(g.W, g.Mine.Id, other));
        Assert.Equal("only the chair of the committee whose field it is in", new CommitteeChairCommand(g.Me.Id, other.Id, SenateSystem.CommitteeHold, g.Senate).Refusal(g.Ctx));
        Assert.Contains("counted first", SenateSystem.CommitteeSays(LadderSystem.Purse, SenateSystem.CommitteeFirst));
        // bring it on first: it is counted before the other
        var first = new CommitteeChairCommand(g.Me.Id, levy.Id, SenateSystem.CommitteeFirst, g.Senate); Assert.Null(first.Refusal(g.Ctx));
        int inf = g.W.PoolsFor(g.Me.Id).Influence; Assert.True(g.Do(first));
        Assert.True(levy.First); Assert.Equal(inf - SenateSystem.CommitteeInfluence, g.W.PoolsFor(g.Me.Id).Influence);
        Assert.Equal("the chair has ordered its committee's business once this year", new CommitteeChairCommand(g.Me.Id, levy.Id, SenateSystem.CommitteeHold, g.Senate).Refusal(g.Ctx));
        Assert.True(g.Told("As chair, you bring"));
        foreach (var h in o) { levy.Lobby[h.Id] = 50; other.Lobby[h.Id] = h.Id == o[2].Id ? 0 : 50; }
        int from = g.W.History.Count; g.Senate.Tick(g.W);
        Assert.True(levy.Resolved && other.Resolved);
        var carried = g.W.History.Skip(from).Where(e => e.Text.StartsWith("The Senate carries it", StringComparison.Ordinal)).Select(e => e.Text).ToList();
        int li = carried.FindIndex(t => t.Contains(o[0].Name)), ci = carried.FindIndex(t => t.Contains(o[2].Name));
        Assert.True(li >= 0 && ci >= 0 && li < ci, string.Join(" | ", carried));
        // the next year, hold one over: it is not counted, and its mover minds
        var again = g.Senate.Add(g.W, o[3].Id, "levy", ""); Only(g, again);
        g.W.Turn++;
        int moverWas = Regard(g.W, g.HeadOf(o[3]), g.Me);
        var hold = new CommitteeChairCommand(g.Me.Id, again.Id, SenateSystem.CommitteeHold, g.Senate); Assert.Null(hold.Refusal(g.Ctx));
        Assert.True(g.Do(hold));
        Assert.True(again.HeldOver); Assert.Equal(g.W.Turn, again.ProposedTurn);
        Assert.Equal(moverWas + LadderSystem.HeldRegard, Regard(g.W, g.HeadOf(o[3]), g.Me));
        g.Senate.Tick(g.W); Assert.True(again.Open);   // not counted this year
        g.W.Turn++;
        Assert.Equal("it has been held over once already, and must be reached", new CommitteeChairCommand(g.Me.Id, again.Id, SenateSystem.CommitteeHold, g.Senate).Refusal(g.Ctx));
    }

    // ------------------------------------------------------------------ C-27: the embargo, and the ways out of it

    [Fact]
    public void C27_TheEmbargo_SaysWhatItStops_AndMayBeLiftedByAMotion_OrBoughtOffFromTheHouseThatMovedIt()
    {
        var g = Start(); var o = Others(g);
        string does = CourtProjection.MotionDoes(Content.Motions.Def("embargo")!);
        foreach (var stop in SenateSystem.EmbargoStops) Assert.Contains(stop, does);
        Assert.Contains(SenateSystem.EmbargoLeaves, does);
        // a lifting is moved only on a house under embargo
        var mover = o.First(h => g.Senate.MayPropose(g.W, h.Id) && ProposeMotionCommand.Barred(g.W, h, g.Senate) == null);
        Assert.Equal("no embargo lies on that house", new ProposeMotionCommand(g.Me.Id, SenateSystem.LiftKind, o[1].Id, g.Senate).Refusal(g.Ctx));
        // the embargo carried on the player's house: who moved it is kept
        var em = g.Senate.Add(g.W, mover.Id, "embargo", g.Mine.Id); Only(g, em);
        foreach (var h in o) em.Lobby[h.Id] = 50;
        Session(g); Session(g); Assert.True(em.Passed);
        Assert.True(SenateSystem.Embargoed(g.W, g.Mine.Id)); Assert.Equal(mover.Id, SenateSystem.EmbargoBy(g.W, g.Mine.Id));
        // buy it off: the price paid to the mover, which moves the lifting itself and is for it
        g.Mine.Treasury.Credits = 1;
        int price = SenateSystem.BuyOffPrice(g.W, g.Mine, mover);
        var buy = new BuyOffEmbargoCommand(g.Me.Id, g.Senate);
        Assert.StartsWith($"needs {Money.Show(price)}", buy.Refusal(g.Ctx));
        g.Mine.Treasury.Credits = price + 10; long moverHad = mover.Treasury.Credits;
        Assert.True(g.Do(buy), buy.Refusal(g.Ctx));
        Assert.Equal(10, g.Mine.Treasury.Credits); Assert.Equal(moverHad + price, mover.Treasury.Credits);
        var lift = g.W.Motions.Single(x => x.Open && x.Kind == SenateSystem.LiftKind);
        Assert.Equal(mover.Id, lift.ProposerHouseId); Assert.Equal(g.Mine.Id, lift.TargetId); Assert.Equal(g.Mine.Id, lift.MovedFor);
        Assert.True(g.Senate.Lean(g.W, lift, mover.Id) > 0);
        Assert.Contains(g.Senate.Why(g.W, lift, g.Mine.Id), x => x.why == "it is the house under the embargo" && x.by > 0);
        Assert.Equal("its lifting is before the Senate already", buy.Refusal(g.Ctx));
        // carried, the embargo ends at once
        Only(g, lift); foreach (var h in o) lift.Lobby[h.Id] = 50;
        Session(g); Session(g); Assert.True(lift.Passed);
        Assert.False(SenateSystem.Embargoed(g.W, g.Mine.Id)); Assert.Null(SenateSystem.EmbargoBy(g.W, g.Mine.Id));
        Assert.True(g.Told("The Senate lifts its embargo on your house"));
    }

    // ------------------------------------------------------------------ C-06: seats that change are said with their cause

    [Fact]
    public void C06_AChangeInYourSeatsOrTheChambersSize_IsSaidWithItsCause_InTheBriefAndOnTheSeatsFigure()
    {
        var g = Start(); var o = Others(g);
        g.Senate.MarkSeats(g.W); int was = g.Senate.Weight(g.W, g.Mine.Id), chamberWas = TheHouses.Of(g.W).Sum(h => g.Senate.Weight(g.W, h.Id));
        // the house loses a rank in the year; another gains influence in the Senate
        int rank = Content.Titles.RankOf(g.Mine.Title); var lower = Content.Titles.ByRank.First(t => t.Rank == rank - 1);
        g.Mine.Title = lower.Id; o[0].SphereInfluence["senate"] = o[0].SphereInfluence.GetValueOrDefault("senate") + 5;
        int year = g.W.Turn; g.W.Turn++; g.Senate.MarkSeats(g.W);
        int now = g.Senate.Weight(g.W, g.Mine.Id), chamberNow = TheHouses.Of(g.W).Sum(h => g.Senate.Weight(g.W, h.Id));
        var (mine, chamber) = g.Senate.SeatsSay(g.W, g.Mine.Id);
        Assert.Equal($"Your house sits {now} now, from {was}: lowered to {lower.NameIn(g.W.Era)} (−1).", mine!.Value.text);
        Assert.StartsWith($"The chamber sits {chamberNow}, from {chamberWas}: {o[0].Name} +5, its influence in the Senate rose (+5)", chamber!.Value.text);
        Assert.DoesNotContain("0 between them", chamber.Value.text);
        var brief = YearInBrief.For(g.W, Content).Where(l => l.Part == YearInBrief.TheSeats).ToList();
        Assert.Contains(brief, l => l.Text == mine.Value.text && l.Kind == YearInBrief.Senate); Assert.Contains(brief, l => l.Text == chamber.Value.text);
        Assert.Equal($"In year {year}: {mine.Value.text}", SenateSystem.LastSeatChange(g.W));
        // a year in which nothing moved says nothing, and the figure keeps the last change
        g.W.Turn++; g.Senate.MarkSeats(g.W);
        Assert.Null(g.Senate.SeatsSay(g.W, g.Mine.Id).mine);
        Assert.Equal($"In year {year}: {mine.Value.text}", SenateSystem.LastSeatChange(g.W));
    }

    // ------------------------------------------------------------------ C-03, C-23: what a whip does, and which way

    [Fact]
    public void C03_C23_AWhip_SaysWhatItWouldNotDo_GivesHalfToAFeud_AndLeansYourWayNeverTheMotions()
    {
        var g = Start(); var o = Others(g);
        var c = TheyMove(g, o[0], "censure", g.Mine.Id);
        Assert.Equal(-1, g.Senate.WhipSide(g.W, c, g.Mine.Id));   // a motion against your house: your whip leans against it, said or not
        Assert.True(g.Do(new VoteCommand(g.Me.Id, c.Id, 1)));
        Assert.Equal(1, g.Senate.WhipSide(g.W, c, g.Mine.Id));    // your declared vote, whatever it is
        var m = TheyMove(g, o[1]); var mate = o[2];
        Own(g, m, mate, 3);
        Assert.Contains("votes your way already", g.Senate.WhipHolds(g.W, m, mate.Id, 1));
        g.W.Feuds.Add(new BloodFeud { Id = "feud_c03", WrongedId = mate.Id, OwingId = g.Mine.Id, Since = g.W.Turn });
        Assert.Equal(SenateSystem.LobbyWeight / 2, SenateSystem.WhipWeight(g.W, g.Mine.Id, mate.Id));
        Assert.Contains("holds a blood feud with you", g.Senate.WhipHolds(g.W, m, mate.Id, -1));
    }

    // ------------------------------------------------------------------ C-07, C-08: refusals that say what and when

    [Fact]
    public void C07_C08_ASecondCommissionToAnOffice_IsRefused_AndAFullDocketOrYourOwnMotion_SaysWhen()
    {
        var g = Start(); var o = Others(g);
        var office = Content.Offices.Defs.First(d => !d.Elected);
        var first = g.Senate.Add(g.W, o[0].Id, "commission", o[0].Id); first.OfficeId = office.Id;
        var second = new ProposeMotionCommand(g.Me.Id, "commission", g.Mine.Id, g.Senate, officeId: office.Id);
        Assert.Equal("a commission to that office is before the Senate already: vote on it", second.Refusal(g.Ctx));
        g.W.Motions.Clear();
        var mine = IMove(g);
        Assert.StartsWith("your house has a motion before the Senate already: the levy", ProposeMotionCommand.Barred(g.W, g.Mine, g.Senate));
        Assert.Contains($"voted at the end of year {mine.ProposedTurn + 1}", ProposeMotionCommand.Barred(g.W, g.Mine, g.Senate));
        while (SenateSystem.Docket(g.W).Count() < SenateSystem.DocketSize) g.Senate.Add(g.W, o[SenateSystem.Docket(g.W).Count()].Id, "levy", "");
        // the year the first place opens, and that a rank petition waits for none (round 3; this asserted "a place opens at the year's end")
        Assert.StartsWith($"the docket is full: the Senate hears {Counted.Word(SenateSystem.DocketSize)} matters at a time, and the first place opens at the end of year {g.W.Turn + 1}", ProposeMotionCommand.Barred(g.W, o[5], g.Senate));
    }

    // ------------------------------------------------------------------ C-15: a speech is told

    [Fact]
    public void C15_ASpeech_IsToldInOneLineFromItsPool_AndAtTheCountWhatItDid()
    {
        var g = Start(); var o = Others(g); var m = TheyMove(g, o[0]);
        foreach (var pool in new[] { Speeches.MovedMany, Speeches.MovedOne, Speeches.MovedNone, Speeches.Answered }) Assert.True(pool.Length >= 6);
        int told = g.W.News.Count;
        var speak = new SpeakCommand(g.Me.Id, m.Id, 1, g.Senate); Assert.True(g.Do(speak), speak.Refusal(g.Ctx));
        Assert.Contains(g.W.News.Skip(told), n => n.Target == "senate:chamber" && n.Text.Contains("levy") && n.Text.Contains("for"));   // one line, naming the motion and the side
        Session(g); Session(g); Assert.True(m.Resolved);
        string said = Speeches.AtTheCount(g.W, m, g.Mine.Id);
        Assert.True(said.StartsWith("Your speech") || said.Contains("heard your speech"), said);
    }

    // ------------------------------------------------------------------ C-16: the living Emperor holds the offices

    [Fact]
    public void C16_TheThroneTakesEveryOffice_InTheNameOfTheLivingHead_NeverTheDead()
    {
        var g = Start(); var o = Others(g); var head = g.HeadOf(o[0]);
        g.W.Era = World.EraImperium;   // as ThroneSystem.Enthrone sets it before the throne takes the offices
        OfficeSystem.TakeAll(g.W, Content.Offices, o[0].Id);
        foreach (var h in g.W.Offices.Where(x => x.HouseId == o[0].Id)) h.CharacterId = "the_dead_emperor";   // an Emperor who has died since
        OfficeSystem.TakeAll(g.W, Content.Offices, o[0].Id);
        var offices = Content.Offices.Defs.Where(d => !d.Elected).ToList(); Assert.NotEmpty(offices);
        Assert.All(offices, d => Assert.Equal(head.Id, OfficeSystem.Holding(g.W, d.Id)!.CharacterId));
        Assert.All(offices, d => Assert.Contains("office:" + d.Id, head.Flags));
        // the consulships are the Republic's: under a throne nobody holds them, the throne included (round 2, F-09)
        Assert.All(Content.Offices.Defs.Where(d => d.Elected), d => Assert.Null(OfficeSystem.Holding(g.W, d.Id)));
    }

    // ------------------------------------------------------------------ C-22: a vetoed motion keeps its count

    [Fact]
    public void C22_AVetoedMotion_KeepsItsRollAndCount_AndTheBriefSaysWhoStruckIt()
    {
        var g = Start(); var o = Others(g);
        var consul = ElectionSystem.ConsulOffices(Content.Offices).First();
        g.W.Offices.RemoveAll(x => x.OfficeId == consul.Id);
        g.W.Offices.Add(new OfficeHolding { OfficeId = consul.Id, HouseId = g.Mine.Id, CharacterId = g.Me.Id, SinceTurn = g.W.Turn });
        var m = TheyMove(g, o[0]); foreach (var h in o) m.Lobby[h.Id] = 50;
        var veto = new VetoCommand(g.Me.Id, m.Id, Content.Offices, g.Senate); Assert.True(g.Do(veto), veto.Refusal(g.Ctx));
        Assert.True(m.Vetoed); Assert.True(m.ForWeight > m.AgainstWeight); Assert.NotEmpty(m.Seats);
        g.W.Turn++;
        Assert.Contains(YearInBrief.For(g.W, Content), l => l.Part == YearInBrief.Votes && l.Text.Contains($"carrying {m.ForWeight} to {m.AgainstWeight} as the benches leaned, then struck by the veto of"));
    }

    // ------------------------------------------------------------------ C-25: a vote for a vote, offered on the whip row

    [Fact]
    public void C25_AVoteForAVote_OnTheWhipRow_SaysTheAnswerBeforeItIsAsked_AndPutsBothWordsInThePromises()
    {
        var g = Start(); var o = Others(g); var theirs = o[0];
        var tm = TheyMove(g, theirs, "recognition", o[1].Id); var mm = IMove(g); Only(g, tm, mm);
        g.W.Relationship(g.HeadOf(theirs).Id, g.Me.Id).Disposition = 10; Own(g, mm, theirs, 0);
        // the row offers it where that house has a motion of its own on the docket
        Assert.Equal(tm, SenateSystem.Docket(g.W).FirstOrDefault(x => x.ProposerHouseId == theirs.Id && !x.Vetoed));
        var (yes, why) = g.Tc.Dealings.TradeAnswer(g.W, theirs, g.Mine, g.HeadOf(theirs), mm);
        Assert.True(yes); Assert.Contains("it will take the bargain", why);
        string value = DealingsSystem.TradeValue(tm.Id, mm.Id);
        Assert.True(g.Do(new DealingsCommand(g.Me.Id, DealingsCommand.TradeVotes, theirs.Id, g.Tc.Dealings, value)));
        Assert.Contains(g.W.VotePledges, p => p.Bargain && p.MotionId == tm.Id && p.ByHouseId == g.Mine.Id);
        Assert.Contains(g.W.VotePledges, p => p.Bargain && p.MotionId == mm.Id && p.ByHouseId == theirs.Id);
        // one that leans too far against your motion says so, before it is asked
        g.W.VotePledges.Clear(); tm.Votes.Remove(g.Mine.Id); mm.Votes.Remove(theirs.Id); Own(g, mm, theirs, -6);
        var (no, whyNot) = g.Tc.Dealings.TradeAnswer(g.W, theirs, g.Mine, g.HeadOf(theirs), mm);
        Assert.False(no); Assert.Contains("too far to trade its vote for it", whyNot);
    }
}
