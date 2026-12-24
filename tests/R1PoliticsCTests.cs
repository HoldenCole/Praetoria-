using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona playtest, round 1, area C (the Senate and the ranks): each bug fixed and each wish built has a test here that
/// fails without it, played the way the game plays it. The item each test answers is in its name (C-01 to C-28).</summary>
public class R1PoliticsCTests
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
    private static G Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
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
    /// <summary>A house leans this way on a motion, whatever moved it there. A member of a bench whose own reasons are within one of nought
    /// follows its leader (persona playtest, round 2, C-02), so a lean the lobby cannot bring it to, near nought, is one only a house on no
    /// bench has: it is taken off its bench for the test.</summary>
    private static void Leans(G g, Motion m, House h, int to)
    {
        for (int i = 0; i < 4 && g.Senate.Lean(g.W, m, h.Id) != to; i++) m.Lobby[h.Id] = m.Lobby.GetValueOrDefault(h.Id) + to - g.Senate.Lean(g.W, m, h.Id);
        if (g.Senate.Lean(g.W, m, h.Id) != to && FactionSystem.Of(g.W, h.Id) is { } f && f.LeaderHouseId != h.Id) { f.Members.Remove(h.Id); m.Lobby[h.Id] += to - g.Senate.Lean(g.W, m, h.Id); }
        Assert.Equal(to, g.Senate.Lean(g.W, m, h.Id));
    }
    private static int Regard(World w, Character from, Character to) => w.GetRelationship(from.Id, to.Id)?.Disposition ?? 0;

    // ------------------------------------------------------------------ C-01, C-02, C-03: the lean and its parts

    [Fact]
    public void C01_ThePartyLine_ReadsTheLawsOptionsAsALine_SoAMiddleStepTowardTheBenchIsForIt()
    {
        var law = Content.Policies.Laws.First(l => l.Options.Count >= 3);
        string a = law.Options[0].Id, b = law.Options[1].Id, c = law.Options[2].Id;
        Assert.Equal(SenateSystem.PartyLawLean, SenateSystem.PartyLine(law, a, b, a));        // the Act makes the law what the bench wants
        Assert.Equal(-SenateSystem.PartyLawLean, SenateSystem.PartyLine(law, a, a, b));       // it undoes what the bench wants
        Assert.Equal(SenateSystem.PartyLawLean - 1, SenateSystem.PartyLine(law, a, c, b));    // a step toward it, not reaching it
        Assert.Equal(-SenateSystem.PartyLawLean, SenateSystem.PartyLine(law, a, b, c));       // a step further away
    }

    [Fact]
    public void C01_AMemberColdToItsLeader_FollowsTheLeadersStanceLess_SoABenchCanDivide()
    {
        var g = Start(); var o = Others(g); var leader = o[0]; var warm = o[1]; var cold = o[2];
        var f = FactionSystem.Form(g.W, leader.Id, new[] { warm.Id, cold.Id }, g.Mine.Id);
        g.W.Relationship(g.HeadOf(warm).Id, g.HeadOf(leader).Id).Disposition = 10;
        g.W.Relationship(g.HeadOf(cold).Id, g.HeadOf(leader).Id).Disposition = FactionSystem.ColdAt;
        Assert.Equal(FactionSystem.Discipline, FactionSystem.DisciplineOf(g.W, warm.Id, f, out int r1)); Assert.Equal(10, r1);
        Assert.Equal(FactionSystem.DisciplineCold, FactionSystem.DisciplineOf(g.W, cold.Id, f, out int r2)); Assert.Equal(FactionSystem.ColdAt, r2);
        // the leader sets the bench's line against it, and the two have no reasons of their own (round 2, C-02: a member follows only
        // within one of nought, two on a line; an AI leader's declared vote is its own, not the bench's)
        var m = TheyMove(g, o[3]); m.Lines[f.Id] = -1;
        foreach (var h in new[] { warm, cold }) m.Lobby[h.Id] = m.Lobby.GetValueOrDefault(h.Id) - g.Senate.RawLean(g.W, m, h.Id) - SenateSystem.PlatformLean(f, Content.Motions.Def(m.Kind)!);
        int warmRaw = g.Senate.RawLean(g.W, m, warm.Id), coldRaw = g.Senate.RawLean(g.W, m, cold.Id);
        // on a line, each is held one harder than by a lean (round 2, C-24); the cold one still the less
        Assert.Equal(warmRaw + SenateSystem.PlatformLean(f, Content.Motions.Def(m.Kind)!) - FactionSystem.Discipline - SenateSystem.LineHold, g.Senate.Lean(g.W, m, warm.Id));
        Assert.Equal(coldRaw + SenateSystem.PlatformLean(f, Content.Motions.Def(m.Kind)!) - FactionSystem.DisciplineCold - SenateSystem.LineHold, g.Senate.Lean(g.W, m, cold.Id));
    }

    [Fact]
    public void C02_AHouseAtWarWithNobody_TakesThePeaceForNothing_OneLosingIsGladOfIt_AndOneWinningWillNotHearOfIt()
    {
        var g = Start(); var o = Others(g);
        var pair = new[] { o[0], o[1] }.OrderBy(h => FleetSystem.StrengthOf(g.W, h.Id)).ThenBy(h => h.Id, StringComparer.Ordinal).ToArray();
        var weak = pair[0]; var strong = pair[1];
        g.W.Wars.RemoveAll(x => x.Involves(weak.Id) || x.Involves(strong.Id));
        var none = g.Senate.PeaceOnOwnWar(g.W, weak.Id);
        Assert.Equal(1, none.by); Assert.Contains("at war with nobody", none.said);
        g.W.Wars.Add(new War { HouseA = weak.Id, HouseB = strong.Id, Since = g.W.Turn - 2, ScoreA = 0, ScoreB = 12 });
        var losing = g.Senate.PeaceOnOwnWar(g.W, weak.Id, strong.Id);
        Assert.Equal(SenateSystem.PeaceLosing, losing.by); Assert.Contains("losing its war", losing.said); Assert.Contains("behind by 12", losing.said);
        var winning = g.Senate.PeaceOnOwnWar(g.W, strong.Id, weak.Id);
        Assert.Equal(-SenateSystem.PeaceWinning, winning.by); Assert.Contains("smells victory", winning.said);
    }

    [Fact]
    public void C03_TheLeansPartsAddUpToTheLean_ForEveryHouseOnAMotion()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]);
        foreach (var h in o.Append(g.Mine))
        {
            var (parts, lean) = LeanParts.Of(g.W, g.Senate, m, h.Id);
            Assert.Equal(g.Senate.Lean(g.W, m, h.Id), lean);
            Assert.Equal(lean, parts.Sum(p => p.by));
        }
    }

    // ------------------------------------------------------------------ C-04, C-07: the roll call and the veto's count

    [Fact]
    public void C04_EveryCount_KeepsARollCall_OfEachHousesSeatsAndVote_AndTheSeatsAddUpToTheCount()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]); Session(g);
        Assert.True(m.Resolved); Assert.NotEmpty(m.Seats);
        Assert.All(m.Seats.Keys, id => Assert.True(m.Votes.ContainsKey(id)));
        var roll = CourtProjection.RollOf(g.W, m, g.Mine.Id);
        Assert.Equal(m.ForWeight, roll.Where(r => r.Vote > 0).Sum(r => r.Seats));
        Assert.Equal(m.AgainstWeight, roll.Where(r => r.Vote < 0).Sum(r => r.Seats));
        Assert.Contains(roll, r => r.Mine);
    }

    [Fact]
    public void C07_AVetoedMotion_KeepsTheCountAsItStood_AndItsWords()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]); var (f, a) = g.Senate.Tally(g.W, m); string said = g.Senate.Describe(g.W, m);
        ElectionSystem.Veto(g.W, Content.Offices, o[1].Id, m, g.Senate);
        Assert.True(m.Vetoed); Assert.Equal(f, m.ForWeight); Assert.Equal(a, m.AgainstWeight); Assert.Equal(said, m.Said);
        // the roll of the count it struck is kept, and agrees with it (round 2, C-22: "the roll call kept"; it was empty before)
        var roll = CourtProjection.RollOf(g.W, m, g.Mine.Id);
        Assert.Equal(f, roll.Where(r => r.Vote > 0).Sum(r => r.Seats)); Assert.Equal(a, roll.Where(r => r.Vote < 0).Sum(r => r.Seats));
    }

    // ------------------------------------------------------------------ C-05: who backs whom for the bench, and what changed

    [Fact]
    public void C05_TheBenchsBacking_SaysEachMemberAndWhy_AndAHouseThatCameOverIsSaid()
    {
        var g = Start(); var o = Others(g); var rival = o[0]; var m1 = o[1]; var m2 = o[2];
        var f = FactionSystem.Form(g.W, rival.Id, new[] { m1.Id, m2.Id, g.Mine.Id }, g.Mine.Id);
        g.W.Relationship(g.HeadOf(m1).Id, g.Me.Id).Disposition = 30; g.W.Relationship(g.HeadOf(m1).Id, g.HeadOf(rival).Id).Disposition = 5;
        g.W.Relationship(g.HeadOf(m2).Id, g.Me.Id).Disposition = -5; g.W.Relationship(g.HeadOf(m2).Id, g.HeadOf(rival).Id).Disposition = 20;
        Func<string, int> weight = id => g.Senate.Weight(g.W, id);
        var now = ElectionSystem.BenchBackers(g.W, f, g.Mine.Id, rival.Id, weight);
        var b1 = now.Single(x => x.HouseId == m1.Id); var b2 = now.Single(x => x.HouseId == m2.Id);
        Assert.True(b1.ForMine); Assert.Contains("thinks better of you (+30)", b1.Why);
        Assert.False(b2.ForMine); Assert.Contains($"thinks better of {rival.Name} (+20)", b2.Why);
        // as the year opened, the first went with the rival by 10: it has come over
        g.W.WorldFlags.Add(ElectionSystem.BenchRivalPrefix + rival.Id);
        g.W.WorldCounters[ElectionSystem.BenchSidePrefix + m1.Id] = 2; g.W.WorldCounters[ElectionSystem.BenchMarginPrefix + m1.Id] = -10;
        g.W.WorldCounters[ElectionSystem.BenchSidePrefix + m2.Id] = 2; g.W.WorldCounters[ElectionSystem.BenchMarginPrefix + m2.Id] = -25;
        var (lines, seats) = ElectionSystem.BenchChanges(g.W, rival.Id, now);
        var line = Assert.Single(lines);
        Assert.Contains($"{m1.Name} came over to you", line); Assert.Contains($"thinks 35 the better of you against {rival.Name}", line);
        Assert.Equal(b1.Seats, seats);
    }

    // ------------------------------------------------------------------ C-09: a motion on your house is not called one against it

    [Fact]
    public void C09_ARecognitionOfYourHouse_IsAMotionOnIt_AndACensureIsOneAgainstIt()
    {
        var g = Start(); var o = Others(g);
        var rec = g.Senate.Add(g.W, o[0].Id, "recognition", g.Mine.Id);
        var model = CourtProjection.Build(g.Tc, Content);
        var said = Alerts.VotesToDeclare(g.W, g.Mine, model).Single();
        Assert.StartsWith("A motion on your house is before the Senate", said.text); Assert.Equal(Alerts.Decision, said.severity);
        g.W.Motions.Remove(rec);
        g.Senate.Add(g.W, o[0].Id, "censure", g.Mine.Id);
        model = CourtProjection.Build(g.Tc, Content);
        said = Alerts.VotesToDeclare(g.W, g.Mine, model).Single();
        Assert.StartsWith("A motion against your house is before the Senate", said.text); Assert.Contains($"moved by {o[0].Name}", said.text); Assert.Equal(Alerts.Danger, said.severity);
    }

    [Fact]
    public void A_vote_that_would_hurt_a_friend_is_asked_for()
    {
        int asked = 0;
        foreach (var kind in new[] { "censure", "embargo", "breakup", "enact_law" }) for (int target = 1; target < 6; target++)
        {
            var g = Start(); var o = Others(g); var me = g.W.Protagonist!; if (target >= o.Count) break; var friend = Economy.HeadOf(g.W, o[target])!; var mover = Economy.HeadOf(g.W, o[0])!;
            void Think(string a, string b, int n) { g.W.Relationships.RemoveAll(r => r.FromId == a && r.ToId == b); g.W.Relationships.Add(new Relationship { FromId = a, ToId = b, Disposition = n }); }
            foreach (var h in o) { Think(Economy.HeadOf(g.W, h)!.Id, me.Id, 0); }   // no other friends
            Think(me.Id, mover.Id, 100); Think(me.Id, friend.Id, Alerts.FriendAt); Think(friend.Id, me.Id, 40);
            var m = g.Senate.Add(g.W, o[0].Id, kind, kind == "enact_law" ? "" : o[target].Id); if (m == null) continue;
            var card = CourtProjection.Build(g.Tc, Content).Senate!.Docket.Single(c => c.Id == m.Id);
            List<string> Said() => Alerts.VotesToDeclare(g.W, g.Mine, CourtProjection.Build(g.Tc, Content)).Select(x => x.text).Where(x => x.StartsWith("Your house is about to vote against a friend")).ToList();
            if (card.Default <= 0 || kind == "enact_law") { if (kind != "enact_law") Assert.Empty(Said()); continue; }   // it stands with them already
            asked++; Assert.Contains(friend.Name, Assert.Single(Said()));
            m.Votes[g.Mine.Id] = -1; Assert.Empty(Said());   // declared: nothing more to ask
        }
        Assert.True(asked > 0, "no motion was found on which the house leans against its friend");
    }

    // ------------------------------------------------------------------ C-10: a form not yet filled in

    [Fact]
    public void C10_AMotionWithItsTargetNotYetChosen_AsksForIt_InPlaceOfARefusal()
    {
        var censure = Content.Motions.Def("censure");
        Assert.NotNull(ProposeMotionCommand.Unchosen(censure, ""));
        Assert.Null(ProposeMotionCommand.Unchosen(censure, "some_house"));
        Assert.Null(ProposeMotionCommand.Unchosen(Content.Motions.Def("levy"), ""));
    }

    // ------------------------------------------------------------------ C-11: the year a motion is counted

    [Fact]
    public void C11_AMotionMovedThisYear_IsCountedAtTheEndOfNextYear_AsTheBoxSays()
    {
        // not a bug: the year's turn counts what was moved in an earlier year (SenateSystem.Tick, ProposedTurn < Turn), and the
        // year's end runs before the new year begins (TurnController.EndTurn, then BeginTurn). Played as the game plays it.
        var g = Start(); var mover = Others(g)[0];
        var nation = g.W.Nations.OrderBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
        var m = nation != null ? g.Senate.Add(g.W, mover.Id, "foreign_war", nation.Id) : g.Senate.Add(g.W, mover.Id, "levy", "");
        int moved = g.W.Turn; Assert.Equal(moved, m.ProposedTurn);
        g.Tc.EndTurn();
        Assert.True(m.Open, "counted at the end of the year it was moved");
        g.Tc.BeginTurn(); g.Tc.EndTurn();
        Assert.True(m.Resolved); Assert.Equal(moved + 1, m.ResolvedTurn);
    }

    // ------------------------------------------------------------------ C-12: a holder barred by a court

    [Fact]
    public void C12_AHolderACourtHasBarred_GivesUpTheCommission_AndTheOfficeFallsVacant()
    {
        var g = Start(); var holderHouse = Others(g)[0]; var head = g.HeadOf(holderHouse);
        var def = Content.Offices.Def("speaker") is { Elected: false } sp ? sp : Content.Offices.Defs.First(d => !d.Elected && !d.CommandsFleets);
        g.W.Offices.RemoveAll(x => x.OfficeId == def.Id);
        OfficeSystem.Grant(g.W, def, holderHouse.Id, head);
        OfficeSystem.Tick(g.W, Content.Offices);
        Assert.Equal(head.Id, OfficeSystem.Holding(g.W, def.Id)?.CharacterId);   // unbarred, the holder keeps it
        g.W.WorldCounters[LadderSystem.BarredKey(head.Id)] = g.W.Turn + 3;
        OfficeSystem.Tick(g.W, Content.Offices);
        Assert.Null(OfficeSystem.Holding(g.W, def.Id));
    }

    // ------------------------------------------------------------------ C-13: who set an office's law

    [Fact]
    public void C13_AnOfficesLaw_NamesTheHouseAndThePersonWhoHoldIt_OrWhyNoOneDoes()
    {
        var g = Start(); var holderHouse = Others(g)[0]; var head = g.HeadOf(holderHouse);
        var def = Content.Offices.Def("speaker")!;
        g.W.Offices.RemoveAll(x => x.OfficeId == def.Id);
        var line = CourtProjection.Build(g.Tc, Content).Chancery!.Reach!.Single(r => Content.Policies.Laws.First(l => l.Id == r.Id).Scope == "office:speaker");
        Assert.StartsWith($"no one holds the office of {def.Name}: the Senate has commissioned no one to it", line.SetBy);
        OfficeSystem.Grant(g.W, def, holderHouse.Id, head);
        line = CourtProjection.Build(g.Tc, Content).Chancery!.Reach!.Single(r => r.Id == line.Id);
        Assert.Equal($"set by {holderHouse.Name} ({head.Name}), as the {def.Name}", line.SetBy);
    }

    // ------------------------------------------------------------------ C-14, C-15: the Peace of the Reach, and the consul who breaks it

    [Fact]
    public void C14_TheSenatesPeace_StandsFiveYears_AndAWarInsideThemIsWrittenOnTheCourtsRecord()
    {
        var g = Start(); var o = Others(g); var a = o[0]; var b = o[1]; int laid = g.W.Turn - 2;
        g.W.WorldCounters[ReachPeace.Key(a.Id, b.Id)] = laid;
        Assert.Equal(laid, ReachPeace.Stands(g.W, b.Id, a.Id, g.W.Turn)); Assert.Equal(laid + ReachPeace.Years, ReachPeace.Until(g.W, a.Id, b.Id));
        Assert.Equal(0, ReachPeace.Stands(g.W, a.Id, b.Id, laid + ReachPeace.Years + 1));
        var war = new War { HouseA = a.Id, HouseB = b.Id, Since = g.W.Turn }; g.W.Wars.Add(war);
        Assert.Contains($"breaks the Peace of the Reach the Senate laid on the two houses in year {laid}", ReachPeace.Says(g.W, war));
        ReachPeace.Watch(g.W, Content.Offices); ReachPeace.Watch(g.W, Content.Offices);   // once only
        var deed = Assert.Single(g.W.OfficeRecord, d => d.What == ReachPeace.Deed);
        Assert.Equal(g.HeadOf(a).Id, deed.CharacterId); Assert.Equal(b.Id, deed.AgainstId); Assert.Equal(g.W.Turn, g.W.Counter(ReachPeace.BrokenKey(a.Id)));
        Assert.Contains(deed, LadderSystem.Chargeable(g.W, b.Id));
        Assert.True(ReachPeace.Broke(g.W, war));
        // no peace stood between two others: it is said so
        var free = new War { HouseA = o[2].Id, HouseB = o[3].Id, Since = g.W.Turn };
        Assert.Contains("No peace of the Senate stood", ReachPeace.Says(g.W, free, sayNone: true)); Assert.Equal("", ReachPeace.Says(g.W, free));
    }

    [Fact]
    public void C15_AConsulWhoMakesWarOnAHouseOfTheSenate_MayBeRecalled_AndIsChargedOnceOutOfTheChair()
    {
        var g = Start(); var o = Others(g); var a = o[0]; var b = o[1]; var head = g.HeadOf(a);
        var consul = ElectionSystem.ConsulOffices(Content.Offices).First();
        Assert.Contains("holds no consulship", ReachPeace.RecallRefusal(g.W, Content.Offices, a) ?? "holds no consulship");
        g.W.Offices.RemoveAll(x => x.OfficeId == consul.Id); OfficeSystem.Grant(g.W, consul, a.Id, head);
        Assert.Contains("has made war on no house of the Senate", ReachPeace.RecallRefusal(g.W, Content.Offices, a));
        g.W.WorldCounters[ReachPeace.Key(a.Id, b.Id)] = g.W.Turn - 1;
        g.W.Wars.Add(new War { HouseA = a.Id, HouseB = b.Id, Since = g.W.Turn });
        Assert.Null(ReachPeace.RecallRefusal(g.W, Content.Offices, a));
        ReachPeace.Watch(g.W, Content.Offices);
        var deed = Assert.Single(g.W.OfficeRecord, d => d.What == ReachPeace.Deed);
        Assert.Equal(consul.Id, deed.RungId); Assert.DoesNotContain(deed, LadderSystem.Chargeable(g.W, b.Id));   // not while he sits
        // a bench that values peace leans to censure him
        var voter = o.First(h => h.Id != a.Id && h.Id != b.Id && FactionSystem.Of(g.W, h.Id) != null);
        FactionSystem.Of(g.W, voter.Id)!.Platform["peace"] = 1;
        var (by, said) = ReachPeace.CensureLean(g.W, voter.Id, a.Id);
        Assert.True(by >= ReachPeace.PeaceMinded + 1, said); Assert.Contains("breaking the Senate's peace", said);
        Assert.Equal((0, ""), ReachPeace.CensureLean(g.W, b.Id, a.Id));   // the house warred on has its own reasons
        Assert.Equal(head.Id, ReachPeace.Recall(g.W, Content.Offices, a)?.Id);
        Assert.Null(OfficeSystem.Holding(g.W, consul.Id)); Assert.Equal(g.W.Turn, g.W.Counter("consul_recalled:" + a.Id));
        Assert.Contains(deed, LadderSystem.Chargeable(g.W, b.Id));
    }

    // ------------------------------------------------------------------ C-16, C-17: the ladder of the Senate, and what a rank gives

    [Fact]
    public void C16_TheSenateAmbition_ClimbsByTheOfficesHeld_NotAllOrNothing()
    {
        var g = Start(); var c = g.W.LivingCharacters().First(x => x.HouseId == g.Mine.Id && x.Id != g.Me.Id && x.Age >= 20);
        c.Cursus.Clear(); c.Flags.RemoveWhere(f => f.StartsWith(AmbitionSystem.HeldPrefix, StringComparison.Ordinal) || f.StartsWith("office:", StringComparison.Ordinal));
        g.W.Offices.RemoveAll(x => x.CharacterId == c.Id);
        var (unheard, _, first) = AmbitionSystem.SenateRise(g.W, c);
        Assert.True(unheard <= AmbitionSystem.SenateUnheard); Assert.Equal("quaestor", first);
        c.Cursus.Add(LadderSystem.Quaestor);
        Assert.Equal((15, "quaestor", "aedile"), AmbitionSystem.SenateRise(g.W, c));
        c.Cursus.Add(LadderSystem.Aedile); c.Cursus.Add(LadderSystem.Praetor);
        Assert.Equal((50, "praetor", "consul"), AmbitionSystem.SenateRise(g.W, c));
        c.Flags.Add(AmbitionSystem.HeldPrefix + "consul");   // a consulship held and laid down still counts
        Assert.Equal(75, AmbitionSystem.SenateRise(g.W, c).score);
    }

    [Fact]
    public void C17_EveryRank_SaysWhatItGives_TheSeatFirst_AndHowItIsHad()
    {
        var g = Start();
        foreach (var t in Content.Titles.ByRank.Where(t => t.Rank >= 1 && t.Rank <= 5))
        {
            var gives = RankGives.Of(g.W, Content, t);
            Assert.StartsWith("one more seat in the Senate from the rank itself", gives[0]);
            Assert.Contains(gives, x => x.Contains("household"));
            Assert.False(string.IsNullOrEmpty(RankGives.Earned(t)));
        }
        var voice = Content.Titles.ByRank.First(t => t.Rank == SenateSystem.ProposerTitleRank);
        Assert.Contains("a voice in the Senate by its land: the house may move motions", RankGives.Of(g.W, Content, voice));
    }

    // ------------------------------------------------------------------ C-19: the road by arms in words

    [Fact]
    public void C19_TheRoadByArms_SaysItsCost_TheFearItAdds_AndWhoWouldBand()
    {
        var g = Start(); var o = Others(g);
        g.W.WorldCounters["threat"] = 12;
        g.W.Relationship(g.HeadOf(o[0]).Id, g.Me.Id).Disposition = -40;
        foreach (var h in o.Skip(1)) g.W.Relationship(g.HeadOf(h).Id, g.Me.Id).Disposition = 10;
        string s = CourtProjection.SeizeSays(g.W, g.Mine);
        Assert.Contains("2 treasury actions and 1 agent", s); Assert.Contains("stands at 12, a seizure adds 10", s);
        Assert.Contains($"at {SphereSystem.CoalitionThreshold} the rivals begin to band together", s); Assert.Contains(o[0].Name, s);
    }

    // ------------------------------------------------------------------ C-20: a vote for a vote

    [Fact]
    public void C20_AVoteForAVote_DeclaresBothWords_AndTheBreakerLosesTheOtherSide()
    {
        var g = Start(); var theirs = Others(g)[0]; var third = Others(g)[1];
        var tm = TheyMove(g, theirs, "recognition", third.Id); var mm = IMove(g); Only(g, tm, mm);
        g.W.Relationship(g.HeadOf(theirs).Id, g.Me.Id).Disposition = 10; Leans(g, mm, theirs, 0);
        string value = DealingsSystem.TradeValue(tm.Id, mm.Id);
        var trade = new DealingsCommand(g.Me.Id, DealingsCommand.TradeVotes, theirs.Id, g.Tc.Dealings, value);
        Assert.True(g.Do(trade), trade.Refusal(g.Ctx));
        Assert.Equal(1, tm.Votes[g.Mine.Id]); Assert.Equal(1, mm.Votes[theirs.Id]);
        Assert.Equal(2, g.W.VotePledges.Count(p => p.Bargain));
        Assert.Equal(1, g.W.Counter(DealingsSystem.TradesKey));
        Assert.NotNull(new DealingsCommand(g.Me.Id, DealingsCommand.TradeVotes, theirs.Id, g.Tc.Dealings, value).Refusal(g.Ctx));   // promised already
        // you go back on your word at its count: its word on your motion goes with it
        Assert.True(g.Do(new VoteCommand(g.Me.Id, tm.Id, -1))); Session(g);   // the head's own act: nothing else changes a declared vote (round 2, C-01)
        Assert.DoesNotContain(g.W.VotePledges, p => p.ByHouseId == theirs.Id && p.MotionId == mm.Id);
        Assert.True(g.Told($"so {theirs.Name} is no longer bound to vote for your motion"));
    }

    [Fact]
    public void C20_AHouseThatThinksIllOfYou_MakesNoBargain()
    {
        var g = Start(); var theirs = Others(g)[0]; var third = Others(g)[1];
        var tm = TheyMove(g, theirs, "recognition", third.Id); var mm = IMove(g); Only(g, tm, mm);
        g.W.Relationship(g.HeadOf(theirs).Id, g.Me.Id).Disposition = -5;
        var no = new DealingsCommand(g.Me.Id, DealingsCommand.TradeVotes, theirs.Id, g.Tc.Dealings, DealingsSystem.TradeValue(tm.Id, mm.Id)).Refusal(g.Ctx);
        Assert.Contains("thinks ill of you (−5)", no);
    }

    // ------------------------------------------------------------------ C-21: a speech to a motion

    [Fact]
    public void C21_ASpeech_TurnsTheWaveringHouses_OnceAYear_AndAGreatOneGivesLegitimacy()
    {
        var g = Start(); var o = Others(g);
        var m = TheyMove(g, o[0]);
        foreach (var h in o) g.HeadOf(h).Skills["oratory"] = 0;
        g.Me.Skills["oratory"] = 9;
        var waverer = o.First(h => h.Id != m.ProposerHouseId && g.Senate.Weight(g.W, h.Id) > 0);
        foreach (var h in o.Where(h => h.Id != m.ProposerHouseId && h.Id != waverer.Id)) Leans(g, m, h, -6);   // the rest are not to be moved by words
        Leans(g, m, waverer, 0);
        var (_, _, _, shift, moved) = Speeches.Forecast(g.W, g.Senate, m, g.Me, 1);
        Assert.Equal(2, shift); Assert.Equal(waverer.Id, Assert.Single(moved).houseId);
        Assert.Contains($"it would turn {waverer.Name}", Speeches.Says(g.W, g.Senate, m, g.Me, 1));
        int legit = g.Mine.Legitimacy, influence = g.W.PoolsFor(g.Me.Id).Influence;
        var speak = new SpeakCommand(g.Me.Id, m.Id, 1, g.Senate); Assert.True(g.Do(speak), speak.Refusal(g.Ctx));
        Assert.Equal(2, m.Speech[waverer.Id]); Assert.Equal(2, g.Senate.Lean(g.W, m, waverer.Id));
        Assert.Equal(legit + Speeches.GreatLegitimacy, g.Mine.Legitimacy); Assert.Equal(influence - Speeches.Influence, g.W.PoolsFor(g.Me.Id).Influence);
        Assert.Contains(LeanParts.Of(g.W, g.Senate, m, waverer.Id).parts, p => p.why.Contains($"speak for it") && p.by == 2);
        Assert.Equal("you have spoken to it this year", new SpeakCommand(g.Me.Id, m.Id, -1, g.Senate).Refusal(g.Ctx));
        Assert.Equal(1, g.W.Counter("speeches"));
    }

    // ------------------------------------------------------------------ C-22, C-25: the bench's loyalty, its wings, and a ruined leader

    [Fact]
    public void C22_LoyaltyToTheBench_RisesWithTheLeadersVote_FallsAgainstIt_AndCountsInAChoiceOfLeader()
    {
        var g = Start(); var o = Others(g); var leader = o[0]; var member = o[1];
        var f = FactionSystem.Form(g.W, leader.Id, new[] { member.Id, g.Mine.Id }, g.Mine.Id);
        Assert.Equal(FactionSystem.LoyaltyStart, FactionSystem.Loyalty(g.W, g.Mine.Id));
        var m = new Motion { Id = "loyal_1", Votes = { [g.Mine.Id] = 1, [leader.Id] = 1 } };
        FactionSystem.LoyaltyVote(g.W, m);
        Assert.Equal(FactionSystem.LoyaltyStart + FactionSystem.LoyalWith, FactionSystem.Loyalty(g.W, g.Mine.Id));
        m.Votes[g.Mine.Id] = -1; FactionSystem.LoyaltyVote(g.W, m);
        Assert.Equal(FactionSystem.LoyaltyStart + FactionSystem.LoyalWith - FactionSystem.LoyalAgainst, FactionSystem.Loyalty(g.W, g.Mine.Id));
        g.W.WorldCounters[FactionSystem.LoyaltyPrefix + g.Mine.Id] = 72;
        Assert.Equal(2, FactionSystem.LoyaltyRegard(g.W, g.Mine.Id));
        g.W.Relationship(g.HeadOf(member).Id, g.Me.Id).Disposition = 3; g.W.Relationship(g.HeadOf(member).Id, g.HeadOf(leader).Id).Disposition = 4;
        var why = FactionSystem.LeadBackers(g.W, id => g.Senate.Weight(g.W, id), g.Mine.Id)!.Single(x => x.houseId == member.Id);
        Assert.True(why.forMine); Assert.Contains("and 2 for how you vote with the bench", why.why);   // 3 + 2 against 4
        Assert.Contains("each member counts 2 for you", FactionSystem.LoyaltySays(g.W, g.Mine.Id));
    }

    [Fact]
    public void C22_ABenchsWings_SplitItsMembersByTheEstateThatThinksTheBetterOfEach()
    {
        var g = Start();
        if (g.W.Factions.Count == 0) FactionSystem.Seed(g.W, Content.Parties, id => g.Senate.Weight(g.W, id));
        var f = g.W.Factions.First(x => x.Estates.Count >= 2);
        var wings = FactionSystem.Wings(g.W, f);
        Assert.Equal(2, wings.Count); Assert.Equal(f.Estates.Take(2), wings.Select(x => x.estateId));
        Assert.Equal(f.Members.OrderBy(x => x, StringComparer.Ordinal), wings.SelectMany(x => x.members).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void C25_AHouseWithNoWorldAndNoFleet_LosesTheLeadOfItsBench_ToItsWeightiestMemberOfSubstance()
    {
        var g = Start(); var o = Others(g).Where(h => !FleetSystem.Spent(g.W, h.Id)).ToList();
        var ruin = new House { Id = "ruined_house", Name = "House Ruin", Title = "baron", Legitimacy = 20, Treasury = new Resources { Credits = 5 } };
        g.W.Houses[ruin.Id] = ruin; g.W.Characters["ruin_head"] = new Character { Id = "ruin_head", Name = "Ruin Head", HouseId = ruin.Id, Age = 50 }; ruin.Members.Add("ruin_head");
        Assert.True(FleetSystem.Spent(g.W, ruin.Id));
        foreach (var fx in g.W.Factions) fx.Members.RemoveAll(x => x == o[0].Id || x == o[1].Id);
        var f = FactionSystem.Form(g.W, ruin.Id, new[] { o[0].Id, o[1].Id }, g.Mine.Id);
        Func<string, int> weight = id => g.Senate.Weight(g.W, id);
        string heir = new[] { o[0].Id, o[1].Id }.OrderByDescending(weight).ThenBy(x => x, StringComparer.Ordinal).First();
        FactionSystem.Tick(g.W, weight);
        Assert.Equal(heir, f.LeaderHouseId); Assert.Equal(g.W.Turn, g.W.Counter("bench_lead_lost:" + f.Id));
    }

    // ------------------------------------------------------------------ C-24: the great war's meter, and the guard

    [Fact]
    public void C24_TheGreatWarsMeter_SaysWhereItWillStandAtTheYearsEnd_AndTheGuardOfTheRepublic()
    {
        var g = Start(); var gc = g.Tc.GreatCrisis; Assert.False(gc.IsEmpty);
        g.W.WorldCounters[GreatCrisisSystem.ClockCounter] = 60; g.W.Turn = Math.Max(g.W.Turn, gc.Def!.StartTurn);
        // said on the stage clock, as the Office card shows it, not "of 100" (round 2, C-05: two scales on two screens)
        int near = gc.Nearness(g.W), next = gc.NearnessNext(g.W), clock = gc.StageClock(g.W).clock, clockNext = gc.ClockNext(g.W);
        string says = gc.NearnessSays(g.W);
        Assert.Contains($"The clock toward the {GreatCrisisSystem.WarName(g.W)[4..]} stands at {gc.ClockSays(g.W)}", says);   // "The War of the Reach", said in the middle of a sentence
        Assert.DoesNotContain("of 100", says);
        Assert.Contains("A great war may test the Republic; it never ends it", says);
        if (clockNext != clock) Assert.Contains($"{clockNext} at the year's end", says);
        gc.Tick(g.W, WorldBuilder.RngFor(g.W));
        Assert.False(GreatCrisisSystem.AtWar(g.W)); Assert.Equal(next, gc.Nearness(g.W)); Assert.Equal(clockNext, gc.StageClock(g.W).clock);   // the forecast is the year's own sum
    }

    [Fact]
    public void C24_AGreatWarResolved_LeavesTheRepublicStanding()
    {
        var g = Start(); string era = g.W.Era;
        g.Tc.GreatCrisis.Resolve(g.W);
        Assert.Equal(era, g.W.Era); Assert.False(g.W.IsImperium);
    }

    // ------------------------------------------------------------------ C-26: one commerce standing

    [Fact]
    public void C26_TheStanding_IsTheOneTheYearsCountSet_AndWhatItWouldCountNowIsSaidBesideIt()
    {
        var g = Start(); var h = Others(g).First(x => !x.Enrolled);
        int live = g.Tc.Orders.Measure(g.W, h, OrderSystem.Commerce).score; int counted = live == 5 ? 6 : 5;
        h.Orders[OrderSystem.Commerce] = counted;
        string? no = g.Tc.Orders.EnrollRefusal(g.W, h, seated: false);
        Assert.Contains($"the house has {counted} as last counted ({live} at this year's count, as things stand)", no);
        var parts = new List<(string what, int points)> { ("ventures", 4), ("rank in the Administration", 2) };
        Assert.Equal("Standing 6 of 100, counted at the end of each year: ventures +4, rank in the Administration +2.", OrderSystem.StandingSays(6, 6, parts));
        Assert.Contains("as last counted at the end of the year; it is counted again at this year's end, and as things stand it would be 6", OrderSystem.StandingSays(9, 6, parts));
    }

    // ------------------------------------------------------------------ C-27: a favour bought with coin

    [Fact]
    public void C27_AFavourBoughtWithCoin_IsCalledInForTheCoinAndAQuarterAgain_AsTheAskingSaid()
    {
        Assert.Equal(8, WealthSystem.CoinCallOf(6)); Assert.Equal(WealthSystem.FavourCredits, WealthSystem.CoinCallOf(0)); Assert.Equal(WealthSystem.FavourCredits, WealthSystem.CoinCallOf(14));
        var g = Start(); var theirs = Others(g).OrderByDescending(h => h.Treasury.Credits).First(); theirs.Treasury.Credits = 36;
        int coin = AskAbove.CoinOf(theirs); Assert.Equal(6, coin);
        Assert.Contains($"{Money.Credits(8)}, which is what it gave and a quarter again", g.Tc.Dealings.AskSays(g.W, theirs, DealingsSystem.Coin));
        Assert.Contains(Money.Credits(WealthSystem.FavourCredits), g.Tc.Dealings.AskSays(g.W, theirs, DealingsSystem.Vote));   // a vote asked: the coin call is stated too
        g.Tc.Dealings.Ask(g.W, g.Me, theirs, DealingsSystem.Coin);
        Assert.Equal(coin, WealthSystem.LentFor(g.W, g.Mine.Id, theirs.Id));
        g.W.WorldCounters[DealingsSystem.CalledKey(g.Mine.Id, theirs.Id)] = g.W.Turn;
        int before = g.Mine.Treasury.Credits;
        g.Tc.Dealings.Answer(g.W, g.Mine, theirs, honour: true);
        Assert.Equal(before - 8, g.Mine.Treasury.Credits);
        Assert.False(WealthSystem.FavourOwed(g.W, g.Mine.Id, theirs.Id));
    }

    // ------------------------------------------------------------------ C-28: patronage at the patron's death

    [Fact]
    public void C28_APatronsHeir_TakesUpThePatronage_WithHalfTheOldRegard_AndYouAreToldSo()
    {
        var g = Start(); var patron = Others(g)[0];
        foreach (var c in g.W.LivingCharacters().Where(c => c.HouseId == patron.Id).ToList()) { c.Alive = false; patron.Members.Remove(c.Id); }
        var mother = new Character { Id = "test_mother", Name = "Octavia Test", HouseId = patron.Id, Age = 70, Sex = "female" };
        var son = new Character { Id = "test_son", Name = "Lucius Test", HouseId = patron.Id, Age = 40, Sex = "male", MotherId = mother.Id };
        foreach (var c in new[] { mother, son }) { g.W.Characters[c.Id] = c; patron.Members.Add(c.Id); }
        HeadSystem.Tick(g.W); Assert.Equal(mother.Id, patron.HeadId);
        g.Mine.PatronId = patron.Id;
        g.W.Relationship(mother.Id, g.Me.Id).Disposition = 24; g.W.Relationship(son.Id, g.Me.Id).Disposition = 4;   // short of a friendship that passes of itself
        int news = g.W.News.Count;
        mother.Alive = false; g.W.Turn++; HeadSystem.Tick(g.W);
        Assert.Equal(son.Id, patron.HeadId);
        Assert.Equal(12, Regard(g.W, son, g.Me));
        var tie = Assert.Single(g.W.InheritedTies, t => t.FromId == son.Id && t.ToId == g.Me.Id);
        Assert.Equal(InheritedRegard.Patron, tie.Kind); Assert.Equal(24, tie.Was);
        Assert.Contains(g.W.News.Skip(news), n => n.Text.Contains("Lucius Test takes up his mother's patronage of your house: he thinks +12 of you, where she thought +24"));
        Assert.Contains(InheritedRegard.Why(g.W, son.Id, g.Me.Id), l => l.Kind == InheritedRegard.Patron);
        for (int y = 0; y < InheritedRegard.FadeYears; y++) { g.W.Turn++; InheritedRegard.Tick(g.W); }
        Assert.Equal(12, Regard(g.W, son, g.Me));   // it does not fade: it is the tie between the houses
    }
}
