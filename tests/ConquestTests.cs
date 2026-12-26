using Praetoria.Core.Rng;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;
using CS = Praetoria.Core.Systems.ConquestSystem;

namespace Praetoria.Tests;

/// <summary>A war by itself (docs/CONQUEST.md): it can be won from either side, its battles are open ones, the staff's odds are honest, and no habit beats thinking.</summary>
public class ConquestTests
{
    private readonly ITestOutputHelper _out; public ConquestTests(ITestOutputHelper o) => _out = o;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root());
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "conquest"))) d = d.Parent; return Path.Combine(d!.FullName, "content"); }
    private static CS Of(string war) => new(Content, Content.Conquest.Def(war)!);

    private sealed record Tale(ConquestWar War, List<(string Stage, int Chance, bool Won)> Fights);
    private delegate bool Habit(CS r, ConquestWar c, int side);
    /// <summary>A whole war fought out by the enemy's own mind on both sides, or by a habit on one of them. Ground battles are drawn by the staff's odds unless they are to be fought.</summary>
    private static Tale Play(string war, ulong seed, int side = -1, Habit? habit = null, bool fought = false)
    {
        var r = Of(war); var c = r.Begin(-1, seed); var fights = new List<(string, int, bool)>(); int guard = 0;
        while (!c.Over && guard++ < 400)
        {
            if (c.Fight is { Stage: "sky" or "ground" } x) { int by = x.By; string stage = x.Stage; int before = c.Log.Count, chance = x.Chance; if (stage == "ground" && !fought) Quick(r, c); else r.LeaveIt(c); var e = c.Log.Skip(before).First(l => l.Kind is "sky" or "ground" or "held"); fights.Add((stage, chance, e.Good == by)); continue; }
            bool done = c.Turn == side && habit != null ? habit(r, c, side) : new ConquestMind(r, c, c.Turn).Act(); if (done && c.Fight == null) r.EndTurn(c);
        }
        Assert.True(c.Over); return new(c, fights);
    }
    /// <summary>A ground battle settled by the odds, with the losses such a battle has: some hundreds of wars in a minute.</summary>
    private static void Quick(CS r, ConquestWar c)
    {
        var x = c.Fight!; var b = r.Draw(c, -1); var rng = new Praetoria.Core.Rng.SplitMix64Rng(x.Seed ^ 5); b.Winner = rng.NextDouble() * 100 < x.Chance ? 0 : 1; b.Ended = "will"; b.Time = 230;
        foreach (var k in b.Companies) { double left = k.Side == b.Winner ? .2 + .8 * rng.NextDouble() : .5 * rng.NextDouble(); k.Men = Math.Round(k.Men * left); if (k.Side == b.Winner) k.Won = rng.NextDouble() < .6 ? 1 : 0; }
        for (int s = 0; s < 2; s++) if (rng.NextDouble() < .2) { b.Sides[s].Fallen = true; b.Sides[s].Fate = rng.NextDouble() < .5 ? "hit" : "killed"; } r.GroundDone(c, b);
    }
    private List<Tale> Many(string war, string what, int n, int side = -1, Habit? habit = null)
    {
        var L = new Tale[n]; Parallel.For(0, n, k => L[k] = Play(war, (ulong)(k * 7919 + 11), side, habit)); var f = L.SelectMany(t => t.Fights).ToList();
        _out.WriteLine($"{war}, {what}: side 0 won {L.Average(t => t.War.Winner == 0 ? 1.0 : 0):0.00} ({string.Join(", ", L.GroupBy(t => t.War.Ended + t.War.Winner).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count() * 100 / n))}); season {L.Average(t => t.War.Season):0.0}; battles {f.Count(x => x.Stage == "sky") / (double)n:0.0} sky, {f.Count(x => x.Stage == "ground") / (double)n:0.0} ground; open {f.Average(x => x.Chance is >= 30 and <= 70 ? 1.0 : 0):0.00}; {string.Join(" ", new[] { "sky", "ground" }.Select(st => st + " " + string.Join("/", Enumerable.Range(0, 5).Select(i => f.Count(x => x.Stage == st && Math.Min(4, x.Chance / 20) == i) * 100 / Math.Max(1, f.Count(x => x.Stage == st))))))}; people lost {L.Average(t => t.War.People.Count(p => p.Fate.Length > 0)):0.0}; honours {L.Average(t => t.War.Log.Count(e => e.Kind == "company" && e.Text.Contains("flag"))):0.0}; supply left {L.Average(t => t.War.Sides.Average(s => s.Supply)):0}");
        return L.ToList();
    }

    /// <summary>The staff's odds in the sky are read off a table that is written down: working it out where the game runs held the first battle up for three seconds and more.</summary>
    [Fact]
    public void TheStaffsTable_IsWhatTheBattlesGive()
    {
        var t = FleetSystem.ReckonChances(); Assert.True(t.SequenceEqual(FleetSystem.ChanceTable), "the rules of a battle have changed: write down " + string.Join(", ", t.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void TheStaffIsRight_OnTheGround()
    {
        var r = Of("anvils_rest"); var got = new System.Collections.Concurrent.ConcurrentBag<(string Ground, string Kind, double X, int T, bool Strike, int Said, bool Won)>();
        Parallel.For(0, 640, k =>
        {
            var c = r.Begin(-1, (ulong)k + 1); var rng = new Praetoria.Core.Rng.SplitMix64Rng((ulong)k * 977 + 5); var f = c.Fleets[0]; string at = new[] { "anvils_rest", "sallow", "greywater", "ledger_gate" }[k % 4]; foreach (var o in c.Worlds) o.Owner = 0; var w = c.World(at); w.Owner = 1; w.Warden = "quill"; string[] kinds = { "line", "assault", "line", "guns", "line", "assault" };
            List<WarCompany> Some(int n) => Enumerable.Range(0, n).Select(i => new WarCompany { Name = "C" + i, Kind = kinds[(i + k) % 6], Men = rng.NextInt(45, 101), Won = rng.NextInt(0, 4) }).ToList();
            f.Companies = Some(rng.NextInt(4, 7)); w.Garrison = Some(rng.NextInt(3, 7)); c.Person("dace")!.Tactics = rng.NextInt(3, 8); c.Person("quill")!.Tactics = rng.NextInt(3, 8); if (k % 3 == 0) c.Sides[0].Edges.Add("strike"); f.At = at; if (!r.Move(c, f, at) || c.Fight == null) return;
            int said = c.Fight!.Chance; double x = Math.Log(CS.Strength(f.Companies) / CS.Strength(w.Garrison)); var b = r.Draw(c, -1); while (!b.Over) GroundSystem.Tick(b); got.Add((r.Def.World(at).Ground, r.Def.World(at).Kind, x, c.Person("dace")!.Tactics - c.Person("quill")!.Tactics, k % 3 == 0, said, b.Winner == 0));
        });
        var L = got.ToList(); File.WriteAllLines(Path.Combine(Path.GetTempPath(), "ground_odds.csv"), L.Select(g => $"{g.Ground + g.Kind},{g.X:0.000},{g.T},{(g.Strike ? 1 : 0)},{g.Said},{(g.Won ? 1 : 0)}"));
        foreach (var g in L.GroupBy(g => Math.Min(4, g.Said / 20)).OrderBy(g => g.Key)) { double said = g.Average(x => x.Said) / 100, won = g.Average(x => x.Won ? 1.0 : 0); _out.WriteLine($"said {said:0.00}, won {won:0.00} of {g.Count()}"); Assert.InRange(won, said - .13, said + .13); }
        foreach (var g in L.GroupBy(g => g.Ground)) { double said = g.Average(x => x.Said) / 100, won = g.Average(x => x.Won ? 1.0 : 0); _out.WriteLine($"{g.Key}: said {said:0.00}, won {won:0.00}"); Assert.InRange(won, said - .1, said + .1); }
    }

    /// <summary>On the Crown's wide map two minds meet five times or so in a war; round Anvil's Rest, eight or nine.</summary>
    [Fact]
    public void EveryWar_IsOpenFromBothSides_AndSoAreItsBattles()
    {
        foreach (var d in Content.Conquest.Wars)
        {
            var L = Many(d.Id, "two minds", 120); double won = L.Average(t => t.War.Winner == 0 ? 1.0 : 0); var f = L.SelectMany(t => t.Fights).ToList(); Assert.InRange(won, .33, .67); Assert.True(f.Average(x => x.Chance is >= 30 and <= 70 ? 1.0 : 0) >= .5); Assert.InRange(f.Count / (double)L.Count, 4.5, 26);
        }
    }

    /// <summary>Sits where it is, and spends everything on companies for the prize and its seat, then on ships.</summary>
    private static readonly Habit Sits = (r, c, s) =>
    {
        foreach (var id in new[] { r.Def.Prize, r.Def.Sides[s].Seat }) while (id.Length > 0 && c.World(id).Owner == s && r.Buy(c, s, "line", null, id)) { } foreach (var f in c.Fleets.Where(f => f.Side == s)) while (r.Buy(c, s, "frigate", f)) { } return true;
    };
    /// <summary>Sends every fleet by the shortest way at the prize, or the other seat once it has it, and lands whatever the odds; and buys the biggest ship it can.</summary>
    private static readonly Habit Rushes = (r, c, s) =>
    {
        if (c.Fight is { Stage: "land" }) { r.Land(c); return false; } string to = r.Def.Prize.Length > 0 && c.World(r.Def.Prize).Owner != s ? r.Def.Prize : r.Def.Sides[1 - s].Seat;
        foreach (var f in c.Fleets.Where(f => f.Side == s && f.At.Length > 0 && f.Ships.Count > 0).OrderBy(f => Far(r, f.At, to))) { foreach (var b in new[] { "battleship", "cruiser", "line" }) r.Buy(c, s, b, f); if (!c.Moved && (f.At == to ? to : r.Def.Next(f.At).OrderBy(n => Far(r, n, to)).First()) is { } go && r.Move(c, f, go) && c.Fight != null) return false; } return true;
    };
    private static int Far(CS r, string a, string b) { var seen = new Dictionary<string, int> { [a] = 0 }; var q = new Queue<string>(); q.Enqueue(a); while (q.TryDequeue(out var x)) { if (x == b) return seen[x]; foreach (var n in r.Def.Next(x)) if (seen.TryAdd(n, seen[x] + 1)) q.Enqueue(n); } return 99; }

    /// <summary>The odds in the sky are the one who comes': the larger fleet has the better of it whichever side it is on, wherever they meet, and whichever of the two came.</summary>
    [Fact]
    public void TheSkyIsTheLargerFleets_WhoeverComes()
    {
        foreach (var d in Content.Conquest.Wars) for (int big = 0; big < 2; big++) foreach (var at in d.Worlds)
        {
            var r = Of(d.Id); var c = r.Begin(-1, 3); var f = c.Fleets.First(x => x.Side == big); var o = c.Fleets.First(x => x.Side != big); o.Ships.RemoveRange(3, o.Ships.Count - 3);
            foreach (int ready in new[] { 100, 60 }) { f.Ready = ready; int come = r.SkyChance(c, f, o, at.Id), wait = 100 - r.SkyChance(c, o, f, at.Id); _out.WriteLine($"{d.Id} {at.Id} side {big} ready {ready}: comes {come}, waits {wait}"); Assert.True(come > 52 && wait > 52, $"{at.Name}, side {big}, ready {ready}: {come} coming, {wait} waiting"); }
        }
    }

    /// <summary>A field turned about is the same field: as open, as sheltered, and as good to attack.</summary>
    [Fact]
    public void AMirroredField_IsTheSameField()
    {
        foreach (var f in Content.Ground.Fields.Values) { var m = f.Mirror(); Assert.True(m.Mirrored); for (double x = -150; x <= 150; x += 6) for (double y = -84; y <= 90; y += 6) { Assert.Equal(f.Open(x, y), m.Open(-x, y)); Assert.Equal(f.Cover(x, y), m.Cover(-x, y), 3); } }
    }
    /// <summary>The player's own fleet and garrison do not run unless they are told to.</summary>
    [Fact]
    public void ThePlayersOwn_AreAskedFirst()
    {
        var r = Of("crown"); var c = r.Begin(1, 9); c.Turn = 0; var f = c.Fleets.First(x => x.Side == 0); var o = c.Fleets.First(x => x.Side == 1); f.At = "belts"; f.Came = "vigil"; o.At = "tern"; o.Ships.RemoveRange(1, o.Ships.Count - 1); f.Companies.ForEach(k => k.Men = 100); c.World("tern").Garrison.RemoveRange(2, c.World("tern").Garrison.Count - 2);
        c.World("belts").Owner = 0; c.World("vigil").Owner = 0; Assert.True(r.Move(c, f, "tern")); Assert.Equal("sky", c.Fight?.Stage); Assert.True(r.Withdraw(c)); Assert.NotEqual("tern", o.At); Assert.NotEmpty(o.At); Assert.Equal("land", c.Fight?.Stage); Assert.True(r.Land(c)); Assert.Equal("ground", c.Fight?.Stage); Assert.True(r.GiveUp(c)); Assert.Equal(0, c.World("tern").Owner); Assert.Null(c.Fight);
    }

    /// <summary>One who answers what the signs say in every round does better than an admiral left to it, and is not sure of anything by it: the
    /// first player to fight by the signs won at 29 in 100, and lost none of eight at 78 (25 December 2026).</summary>
    [Fact]
    public void FollowingTheSigns_Helps_AndDecidesNothing()
    {
        int lowN = 0, lowW = 0, evenN = 0, evenW = 0, highN = 0, highW = 0, saidN = 0, saidW = 0; double evenSaid = 0, highSaid = 0, lowSaid = 0;
        foreach (var id in new[] { "anvils_rest", "crown" }) for (ulong n = 1; n <= 260; n++)
        {
            var r = Of(id); var c = r.Begin((int)(n % 2), n); var a = c.Fleets.First(f => f.Side == 0); var d = c.Fleets.First(f => f.Side == 1); var rng = new SplitMix64Rng(n * 77);
            foreach (var f in new[] { a, d }) { int keep = 4 + (int)(rng.NextDouble() * 5); while (f.Ships.Count > keep) f.Ships.RemoveAt(f.Ships.Count - 1); f.Ready = 60 + (int)(rng.NextDouble() * 40); }
            var s = SkyStage.Of(Content, c, r.Def, a, d, d.At, n * 991, c.Player); string mine = SkyStage.House(c.Player); var us = s.Battle.Side(mine); int said = c.Player == 0 ? s.Chance(0) : 100 - s.Chance(0);
            for (int k = 0; k < 9 && !s.Done; k++)
            {
                var signs = s.Fleets.SignsOf(s.World, s.Battle, mine); var orders = new[] { "", "", "" };
                foreach (var g in signs.Where(g => FleetSystem.WingRefusal(s.Battle, mine, g.Lane) == null).OrderByDescending(g => g.InTen).Take(Lanes.Signals(us))) orders[g.Lane] = g.Shaken || g.Gone ? Lanes.On : Lanes.Counter(g.Order);
                var read = s.Fleets.ReadOf(s.World, s.Battle, mine); string card = BattleTactics.Counter(read.Tactic); if (card.Length == 0 || s.Fleets.TacticRefusal(s.World, us, card) != null) card = BattleTactics.Press; if (!s.Play(card, "", false, orders)) break;
            }
            if (!s.Done) s.Leave(); bool won = s.Result().Winner == c.Player; saidN += said; saidW += won ? 1 : 0;
            if (said is >= 15 and < 38) { lowN++; lowSaid += said; lowW += won ? 1 : 0; } else if (said is >= 38 and < 62) { evenN++; evenSaid += said; evenW += won ? 1 : 0; } else if (said is >= 62 and < 85) { highN++; highSaid += said; highW += won ? 1 : 0; }
        }
        _out.WriteLine($"by the signs: low said {lowSaid / lowN:0} won {100.0 * lowW / lowN:0} of {lowN}; even said {evenSaid / evenN:0} won {100.0 * evenW / evenN:0} of {evenN}; high said {highSaid / highN:0} won {100.0 * highW / highN:0} of {highN}");
        Assert.InRange((double)evenW / evenN, evenSaid / evenN / 100 + .06, evenSaid / evenN / 100 + .24); Assert.InRange((double)lowW / lowN, lowSaid / lowN / 100, lowSaid / lowN / 100 + .26); Assert.InRange((double)highW / highN, highSaid / highN / 100, .92);
    }

    /// <summary>Eighty wars of each leave a share uncertain by some eight in a hundred, and a rush is allowed that much and no more.</summary>
    [Fact]
    public void NoHabitWinsAWar()
    {
        foreach (var d in Content.Conquest.Wars)
        {
            double Won(string what, int side, Habit? h) => Many(d.Id, what, 80, side, h).Average(t => t.War.Winner == 0 ? 1.0 : 0); double fair = Won("two minds", -1, null);
            Assert.True(Won("0 sits", 0, Sits) < fair + .02); Assert.True(1 - Won("1 sits", 1, Sits) < 1 - fair + .02); Assert.True(Won("0 rushes", 0, Rushes) < fair + .08); Assert.True(1 - Won("1 rushes", 1, Rushes) < 1 - fair + .08);
        }
    }

    /// <summary>A war put away and taken up again goes on as it would have done.</summary>
    [Fact]
    public void AWarIsKept_WithEverythingInIt()
    {
        foreach (var d in Content.Conquest.Wars)
        {
            var r = Of(d.Id); static string S(ConquestWar w) => System.Text.Json.JsonSerializer.Serialize(w); var a = r.Begin(0, 42); var b = r.Begin(0, 42);
            for (int guard = 0; !a.Over && guard < 300; guard++)
            {
                foreach (var c in new[] { a, b }) { if (c.Fight is { Stage: "sky" or "ground" }) r.LeaveIt(c); else if (new ConquestMind(r, c, c.Turn).Act() && c.Fight == null) r.EndTurn(c); }
                Assert.Equal(S(a), S(b)); b = System.Text.Json.JsonSerializer.Deserialize<ConquestWar>(S(b))!;
            }
            Assert.True(a.Over); Assert.NotEmpty(ConquestProse.Decided(d, a)); _out.WriteLine(ConquestProse.Decided(d, a));
        }
    }

    [Fact]
    public void AWarIsToldAsItGoes()
    {
        foreach (var d in Content.Conquest.Wars) { var t = Play(d.Id, 5, fought: true); foreach (var e in t.War.Log) { _out.WriteLine($"{e.Season,2} {e.Kind,-8} {e.Text}"); Assert.DoesNotContain("{", e.Text); Assert.DoesNotContain("  ", e.Text); Assert.EndsWith(".", e.Text); } }
    }
}
