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
        Assert.Equal(-FactionSystem.Discipline, g.Senate.Lean(g.W, m, warm.Id));
        Assert.Equal(-FactionSystem.DisciplineCold, g.Senate.Lean(g.W, m, cold.Id));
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
}
