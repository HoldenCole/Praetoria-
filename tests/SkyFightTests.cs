using Praetoria.Core.Data;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Battles between fleets fought ship by ship (docs/MILITARY.md, "The fleet in hand").</summary>
public class SkyFightTests
{
    private static readonly ContentDatabase C = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private readonly ITestOutputHelper _out; public SkyFightTests(ITestOutputHelper o) => _out = o;

    private static SkyFight Of(string battle, ulong seed, int player = -1) { var s = SkyStage.By(C, C.Sky.Battles.First(b => b.Id == battle), seed, player); return s.Fleets.DrawFight(s.World, s.Battle, player < 0 ? "" : SkyStage.House(player)); }
    /// <summary>A field with nobody on it but those named: side, class, x, y, heading.</summary>
    private static SkyFight Field(params (int Side, string Class, double X, double Y, double Face)[] ships)
    {
        var f = new SkyFight { Id = "t", Seed = 5, Player = 0 }; int n = 0; foreach (var s in ships) f.Ships.Add(new SkyShip { Id = "s" + n, No = n++, Side = s.Side, Class = s.Class, Name = "Ship " + n, X = s.X, Y = s.Y, Face = s.Face, Worth = 4 });
        for (int k = 0; k < 2; k++) { f.Sides[k].Weight = Math.Max(1, f.Ships.Where(s => s.Side == k).Sum(s => s.Worth)); f.Sides[k].Tactics = 5; f.Sides[k].Captain = "Captain " + k; f.Sides[k].Name = "House " + k; f.Sides[k].Parties = 2; f.Sides[k].Spreads = 1; f.Sides[k].Flag = f.Ships.FirstOrDefault(s => s.Side == k)?.Id ?? ""; } return f;
    }

