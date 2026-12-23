using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>A battle in three rounds (docs/MILITARY.md, "A battle in three rounds"; the players' wishes 2 and 3): the hand of tactics, the
/// round's arithmetic, losses that follow the odds, the read of the other admiral, the player's battles joined and fought by hand or left
/// to the admiral, and every other battle on the same rounds with a log by rounds.</summary>
public class WishBattleATests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private readonly ITestOutputHelper _out;
    public WishBattleATests(ITestOutputHelper output) => _out = output;

    private static FleetSystem Plain() => new(FleetRules.Default);

    /// <summary>Many battles of plain hulls at a ratio, fought out by the admirals: how often the weaker side holds the field, and the share
    /// of its hulls each side loses. The orders of battle are drawn, and a side boards or carries torpedoes now and then.</summary>
    private static (double weakWins, double strongLost, double weakLost, double withdrew) Measure(int strong, int weak, int trials, ulong seed)
    {
        var fs = Plain(); var rng = new SplitMix64Rng(seed); string[] docs = { "line", "press", "skirmish" };
        double wins = 0, sl = 0, wl = 0, wd = 0;
        for (int i = 0; i < trials; i++)
        {
            bool strongAttacks = rng.NextDouble() < 0.5;
            var b = strongAttacks
                ? fs.Sample(strong, 1, weak, 1, docs[rng.NextInt(0, 3)], docs[rng.NextInt(0, 3)], (ulong)(rng.NextDouble() * 9007199254740992.0), rng.NextDouble() < 0.3, rng.NextDouble() < 0.3, rng.NextDouble() < 0.2, rng.NextDouble() < 0.2)
                : fs.Sample(weak, 1, strong, 1, docs[rng.NextInt(0, 3)], docs[rng.NextInt(0, 3)], (ulong)(rng.NextDouble() * 9007199254740992.0), rng.NextDouble() < 0.3, rng.NextDouble() < 0.3, rng.NextDouble() < 0.2, rng.NextDouble() < 0.2);
            fs.FightOutAlone(b);
            var s = strongAttacks ? b.Attacker : b.Defender; var wk = strongAttacks ? b.Defender : b.Attacker;
            if (FleetSystem.WinnerOf(b) == wk.HouseId) wins++;
            sl += s.Lost / (double)s.Hulls; wl += wk.Lost / (double)wk.Hulls; if (b.Withdrew.Length > 0) wd++;
        }
        return (wins / trials, sl / trials, wl / trials, wd / trials);
    }

    [Fact]
    public void TheMeasuredTable_TheWeakerSideRarelyWinsAt2To1_AndLossesFollowTheOdds()
    {
        // the table in docs/MILITARY.md, "A battle in three rounds", is this, at 4000 battles a row
        _out.WriteLine("hulls | ratio | weaker wins | strong loses | weak loses | withdrew");
        var rows = new[] { (6, 6), (6, 5), (6, 4), (8, 4), (6, 3), (12, 6), (6, 2), (9, 3), (12, 4) };
        var measured = new Dictionary<(int, int), (double weakWins, double strongLost, double weakLost, double withdrew)>();
        foreach (var (s, wk) in rows)
        {
            var m = Measure(s, wk, 4000, 0xA11CEUL + (ulong)(s * 31 + wk));
            measured[(s, wk)] = m;
            _out.WriteLine($"{s} v {wk} | {s / (double)wk:0.##}:1 | {100 * m.weakWins:0.0}% | {100 * m.strongLost:0}% | {100 * m.weakLost:0}% | {100 * m.withdrew:0}%");
        }
        // even: a coin, and a third of each line or so
        Assert.InRange(measured[(6, 6)].weakWins, 0.42, 0.58);
        Assert.InRange(measured[(6, 6)].strongLost, 0.2, 0.5);
        // six to five: the line that bleeds the more gives way, so the weaker side holds the field about one time in three, not one in a hundred
        // (round 1: by "more power left" it was 1.1%; the owner's war is "math + skills + rng"); six to four, about one in five. Round 2 (G-02)
        // widened the dice to 0.5 to 1.5 and the edge to a half: it was one in four and one in sixteen, and the war gamer saw only 98s and 2s
        Assert.InRange(measured[(6, 5)].weakWins, 0.25, 0.42);
        Assert.InRange(measured[(6, 4)].weakWins, 0.10, 0.28);
        // 2:1 and 3:1: the weaker side seldom holds the field (at 2:1 about one in sixteen since round 2), and the stronger pays little for it,
        // less the greater its odds
        foreach (var k in new[] { (8, 4), (6, 3), (12, 6) }) { Assert.True(measured[k].weakWins < 0.10, $"{k}: {measured[k].weakWins}"); Assert.True(measured[k].strongLost < 0.2, $"{k}: {measured[k].strongLost}"); Assert.True(measured[k].weakLost > 2 * measured[k].strongLost); }
        foreach (var k in new[] { (6, 2), (9, 3), (12, 4) }) { Assert.True(measured[k].weakWins < 0.02, $"{k}: {measured[k].weakWins}"); Assert.True(measured[k].strongLost < measured[(6, 3)].strongLost + 0.02); }
    }

    [Fact]
    public void TheWarGamersComplaint_SixHullsAgainstTwo_NoLongerLoseFourToNone()
    {
        // war.md: "6 hulls against 2 lost 4 to none": the old battle was all or nothing on one roll. Now the six hold the field and lose little
        var fs = Plain(); int strongWon = 0, sixLost = 0, twoLost = 0, worst = 0;
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            var b = fs.Sample(6, 1, 2, 1, "line", "line", seed * 7919);
            fs.FightOutAlone(b);
            if (FleetSystem.WinnerOf(b) == "a") strongWon++;
            sixLost += b.Attacker.Lost; twoLost += b.Defender.Lost; worst = Math.Max(worst, b.Attacker.Lost);
        }
        _out.WriteLine($"6 v 2: the six win {strongWon / 20.0}% and lose {sixLost / 2000.0:0.00} hulls a battle, the two {twoLost / 2000.0:0.00}; the worst for the six {worst}");
        Assert.True(strongWon >= 1980);
        Assert.True(sixLost / 2000.0 < 1.0);
        Assert.True(twoLost / 2000.0 > 1.0);
        Assert.True(worst <= 3);   // never four to none
    }

    [Fact]
    public void TheEdge_FollowsTheTriangle_AndSkirmishCountersTorpedoes()
    {
        Assert.Equal(1, BattleTactics.Edge("line", "press"));
        Assert.Equal(1, BattleTactics.Edge("press", "skirmish"));
        Assert.Equal(1, BattleTactics.Edge("skirmish", "line"));
        Assert.Equal(1, BattleTactics.Edge("line", "boarding"));   // boarding fights as the press
        Assert.Equal(-1, BattleTactics.Edge("torpedoes", "skirmish"));
        Assert.Equal(1, BattleTactics.Edge("skirmish", "torpedoes"));
        Assert.Equal(0, BattleTactics.Edge("torpedoes", "line"));
        Assert.Equal(0, BattleTactics.Edge("withdraw", "press"));
        Assert.Equal(0, BattleTactics.Edge("press", "press"));
        foreach (var c in BattleTactics.Cards)
        {
            Assert.DoesNotContain("—", c.Says); Assert.DoesNotContain("(s)", c.Says);
            Assert.Equal(c.Id is "press" or "withdraw" ? false : true, c.Once);
        }
        Assert.Contains("skirmish beats it", BattleTactics.Card("torpedoes").Says.ToLowerInvariant());
    }

    [Fact]
    public void TheHand_LineAndSkirmishOnce_BoardingWithTheManpower_TorpedoesWithALoadAndAnIsotope()
    {
        var (w, tc, mine, foe, ours, _) = JoinedAtSea();
        var b = w.Joined.Single(x => x.HandOf == mine.Id); var side = b.Side(mine.Id); var fs = tc.Fleets;
        mine.Treasury.Manpower = 0; mine.Treasury.Isotopes = 0;
        Assert.Equal(new[] { "press", "line", "skirmish", "withdraw" }, fs.Hand(w, side));
        Assert.NotNull(fs.TacticRefusal(w, side, "boarding"));
        mine.Treasury.Manpower = 10; side.CanBoard = true;
        Assert.Contains("boarding", fs.Hand(w, side));
        // torpedoes: a fleet loaded with them, and an isotope
        side.CanTorpedo = true; Assert.DoesNotContain("torpedoes", fs.Hand(w, side));   // no isotope in store
        mine.Treasury.Isotopes = 2; Assert.Contains("torpedoes", fs.Hand(w, side));

        Assert.NotNull(fs.PlayRound(w, b, mine.Id, "torpedoes"));
        Assert.Equal(1, mine.Treasury.Isotopes);   // one spent, when played
        Assert.DoesNotContain("torpedoes", fs.Hand(w, side));
        if (!b.Over)
        {
            Assert.NotNull(fs.PlayRound(w, b, mine.Id, "line"));
            Assert.DoesNotContain("line", fs.Hand(w, side));
            Assert.Contains("once a battle", fs.TacticRefusal(w, side, "line"));
            Assert.Null(fs.PlayRound(w, b, mine.Id, "line"));   // refused: played once already
        }
        if (!b.Over) { int mp = mine.Treasury.Manpower; Assert.NotNull(fs.PlayRound(w, b, mine.Id, "boarding")); Assert.Equal(mp - fs.Rules.BoardingManpower, mine.Treasury.Manpower); }
        Assert.True(b.Over);   // three rounds
        Assert.Empty(w.Joined);
    }

    [Fact]
    public void Withdraw_TakesAPartingBlow_LosesTheBattle_KeepsTheHullsLeft_AndFallsBack()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea();
        var b = w.Joined.Single(); int hulls = b.Side(mine.Id).Hulls;
        var r = tc.Fleets.PlayRound(w, b, mine.Id, "withdraw")!;
        bool att = b.Attacker.HouseId == mine.Id;
        Assert.Equal(att ? "attacker" : "defender", b.Withdrew);
        var rec = w.Battles.Last();
        Assert.Equal(foe.Id, rec.WinnerId);
        Assert.Equal(att ? "attacker" : "defender", rec.Withdrew);
        int lost = att ? r.AttackerLost : r.DefenderLost;
        Assert.Equal(lost, rec.LostBy(mine.Id) - rec.Scattered);
        Assert.Single(rec.Rounds);
        Assert.Contains(rec.Notes, n => n.Contains("withdrew after round 1"));
        // what was left of the line fell back, or with no port to run to scattered
        var left = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id == ours.Id).ToList();
        Assert.True(left.Count == 0 ? rec.Scattered > 0 || lost == hulls : left[0].Moving || rec.Sheltered.Length > 0);   // or, with no other port in reach, sheltered over its own world (round 2, G-10)
        // the withdrawing side takes half of the blow it would have taken
        Assert.Equal(0.5, BattleTactics.Card("withdraw").Takes);
    }

    [Fact]
    public void ACommander_FallsTheMoreLikely_TheHarderTheSideIsHit_AndAtTheFront_AndTheSideFightsWeakerAfter()
    {
        // the same battle many times over, by other seeds: our admiral in the line, then at the front; and our side outnumbered, then not
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea(ourHulls: 3, theirHulls: 9);
        var b = w.Joined.Single(); var adm = w.Char(ours.AdmiralId)!;
        // counted against the hulls the side lost: at the front the fleet fights a tenth harder and loses fewer hulls (the Old Lion, who
        // commands his own fleet since round 1, J-09, loses 0.39 a battle at the front against 0.66 in the line), so the rule is a fall the more
        // likely for each hull lost, not more falls whatever is lost
        int lostIn = 0;
        int Falls(bool front, int hulls)
        {
            if (front) adm.Flags.Add(FleetSystem.FrontFlag); else adm.Flags.Remove(FleetSystem.FrontFlag);
            ours.Strength = hulls; int n = 0; lostIn = 0;
            for (ulong seed = 1; seed <= 600; seed++)
            {
                var again = tc.Fleets.Engage(w, b.SystemId, b.Attacker.HouseId, b.Defender.HouseId, seed * 104729);
                var me = again.Side(mine.Id); Assert.Equal(adm.Id, me.CommanderId); Assert.Equal(front ? "front" : "", me.Style);
                tc.Fleets.FightOutAlone(again, w); lostIn += me.Lost;
                if (me.FallenId.Length == 0) continue;
                n++; Assert.True(me.Command < 1.0);   // the side fights the rest at what the one who takes over is worth against the fallen
                var at = again.Rounds.First(r => r.Fell.Length > 0); Assert.Contains(adm.Name, at.Fell);
            }
            return n;
        }
        int line = Falls(false, 3); int lineLost = lostIn; int front = Falls(true, 3); int frontLost = lostIn; int even = Falls(false, 9);
        _out.WriteLine($"fell in 600 battles: outnumbered three to one, in the line {line} ({lineLost} hulls lost), at the front {front} ({frontLost} hulls lost); at even odds, in the line {even}");
        Assert.True(line > 0); Assert.True(front / (double)Math.Max(1, frontLost) > line / (double)Math.Max(1, lineLost)); Assert.True(line > even);
    }

    [Fact]
    public void TheRead_IsHonest_OfTheReadsThatSay6In10_SixComeTrue()
    {
        var rng = new SplitMix64Rng(99); var said = new int[11]; var came = new int[11];
        var hands = new[] { new[] { "press", "line", "skirmish", "withdraw" }, new[] { "press", "skirmish", "boarding", "withdraw" }, new[] { "press", "line", "torpedoes", "withdraw" } };
        for (int i = 0; i < 60000; i++)
        {
            var hand = hands[rng.NextInt(0, hands.Length)];
            var lean = hand.Select(t => (t, t == "withdraw" ? 0.0 : 1.0 + rng.NextInt(0, 4))).ToList();
            double r = 0.05 + 0.85 * rng.NextDouble();
            var (shown, inTen, truth) = FleetSystem.Read(lean, r, (ulong)i * 2654435761UL, 1 + rng.NextInt(0, 3), rng.NextDouble() < 0.5);
            said[inTen]++; if (shown == truth) came[inTen]++;
        }
        for (int k = 2; k <= 9; k++)
        {
            if (said[k] < 500) continue;
            double rate = came[k] / (double)said[k];
            _out.WriteLine($"about {k} in 10: said {said[k]}, came true {100 * rate:0}%");
            Assert.InRange(rate, k / 10.0 - 0.07, k / 10.0 + 0.07);
        }
    }

    [Fact]
    public void TheRead_IsWorthHaving_ThePlayerWhoAnswersIt_WinsAnEvenFightMoreOften_TheTruerTheMore()
    {
        // a player who plays the card that beats the read (or the press, where that card is spent) against the same admiral at even odds;
        // the admiral playing for the player is the coin the read is measured against (docs/MILITARY.md, "A battle in three rounds")
        var fs = Plain(); string[] docs = { "line", "press", "skirmish" };
        double Wins(double? reliability)
        {
            int won = 0, n = 4000; var rng = new SplitMix64Rng(0xBEEFUL);
            for (int i = 0; i < n; i++)
            {
                var b = fs.Sample(8, 1, 8, 1, docs[rng.NextInt(0, 3)], docs[rng.NextInt(0, 3)], (ulong)(rng.NextDouble() * 9007199254740992.0));
                if (reliability is not { } r) fs.FightOutAlone(b);
                else while (!b.Over)
                {
                    var (shown, _, _) = FleetSystem.Read(fs.Leanings(null, b, attacker: false), r, b.Seed, b.Rounds.Count + 1, viewerAttacks: true);
                    var hand = fs.Hand(null, b.Attacker); string beat = BattleTactics.Counter(shown);
                    fs.SampleRound(b, hand.Contains(beat) ? beat : "press");
                }
                if (FleetSystem.WinnerOf(b) == "a") won++;
            }
            return won / (double)n;
        }
        double admiral = Wins(null), poor = Wins(0.2), fair = Wins(0.5), good = Wins(0.9), perfect = Wins(1.0);
        _out.WriteLine($"an even fight won: left to the admiral {100 * admiral:0}%, answering a read true {100 * 0.2:0}% {100 * poor:0}%, 50% {100 * fair:0}%, 90% {100 * good:0}%, always {100 * perfect:0}%");
        Assert.InRange(admiral, 0.25, 0.55);   // about a coin: the player here attacks; a tie in what is left goes to the holder, and with damage carried on the next hull (round 1, D-02) a tie is rare
        Assert.True(good > admiral + 0.1, $"{good} against {admiral}");
        Assert.True(poor < fair && fair < good && good <= perfect + 0.01);
    }

    [Fact]
    public void TheRead_IsTruer_WithBetterIntelAndABetterAdmiral()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea();
        var b = w.Joined.Single(); var fs = tc.Fleets;
        b.Side(mine.Id).Tactics = 2; b.Other(mine.Id).Tactics = 2; double even = fs.Reliability(w, b, mine.Id);
        b.Side(mine.Id).Tactics = 6; double better = fs.Reliability(w, b, mine.Id);
        Assert.True(better > even + 0.2);
        var why = new List<string>(); fs.Reliability(w, b, mine.Id, why);
        Assert.Contains(why, s => s.Contains("tactics (6) against theirs (2)"));
        foreach (var id in w.Fleets.Values.Where(f => f.OwnerId == foe.Id).Select(f => f.Id)) w.Intel.Remove(id);
        var read = fs.ReadOf(w, b, mine.Id);
        // "favours" only of a settled habit: the likeliest card at 4 in 10 or more (round 2, G-06); else "no settled habit"
        const string card = "(the press|the line|skirmish|boarding|torpedoes|withdrawing)";
        Assert.Matches($@"^(Their (admiral favours|captains favour) {card} \(about \d+ in 10\)|Their (admiral has|captains have) no settled habit: ({card} at most|perhaps {card}), about \d+ in 10|Their (admiral looks|captains look) set on {card} this round \(about \d+ in 10\), though it is not their habit)$", read.Says);
        Assert.Equal(b.Other(mine.Id).Unled, read.Says.StartsWith("Their captains "));   // a side with no admiral is read as its captains (round 1, D-08)
    }

    [Fact]
    public void AJoinedBattle_IsAQuestionAndAnAlert_ItsFleetsStay_AndNoSiegeMoves()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea();
        var b = w.Joined.Single();
        Assert.Equal(mine.Id, b.HandOf);
        var q = Assert.Single(tc.Questions, x => x.Question!.Kind == Questions.Battle).Question!;
        Assert.Equal("battle:" + b.Id, q.Go); Assert.Equal("Fight it yourself, in the battle window", q.GoSays);
        Assert.Equal("Left unfought, it waits through the turn of the year, the fleets holding where they lie; left a second year, the captains fight it.", q.Lapse);   // round 2, G-03
        Assert.IsType<LeaveToAdmiralCommand>(Assert.Single(q.Answers).Command);
        var m = CourtProjection.Build(tc, Content);
        var alerts = Alerts.For(w, Content, m, tc.Progression);
        Assert.Contains(alerts, a => a.Go == "battle:" + b.Id && a.Text == $"Battle at {b.Place}: your fleet and {foe.Name}'s are joined");
        Assert.DoesNotContain(alerts, a => a.Text.StartsWith($"Battle at {b.Place} at the turn's end"));   // nor the alert of a battle still to come there
        Assert.DoesNotContain(m.Military!.Brief, x => x.SystemId == b.SystemId);   // not "about to be joined": it is
        // the fleets cannot be ordered away
        var ctx = new CommandContext(w, WorldBuilder.RngFor(w));
        var to = w.Galaxy!.Neighbors(ours.SystemId).First();
        var move = new MoveFleetCommand(mine.Id == w.Protagonist!.HouseId ? w.ProtagonistId : "", ours.Id, to, Content.Fleets);
        Assert.False(move.CanExecute(ctx)); Assert.Contains("battle joined", move.Refusal(ctx));
        Assert.Contains("battle joined", new LayUpFleetCommand(w.ProtagonistId, ours.Id, true, tc.Fleets).Refusal(ctx) ?? "battle joined");
        // no siege moves in the system while it is joined
        var holding = w.Holdings.Values.FirstOrDefault(h => h.SystemId == b.SystemId);
        if (holding != null)
        {
            w.Sieges[holding.Id] = new Siege { HoldingId = holding.Id, BesiegerId = holding.OwnerId == mine.Id ? foe.Id : mine.Id, Turns = 1, Required = 5 };
            tc.Fleets.ResolveConquests(w);
            Assert.Equal(1, w.Sieges[holding.Id].Turns);
        }
        // the answer: the admiral fights it out at once
        Assert.True(tc.Answer(tc.Questions.Single(x => x.Question!.Kind == Questions.Battle), "leave"));
        Assert.Empty(w.Joined);
        Assert.DoesNotContain(tc.Questions, x => x.Question!.Kind == Questions.Battle && !x.Resolved);
        var rec = w.Battles.Last(); Assert.True(rec.Rounds.Count is >= 1 and <= 3);
    }

    [Fact]
    public void ARoundPlayed_IsFinal_AndTheSameAfterAReload()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea();
        var b = w.Joined.Single();
        string json = tc.SaveMidYear();
        var read = tc.Fleets.ReadOf(w, b, mine.Id);
        var cmd = new PlayTacticCommand(w.ProtagonistId, b.Id, "line", tc.Fleets);
        Assert.True(tc.Executor.TryExecute(cmd, new CommandContext(w, WorldBuilder.RngFor(w))));
        var r1 = cmd.Round!;
        // the same world loaded again plays the same round, with the same read before it
        var w2 = SaveSystem.Deserialize(json); var tc2 = new TurnController(w2, Content); tc2.Resume();
        var b2 = w2.Joined.Single();
        Assert.Equal(read.Says, tc2.Fleets.ReadOf(w2, b2, mine.Id).Says);
        var cmd2 = new PlayTacticCommand(w2.ProtagonistId, b2.Id, "line", tc2.Fleets);
        Assert.True(tc2.Executor.TryExecute(cmd2, new CommandContext(w2, WorldBuilder.RngFor(w2))));
        var r2 = cmd2.Round!;
        Assert.Equal((r1.AttackerTactic, r1.DefenderTactic, r1.AttackerLost, r1.DefenderLost, r1.AttackerDice, r1.DefenderDice, r1.Edge), (r2.AttackerTactic, r2.DefenderTactic, r2.AttackerLost, r2.DefenderLost, r2.AttackerDice, r2.DefenderDice, r2.Edge));
    }

    [Fact]
    public void ABattleUnfought_IsFoughtByTheAdmiral_AtTheYearsEnd_AndItsReportsComeAsTheNextYearOpens()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea();
        var b = w.Joined.Single();
        // since round 2 (G-03: "fought for me as the year turned, though I chose Fight them yourself") a hand battle left unfought waits through
        // the turn of the year once, and the admiral fights it as the next year ends: the rest of this is as it was, a year on
        tc.EndTurn(); Assert.True(Assert.Single(w.Joined).Carried); tc.BeginTurn();
        int turn = w.Turn;
        tc.EndTurn();
        Assert.Empty(w.Joined);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(turn + 1, rec.Turn); Assert.Equal(turn, rec.Year);   // the year it was fought in
        Assert.True(rec.Rounds.Count >= 1);
        Assert.Contains(w.History, h => h.Text.StartsWith("The rounds at " + b.Place) && h.Turn == turn);
        string flag = rec.WinnerId == mine.Id ? "battle_won" : "battle_lost";
        Assert.True(w.HasFlag(flag));
        tc.BeginTurn();
        Assert.True(w.HasFlag(flag));   // held through the year's turn, for its reports
        Assert.Contains(Alerts.For(w, Content, CourtProjection.Build(tc, Content), tc.Progression), a => a.Text.Contains("the battle of " + b.Place));
    }

    [Fact]
    public void OtherBattles_AreFoughtAtOnce_OnTheSameRounds_WithALogByRounds()
    {
        var (w, tc, mine, foe, ours, theirs) = JoinedAtSea(hand: false);
        Assert.Empty(w.Joined);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(w.Turn, rec.Turn);
        Assert.InRange(rec.Rounds.Count, 1, 3);
        Assert.True(rec.Chance is >= 1 and <= 99);
        // the rounds' losses, and the burning hull the side that gave way could not get away with (round 2, G-08)
        int burning(string side) => rec.LeftBehind.Length > 0 && rec.WinnerId != side ? 1 : 0;
        Assert.Equal(rec.AttackerLost, rec.Rounds.Sum(r => r.AttackerLost) + burning(rec.AttackerId));
        Assert.Equal(rec.DefenderLost, rec.Rounds.Sum(r => r.DefenderLost) + burning(rec.DefenderId));
        var log = w.History.Last(h => h.Text.StartsWith("The rounds at ")).Text;
        Assert.Contains("1: ", log); Assert.Matches(@"(no hull lost|lost \d+ hulls?)", log); Assert.DoesNotContain("—", log);
    }

    [Fact]
    public void TheStaffsOdds_AreTheBattlesChance_AndTheSameFromEitherSide()
    {
        for (double r = 0.2; r < 5; r += 0.07)
        {
            Assert.Equal(100, FleetSystem.ChanceOf(r, 1) + FleetSystem.ChanceOf(1, r));
            Assert.InRange(FleetSystem.ChanceOf(r, 1), 1, 99);
        }
        Assert.Equal(50, FleetSystem.ChanceOf(3, 3));
        // two to one is about 94 since round 2 widened the dice and the edge (G-02); it was 97 or more
        Assert.True(FleetSystem.ChanceOf(1.2, 1) > 55); Assert.True(FleetSystem.ChanceOf(2, 1) >= 90); Assert.True(FleetSystem.ChanceOf(1.25, 1) <= 72);
        for (double r = 1; r < 4; r += 0.05) Assert.True(FleetSystem.ChanceOf(r + 0.05, 1) >= FleetSystem.ChanceOf(r, 1));
        _out.WriteLine(string.Join(", ", new[] { 1.1, 1.2, 1.3, 1.5, 2.0, 3.0 }.Select(x => $"{x}:1 {FleetSystem.ChanceOf(x, 1)}")));
    }

    /// <summary>The player's house at war with another, a fleet of each in the same system, the battle joined (or fought, with
    /// <paramref name="hand"/> off). Their admirals are given, and the hulls when asked.</summary>
    private static (World w, TurnController tc, House mine, House foe, Fleet ours, Fleet theirs) JoinedAtSea(bool hand = true, int seed = 7, ulong battleSeed = 0, int ourHulls = 0, int theirHulls = 0, string style = "")
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); tc.Fleets.HandBattles = hand;
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Joined.Clear();
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.Moving && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var theirs = w.Fleets.Values.Where(f => f.OwnerId != mine.Id && !World.Outsider(f.OwnerId) && !w.Foreign(f.OwnerId) && w.House(f.OwnerId) != null && !f.IsAway && f.SystemId != ours.SystemId)
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var foe = w.House(theirs.OwnerId)!;
        if (ourHulls > 0) { ours.Ships.Clear(); ours.Strength = ourHulls; }
        if (theirHulls > 0) { theirs.Ships.Clear(); theirs.Strength = theirHulls; }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != ours.Id && f.SystemId == ours.SystemId)) f.SystemId = w.Galaxy!.Neighbors(ours.SystemId).First();
        theirs.SystemId = ours.SystemId; theirs.DestinationId = ""; theirs.Eta = 0; theirs.Voyage = 0;
        var adm = w.Char(ours.AdmiralId) ?? me; ours.AdmiralId = adm.Id;
        adm.Flags.Remove(FleetSystem.FrontFlag); adm.Flags.Remove(FleetSystem.FlagFlag); if (style == "front") adm.Flags.Add(FleetSystem.FrontFlag);
        tc.Fleets.DeclareWar(w, mine.Id, foe.Id);
        foreach (var war in w.Wars.Where(x => !x.Between(mine.Id, foe.Id)).ToList()) w.Wars.Remove(war);   // this battle and no other
        tc.Fleets.ResolveBattles(w, battleSeed == 0 ? WorldBuilder.RngFor(w) : new SplitMix64Rng(battleSeed));
        return (w, tc, mine, foe, ours, theirs);
    }
}
