using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Xunit;
using Xunit.Abstractions;
using GS = Praetoria.Core.Systems.GroundSystem;

namespace Praetoria.Tests;

/// <summary>The battle on the ground (docs/GROUND.md): what the rules do, and that no side and no habit has it won before it begins.</summary>
public class GroundTests
{
    private readonly ITestOutputHelper _out; public GroundTests(ITestOutputHelper o) => _out = o;
    private static readonly string[] Six = { "line", "assault", "line", "assault", "line", "guns" }, SixD = { "line", "line", "assault", "line", "guns", "assault", "line" };
    private delegate GroundPlan Player(GroundBattle b, int side, IRng rng);
    private static readonly Player Captain = (b, s, _) => GS.TheirPlan(b, s), Still = (_, _, _) => GroundPlan.Nothing;
    private static readonly GroundCatalog Cat = GroundCatalog.LoadFromDirectory(ContentLocator.FindContentDir());

    /// <summary>A fixed habit: everyone who can goes for one post after another, whatever is there.</summary>
    private static Player Rush(params int[] road) => (b, s, _) =>
    {
        int goal = road.Append(road[^1]).First(q => b.Holder[q] != s || q == road[^1]); var orders = new List<GroundOrder>();
        foreach (var c in b.Companies.Where(c => c.Alive && c.Side == s && c.Kind != GS.Guns))
        {
            int to = GS.Beside(b, c.At, goal) ? goal : GS.RoadsOf(b.Kind)[c.At].Where(q => GS.Beside(b, q, goal)).Append(-1).First(); if (to < 0 || c.At == goal) continue;
            orders.Add(new(c.Id, GS.Go, to)); if (GS.PlanRefusal(b, s, new GroundPlan(orders)) != null) orders.RemoveAt(orders.Count - 1);
        }
        return new GroundPlan(orders);
    };
    private static GroundBattle New(int k, bool sky = true, int ta = 4, int td = 4, string kind = "city") => GS.Draw("t" + k, (ulong)(k * 7919 + 11), kind, Six, SixD, new GroundSide { Tactics = ta, SkyStrike = sky }, new GroundSide { Tactics = td });
    private static (double Won, double Rounds) Fight(int n, Func<int, GroundBattle> make, Player a, Player d) { var x = Fought(n, make, a, d); return (x.Count(b => b.Winner == 0) / (double)n, x.Average(b => b.Rounds.Count)); }
    private static GroundBattle[] Fought(int n, Func<int, GroundBattle> make, Player a, Player d)
    {
        var all = new GroundBattle[n];
        Parallel.For(0, n, k => { var b = make(k); var ra = new SplitMix64Rng((ulong)k + 1); var rd = new SplitMix64Rng((ulong)k + 100001); while (!b.Over) GS.Play(b, a(b, 0, ra), d(b, 1, rd)); all[k] = b; });
        return all;
    }

    [Fact]
    public void TheWrittenBattles_AreOpen_WhicheverSideIsTaken()
    {
        Assert.True(Cat.Battles.Count >= 4); var open = new List<(string Id, double Won, int Said, double Rounds)>();
        foreach (var d in Cat.Battles)
        {
            var fought = Fought(240, k => d.Start(0, (ulong)(k * 104729 + 3)), Captain, Captain); double won = fought.Count(b => b.Winner == 0) / 240.0, rounds = fought.Average(b => b.Rounds.Count);
            _out.WriteLine($"{d.Id}: attacker {won:0.00}, {rounds:0.0} rounds, said {d.Chance}; ended by {string.Join(", ", fought.GroupBy(b => b.Ended + (b.Winner == 0 ? "+" : "-")).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count() * 100 / 240))}; captains taken {fought.Sum(b => b.Sides.Count(x => x.Fate == "taken"))}, killed or hit {fought.Sum(b => b.Sides.Count(x => x.Fate is "killed" or "hit"))}"); open.Add((d.Id, won, d.Chance, rounds));
            Assert.Equal(Praetoria.Core.Systems.GroundMaps.Of(d.World).Posts, d.Posts.Count); Assert.Equal(d.Posts.Count, d.Posts.Distinct().Count());
            foreach (var s in new[] { d.Attacker, d.Defender }) { Assert.All(s.Companies, c => Assert.Contains(c.Kind, new[] { "line", "assault", "guns" })); Assert.Contains(s.Sex, new[] { "male", "female" }); }
            Assert.Equal(d.Attacker.Companies.Count + d.Defender.Companies.Count, d.Attacker.Companies.Concat(d.Defender.Companies).Select(c => c.Name).Distinct().Count());
        }
        Assert.All(open, x => { Assert.InRange(x.Won, 0.3, 0.7); Assert.InRange(x.Said / 100.0, x.Won - 0.1, x.Won + 0.1); Assert.InRange(x.Rounds, 4, 7); });
    }