    [Fact]
    public void TheAdmirals_FightItAsTheStaffSaid()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(C.Sky.Battles, new ParallelOptions { MaxDegreeOfParallelism = 3 }, d =>
        {
            int won = 0, said = 0; double time = 0; const int N = 40; for (ulong k = 1; k <= N; k++) { var f = Of(d.Id, k * 7919); said = f.Chance; SkySystem.Finish(f); Assert.True(f.Over); time += f.Time; if (f.Winner == 0) won++; }
            int got = 100 * won / N; if (Math.Abs(got - said) > 24 || time / N is < 80 or > 420) bad.Add($"{d.Id}: said {said}, got {got}, {time / N:0} seconds");
        });
        Assert.Empty(bad);
    }

    [Fact]
    public void TheSameBattle_IsFoughtTheSameWay() { var a = Of("salt_gate", 99); var b = Of("salt_gate", 99); SkySystem.Finish(a); SkySystem.Finish(b); Assert.Equal(a.Time, b.Time); Assert.Equal(a.Events, b.Events); }

    [Fact]
    public void AShip_IsWorstHurtFromAstern_AndABigOneStrikesFromHerSide()
    {
        var f = Field((0, "cruiser", 0, 0, Math.PI / 2), (1, "cruiser", 40, 0, Math.PI)); var a = f.Ships[0]; var d = f.Ships[1]; double bow = SkySystem.Fire(f, a, d), end = SkySystem.Fire(f, d, a); Assert.True(end > 0); d.Face = 0; Assert.True(SkySystem.Fire(f, a, d) > bow * 2);
        a.Face = 0; double ahead = SkySystem.Fire(f, a, d); a.Face = Math.PI / 2; Assert.True(SkySystem.Fire(f, a, d) > ahead * 1.8); var c = Field((0, "corvette", 0, 0, 0), (1, "cruiser", 20, 0, 0)); double on = SkySystem.Fire(c, c.Ships[0], c.Ships[1]); c.Ships[0].Face = Math.PI; Assert.True(on > SkySystem.Fire(c, c.Ships[0], c.Ships[1]) * 3);
    }

    [Fact]
    public void Rocks_StopFire_AndShipsGoRoundThem()
    {
        var f = Field((0, "frigate", -50, 0, 0), (1, "cruiser", 200, 100, Math.PI)); f.Rocks.Add(new(0, 0, 18)); Assert.False(SkySystem.Clear(f, new(-30, 0), new(30, 0))); Assert.True(SkySystem.Clear(f, new(-30, 40), new(30, 40))); f.Sides[1].Mind = new SkyMind { Next = 999 };
        SkySystem.Sail(f, new[] { "s0" }, new SkyPoint[] { new(60, 0) }); double close = 99; for (int i = 0; i < 300; i++) { SkySystem.Tick(f); close = Math.Min(close, f.Ships[0].At.To(new(0, 0))); } Assert.True(close > 17, "she ran into it: " + close); Assert.True(f.Ships[0].X > 40, "she never got round");
    }

    [Fact]
    public void Orders_AreObeyed()
    {
        var f = Field((0, "corvette", -60, 0, 0), (0, "cruiser", -60, 40, 0), (1, "cruiser", 60, 0, Math.PI)); f.Sides[1].Mind = new SkyMind { Next = 999 }; Assert.Null(f.Ships[0].Target); SkySystem.Run(f, 3); Assert.Null(f.Ships[0].Target);   // nobody gives the player's orders for them
        SkySystem.Go(f, new[] { "s0", "s1" }, "s2"); SkySystem.Run(f, 8); Assert.True(f.Ships[0].X > -10); Assert.True(f.Ships[1].X > -20); SkySystem.Leave(f, new[] { "s0" }); SkySystem.Run(f, 60); Assert.True(f.Ships[0].Away); Assert.False(f.Ships[0].Sunk);
    }

    [Fact]
    public void ACrippledShip_IsTaken_AndASoundOneIsNot()
    {
        int taken = 0, thrown = 0; for (ulong k = 1; k <= 12; k++)
        {
            var f = Field((0, "cruiser", 0, 0, 0), (1, "frigate", 22, 0, 0), (1, "battleship", 220, 120, 0), (0, "battleship", -220, 120, 0)); f.Seed = k; f.Sides[1].Mind = new SkyMind { Next = 999 }; f.Ships[1].Hull = .3; f.Ships[1].Worth = 40; Assert.NotNull(SkySystem.BoardHer(f, new[] { "s0" }, "s1")); for (int i = 0; i < 700 && !f.Ships[1].Taken && f.Ships[0].Board; i++) SkySystem.Tick(f); if (f.Ships[1].Taken) taken++;
            var g = Field((0, "corvette", 0, 0, 0), (1, "battleship", 22, 0, 0), (0, "battleship", -220, 120, 0)); g.Seed = k; g.Sides[1].Mind = new SkyMind { Next = 999 }; g.Ships[0].Worth = 90; SkySystem.BoardHer(g, new[] { "s0" }, "s1"); for (int i = 0; i < 900 && !g.Events.Any(e => e.What == "repelled") && !g.Over; i++) SkySystem.Tick(g); if (!g.Ships[1].Taken) thrown++;
        }
        Assert.True(taken >= 10, $"{taken} of 12 cripples were taken"); Assert.True(thrown >= 10, $"{thrown} of 12 were thrown back");
    }

    [Fact]
    public void Torpedoes_AreShotDownByWhatIsSmall()
    {
        double Harm(bool screen) { double all = 0; for (ulong k = 1; k <= 20; k++) { var f = screen ? Field((0, "cruiser", -45, 0, 0), (1, "battleship", 45, 0, Math.PI / 2), (1, "corvette", 22, 8, Math.PI), (1, "corvette", 22, -8, Math.PI), (1, "corvette", 34, 0, Math.PI)) : Field((0, "cruiser", -45, 0, 0), (1, "battleship", 45, 0, Math.PI / 2)); f.Seed = k; Assert.True(SkySystem.Spread(f, "s0", "s1")); Assert.False(SkySystem.Spread(f, "s0", "s1")); SkySystem.Run(f, 6); all += f.Events.Count(e => e.What == "blast"); } return all; }
        double bare = Harm(false), kept = Harm(true); Assert.True(bare > 20, "hits " + bare); Assert.True(kept < bare * .85, $"{kept} with a screen, {bare} without");
    }

    [Fact]
    public void BreakingOff_LosesTheField_AndSavesTheShips()
    {
        var f = Of("salt_gate", 7, 0); SkySystem.Run(f, 40); SkySystem.BreakOff(f, 0); for (int i = 0; i < 1200 && !f.Over; i++) SkySystem.Tick(f); Assert.True(f.Over); Assert.Equal(1, f.Winner); Assert.Equal("off", f.Ended); Assert.True(f.Ships.Count(s => s.Side == 0 && !s.Sunk && !s.Taken) >= 6);
    }

    [Fact]
    public void WhatIsLeft_IsWrittenIntoTheBattle()
    {
        foreach (var d in C.Sky.Battles) for (ulong k = 1; k <= 4; k++)
        {
            var s = SkyStage.By(C, d, k * 31, 0); var f = s.Fleets.DrawFight(s.World, s.Battle, "side0"); Assert.Equal(0, f.Player); SkySystem.Finish(f); var report = s.Fleets.EndFight(s.World, s.Battle, f); Assert.NotNull(report); Assert.True(s.Done); var r = s.Result(); Assert.Equal(f.Winner, r.Winner); var rec = s.World.Battles[^1];
            for (int q = 0; q < 2; q++)
            {
                var gone = f.Ships.Where(x => x.Side == q && (x.Sunk || x.Taken)).Select(x => x.Name).ToHashSet(); int burnt = s.Battle.Side("side" + q).Abandoned; Assert.Equal(gone.Count + burnt, r.Lost[q].Count); Assert.True(gone.IsSubsetOf(r.Lost[q]));
                var took = f.Ships.Where(x => x.Side == q && x.Taken).Select(x => x.Name).ToHashSet(); Assert.True(rec.TakenNames("side" + q).All(took.Contains));
            }
            Assert.NotEmpty(rec.Rounds[0].Told); Assert.All(rec.Rounds[0].Told, t => { Assert.DoesNotContain("  ", t); Assert.DoesNotContain("you", t.Split(' ')); }); Assert.Contains(s.World.History, e => e.Text.Contains(rec.Rounds[0].Told[^1]));
        }
    }

    [Fact]
    public void Measure()
    {
        if (Environment.GetEnvironmentVariable("SKY_MEASURE") is not { } n) return; int N = int.Parse(n);
        var lines = new string[C.Sky.Battles.Count];
        Parallel.For(0, C.Sky.Battles.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            var d = C.Sky.Battles[i]; int won = 0, said = 0; double t = 0, la = 0, ld = 0; var ends = new Dictionary<string, int>(); int taken = 0, fate = 0;
            for (ulong k = 1; k <= (ulong)N; k++)
            {
                var s = SkyStage.By(C, d, k * 7919, -1); var f = s.Fleets.DrawFight(s.World, s.Battle, ""); said = f.Chance; if (k == 1) _out.WriteLine($"{d.Id} lean {FleetSystem.Lean(f):0.00} heart {f.Sides[0].Heart:0.00} {string.Join(" ", f.Ships.GroupBy(x => (x.Side, x.Class)).Select(g => $"{g.Key} {g.Count()}x{g.Average(x => x.Worth):0.0}"))} parties {f.Sides[0].Parties} {f.Sides[1].Parties} spreads {f.Sides[0].Spreads} {f.Sides[1].Spreads} bold {f.Sides[0].Bold} {f.Sides[1].Bold}"); SkySystem.Finish(f); if (f.Winner == 0) won++; t += f.Time; ends[f.Ended] = ends.GetValueOrDefault(f.Ended) + 1;
                double L(int q) => f.Ships.Where(x => x.Side == q && (x.Sunk || x.Taken)).Sum(x => x.Worth) / f.Sides[q].Weight; la += L(f.Winner); ld += L(1 - f.Winner); taken += f.Ships.Count(x => x.Taken); fate += f.Sides.Count(x => x.Fate.Length > 0);
            }
            lines[i] = $"{d.Id}: said {said}, got {100 * won / N}; {t / N:0} s; winner lost {100 * la / N:0}%, loser {100 * ld / N:0}%; taken {taken / (double)N:0.0}; struck {fate / (double)N:0.0}; {string.Join(" ", ends.Select(e => e.Key + e.Value))}";
        });
        foreach (var l in lines) _out.WriteLine(l);
    }

    /// <summary>Made-up lines on the field with nothing to even them, for the fit in tools (docs/MILITARY.md): a line a battle.</summary>
    [Fact]
    public void Sample()
    {
        if (Environment.GetEnvironmentVariable("SKY_SAMPLE") is not { } n) return; int N = int.Parse(n); var L = new string[N]; var cls = new[] { "corvette", "frigate", "cruiser", "carrier", "battleship" }; double[] worth = { 1, 2, 3.5, 5, 7 };
        double spread = double.Parse(Environment.GetEnvironmentVariable("SKY_HEART") ?? "0");
        Parallel.For(0, N, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            var rng = new SplitMix64Rng((ulong)i * 104729 + 17); var f = new SkyFight { Id = "s" + i, Seed = (ulong)i * 7919 + 3, Ground = i % 3 == 0 ? "belt" : i % 3 == 1 ? "giant" : "", Player = -1 }; if (f.Ground == "belt") f.Rocks = SkySystem.Belt(f.Seed); double total = 6 + rng.NextDouble() * 40; var made = new double[2, 5];
            for (int k = 0; k < 2; k++)
            {
                double want = total * (k == 0 ? 1 : .7 + .75 * rng.NextDouble()); var taste = Enumerable.Range(0, 5).Select(_ => rng.NextDouble() < .6 ? 0 : rng.NextDouble()).ToArray(); if (taste.Sum() == 0) taste[1] = 1; int m = 0; double q = 1;
                while (want > .6 && m < 20) { double r = rng.NextDouble() * taste.Sum(); int c = 0; while (c < 4 && (r -= taste[c]) > 0) c++; if (taste[c] == 0) continue; made[k, c] += worth[c]; want -= worth[c]; f.Ships.Add(new SkyShip { Id = (k == 0 ? "a" : "d") + m, No = m++, Side = k, Class = cls[c], Worth = worth[c] * q }); }
                f.Sides[k].Tactics = 1 + (int)(rng.NextDouble() * 9); f.Sides[k].Weight = f.Ships.Where(s => s.Side == k).Sum(s => s.Worth); f.Sides[k].Flag = (k == 0 ? "a" : "d") + "0"; f.Sides[k].Captain = "x"; f.Sides[k].Spreads = rng.NextDouble() < .3 ? 2 : 0; f.Sides[k].Parties = rng.NextDouble() < .5 ? Math.Clamp(1 + m / 7, 1, 3) : 0; f.Sides[k].Bold = rng.NextDouble() < .35; f.Sides[k].Heart = Math.Exp((k == 0 ? 1 : -1) * (rng.NextDouble() - .5) * spread);
            }
            int[] sp = { f.Sides[0].Spreads, f.Sides[1].Spreads }, pa = { f.Sides[0].Parties, f.Sides[1].Parties }; SkySystem.Form(f); SkySystem.Finish(f); L[i] = string.Join(",", Enumerable.Range(0, 2).SelectMany(k => Enumerable.Range(0, 5).Select(c => made[k, c])).Concat(new double[] { f.Sides[0].Tactics - f.Sides[1].Tactics, Math.Log(f.Sides[0].Heart / f.Sides[1].Heart), i % 3, f.Winner == 0 ? 1 : 0, f.Time, Math.Sign(sp[0]) - Math.Sign(sp[1]), pa[0] - pa[1], (f.Sides[0].Bold ? 1 : 0) - (f.Sides[1].Bold ? 1 : 0) }).Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
        });
        File.WriteAllLines(Environment.GetEnvironmentVariable("SKY_OUT")!, L);
    }
}