    [Fact]
    public void TheSkyHelps_SkillHelps_AndNoHabitWins()
    {
        double Say(string what, (double Won, double Rounds) x) { _out.WriteLine($"{what}: attacker {x.Won:0.00}, {x.Rounds:0.0} rounds"); return x.Won; }
        double plain = Say("no sky", Fight(400, k => New(k, false), Captain, Captain)), sky = Say("the sky", Fight(400, k => New(k), Captain, Captain));
        Assert.InRange(plain, 0.25, 0.6); Assert.InRange(sky, plain + 0.05, 0.75);
        Assert.True(Say("skill 8 on 2", Fight(200, k => New(k, false, 8, 2), Captain, Captain)) > plain + 0.08); Assert.True(Say("skill 2 on 8", Fight(200, k => New(k, false, 2, 8), Captain, Captain)) < plain - 0.12);
        Assert.True(Say("rush the left", Fight(200, k => New(k), Rush(1, 4, 5, 6), Captain)) < sky - 0.12); Assert.True(Say("rush the middle", Fight(400, k => New(k), Rush(3, 5, 6, 4), Captain)) < sky - 0.06);
        Assert.True(Say("the defender only holds", Fight(200, k => New(k, false), Captain, Still)) > plain + 0.15); Assert.True(Say("the defender rushes the field", Fight(200, k => New(k, false), Captain, Rush(3, 1, 0))) > plain + 0.15);
    }

    [Fact]
    public void TheSameOrders_GiveTheSameBattle_AndTheirPlanMayBeAskedTwice()
    {
        string Run() { var b = New(5); while (!b.Over) { var t = GS.TheirPlan(b, 1); Assert.Equal(t.Orders, GS.TheirPlan(b, 1).Orders); GS.SignsOf(b, 0); GS.Play(b, GS.TheirPlan(b, 0), t); } return string.Join(";", b.Rounds.SelectMany(r => r.Acts).Select(a => $"{a.What}{a.Side}{a.Post}{a.CostA}/{a.CostD}")) + b.Winner; }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void OrdersThatCannotBeGiven_AreRefused()
    {
        var b = New(1); string? No(params GroundOrder[] o) => GS.PlanRefusal(b, 0, new GroundPlan(o.ToList()));
        Assert.Null(No(new GroundOrder("a0", GS.Go, 1))); Assert.NotNull(No(new GroundOrder("a0", GS.Go, 4))); Assert.NotNull(No(new GroundOrder("d0", GS.Go, 0))); Assert.NotNull(No(new GroundOrder("a0", GS.Strike, 1))); Assert.Null(No(new GroundOrder("a5", GS.Strike, 1)));
        Assert.NotNull(No(new("a0", GS.Go, 1), new("a1", GS.Go, 1), new("a2", GS.Go, 2), new("a3", GS.Go, 2))); Assert.NotNull(No(new("a0", GS.Go, 1), new("a0", GS.Go, 2)));
        Assert.NotNull(GS.PlanRefusal(b, 0, new GroundPlan(new List<GroundOrder>(), 5))); Assert.NotNull(GS.PlanRefusal(b, 1, new GroundPlan(new List<GroundOrder>(), -1, 0)));
    }

    [Fact]
    public void TwoWhoMeetOnARoad_FightThere_AndOneGoesHome()
    {
        var b = New(3, false); GS.Play(b, new GroundPlan(new() { new("a0", GS.Go, 1), new("a1", GS.Go, 1), new("a2", GS.Go, 1) }), new GroundPlan(new() { new("d0", GS.Go, 0) }));
        var meet = Assert.Single(b.Rounds[0].Acts, a => a.What == "meet"); Assert.Equal(0, meet.Side); Assert.Equal(0, b.Holder[1]); Assert.Equal(1, b.Companies.First(c => c.Id == "a0").At);
    }

    [Fact]
    public void ACompanyWithNoRoadLeft_LaysDownItsArms_AndTheGroundWearsTheWill()
    {
        var b = New(4, false); foreach (var c in b.Companies.Where(c => c.Side == 1 && c.Id != "d0")) c.Men = 0;
        b.Holder = new[] { 0, 1, 0, 0, 0, 0, 0 }; b.Companies.First(c => c.Id == "a3").At = 3; b.Companies.First(c => c.Id == "a4").At = 2;
        GS.Play(b, new GroundPlan(new() { new("a0", GS.Go, 1), new("a1", GS.Go, 1), new("a2", GS.Go, 1) }), GroundPlan.Nothing);
        Assert.Contains(b.Rounds[0].Acts, a => a.What == "lost" && a.Side == 1); Assert.Equal(0, b.Winner); Assert.Equal("none", b.Ended); Assert.Equal(16, b.Rounds[0].WillForGround[1]);
    }

    [Fact]
    public void BothPostsBeforeTheCitadel_OpenIt_AndACaptainAloneMayBeTaken()
    {
        int taken = 0; for (int k = 0; k < 40; k++)
        {
            var b = New(k, false); foreach (var c in b.Companies.Where(c => c.Side == 1)) { if (c.Id == "d0") c.At = 4; else c.Men = 0; }
            b.Sides[1].CaptainAt = 5; b.Holder = new[] { 0, 0, 0, 0, 1, 1, 0 }; b.Companies.First(c => c.Id == "a0").At = 6;
            var r = GS.Play(b, new GroundPlan(new() { new("a0", GS.Go, 5) }), GroundPlan.Nothing); Assert.Equal((0, "citadel"), (b.Winner, b.Ended)); if (b.Sides[1].Fate == "taken") taken++; else Assert.Contains(r.Acts, a => a.What == "away" && a.Post == 4);
        }
        Assert.InRange(taken, 8, 32);
    }

    [Fact]
    public void GunsThatCannotFire_SayWhy_AndTheLandingFieldAlwaysHasRoom()
    {
        var b = New(2, false); foreach (var c in b.Companies.Where(c => c.Side == 1 && c.At == 1)) c.Men = 0; b.Holder[1] = 1;
        var r = GS.Play(b, new GroundPlan(new() { new("a5", GS.Strike, 1) }), GroundPlan.Nothing); var idle = Assert.Single(r.Acts, a => a.What == "idle"); Assert.Contains("found nobody", GroundProse.Line(b, idle, Cat.Battles[0].Posts)); Assert.Equal(-1, b.Companies.First(c => c.Id == "a5").Laid);
        for (int k = 0; k < 30; k++) { var x = New(k, false); foreach (var c in x.Companies.Where(c => c.Side == 1 && c.At == 5)) c.At = 1; var y = GS.Play(x, new GroundPlan(new() { new("a0", GS.Go, 1) }), GroundPlan.Nothing); Assert.DoesNotContain(y.Acts, a => a.What == "lost" && a.Yes && a.Side == 0); }
    }

    [Fact]
    public void EveryWorldHasItsOwnRoads_AndEveryPostIsReached()
    {
        var all = new[] { "city", "forge", "farm", "ice" }; Assert.Equal(4, all.Select(k => string.Join("|", GS.RoadsOf(k).Select(r => string.Join(",", r)))).Distinct().Count()); Assert.Equal(4, all.Select(GroundProse.World).Distinct().Count());
        foreach (var k in all)
        {
            var m = Praetoria.Core.Systems.GroundMaps.Of(k); var seen = new HashSet<int> { 0 }; for (int i = 0; i < m.Posts; i++) foreach (int q in seen.ToList()) seen.UnionWith(m.Roads[q]); Assert.Equal(m.Posts, seen.Count); for (int a = 0; a < m.Posts; a++) foreach (int z in m.Roads[a]) Assert.Contains(a, m.Roads[z]);
            for (int a = 0; a < m.Posts; a++) for (int z = 0; z < a; z++) Assert.True(Math.Abs(m.At[a].X - m.At[z].X) > 17 || Math.Abs(m.At[a].Y - m.At[z].Y) > 12, $"{k}: {a} and {z} would stand in one another");
            Assert.DoesNotContain(m.Gates.Left, m.Front); Assert.DoesNotContain(m.Gates.Right, m.Front);
        }
    }

    [Fact]
    public void TheChanceOfHolding_IsTheChanceThereIs()
    {
        double said = 0, held = 0; int n = 0;
        for (int k = 0; k < 60; k++)
        {
            var b = New(k, false); b.Companies.First(c => c.Id == "d2").At = 1; if (GS.HoldAt(b, 1, GroundPlan.Nothing, 1) is not { } p) continue;
            for (int t = 0; t < 20; t++) { var c = GS.Copy(b, (ulong)(k * 100 + t)); var r = GS.Play(c, GS.WorstAt(b, 1, 1), GroundPlan.Nothing); said += p; held += c.Holder[1] == 1 ? 100 : 0; n++; }
        }
        _out.WriteLine($"holding: said {said / n:0}, held {held / n:0} of {n}"); Assert.True(n > 600); Assert.InRange(held / n, said / n - 8, said / n + 8);
    }

    [Fact]
    public void NobodyIsThrownBackByTheDead_AndACaptainNeedsARoad()
    {
        var (c1, c2) = (0, 0);
        for (int k = 0; k < 240; k++)
        {
            var b = New(k, false, kind: new[] { "city", "forge", "farm", "ice" }[k % 4]); while (!b.Over)
            {
                var was = b.Sides.Select(s => s.CaptainAt).ToArray(); var plans = new[] { GS.TheirPlan(b, 0), GS.TheirPlan(b, 1) }; var r = GS.Play(b, plans[0], plans[1]);
                foreach (var f in r.Acts.Where(a => a.What == "fight")) { int won = f.Yes ? f.Side : 1 - f.Side; bool Lives(int s) => f.Left.Any(x => f.Companies.Contains(x.Key) && b.Companies.First(c => c.Id == x.Key).Side == s && x.Value > 0); if (Lives(1 - won)) { c1++; Assert.True(Lives(won)); } }
                for (int s = 0; s < 2; s++) if (plans[s].Captain < 0 && !b.Sides[s].Fallen && b.Sides[s].CaptainAt != was[s]) { c2++; Assert.True(GS.Beside(b, was[s], b.Sides[s].CaptainAt)); }
            }
        }
        Assert.True(c1 > 50 && c2 > 5, $"{c1} {c2}");
    }

    [Fact]
    public void EveryCaptainHasWords_AndLastWords()
    {
        foreach (var v in Cat.Battles.SelectMany(b => new[] { b.Attacker.Voice, b.Defender.Voice })) { Assert.True(v.Took.Count >= 2 && v.Lost.Count >= 2); Assert.All(v.Took.Concat(v.Lost).Concat(new[] { v.Low, v.Won, v.Fell, v.Last }), l => Assert.True(l.Length > 10)); }
    }

    [Fact]
    public void WhatTheScoutsSay_IsWorthWhatItSays()
    {
        foreach (int viewer in new[] { 0, 1 })
        {
            var said = new Dictionary<int, (int N, int Left)>();
            Parallel.For(0, 100, k => { var b = New(k, false); while (!b.Over) { var foe = GS.TheirPlan(b, 1 - viewer); foreach (var s in GS.SignsOf(b, viewer)) { bool left = foe.Orders.Any(x => x.Act == GS.Go && b.Companies.First(c => c.Id == x.Company).At == s.Post); lock (said) { var (n, l) = said.GetValueOrDefault(s.InTen); said[s.InTen] = (n + 1, l + (left ? 1 : 0)); } }
                var mine = GS.TheirPlan(b, viewer); GS.Play(b, viewer == 0 ? mine : foe, viewer == 0 ? foe : mine); } });
            foreach (var (ten, (n, l)) in said) { _out.WriteLine($"seen by {viewer}: said {ten} in 10, and {l * 100 / n} in 100 of {n} left"); Assert.InRange(l / (double)n, ten / 10.0 - 0.13, ten / 10.0 + 0.13); }
        }
    }

    [Fact]
    public void TheChanceShown_IsTheChanceThereIs()
    {
        var plan = new GroundPlan(new() { new("a0", GS.Go, 1) }); int odds = GS.OddsAt(New(1, false), 0, plan, 1)!.Value, two = GS.OddsAt(New(1, false), 0, new GroundPlan(new() { new("a0", GS.Go, 1), new("a1", GS.Go, 1) }), 1)!.Value;
        int won = Enumerable.Range(0, 400).Count(k => { var b = New(k, false); GS.Play(b, new GroundPlan(new() { new("a0", GS.Go, 1), new("a1", GS.Go, 1) }), GroundPlan.Nothing); return b.Holder[1] == 0; });
        _out.WriteLine($"one {odds}, two {two}, won {won / 4.0}"); Assert.True(two > odds); Assert.InRange(won / 4.0, two - 8, two + 8);
    }

    [Fact]
    public void EveryRound_IsToldInPlainWords_FromBothSides()
    {
        foreach (var d in Cat.Battles) foreach (int me in new[] { 0, 1 }) for (int k = 0; k < 12; k++)
        {
            var b = d.Start(me, (ulong)(k * 31 + 5)); int[] before = { 100, 100 };
            while (!b.Over)
            {
                var r = GS.Play(b, GS.TheirPlan(b, 0), GS.TheirPlan(b, 1)); var lines = r.Acts.Select(a => GroundProse.Line(b, a, d.Posts, r.Acts)).Append(GroundProse.Will(b, r, before)).Where(l => l.Length > 0).ToList(); before = r.Will;
                Assert.All(lines, l => { Assert.True(char.IsUpper(l[0]), l); Assert.EndsWith(".", l); Assert.DoesNotContain("  ", l); Assert.DoesNotContain("—", l); Assert.DoesNotContain(" the The ", l); });
                if (k == 0 && me == 0 && d == Cat.Battles[0]) foreach (var l in lines) _out.WriteLine(l);
            }
            var end = GroundProse.Ending(b, d.Posts); Assert.EndsWith(".", end); if (k < 2) _out.WriteLine(end);
        }
    }
}
