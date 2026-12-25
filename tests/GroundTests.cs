using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;
using GS = Praetoria.Core.Systems.GroundSystem;

namespace Praetoria.Tests;

/// <summary>The battle on the ground (docs/GROUND.md): fair, open from both sides, won by thinking and not by a habit; the same orders give the same battle; and nobody walks through a wall.</summary>
public class GroundTests
{
    private readonly ITestOutputHelper _out; public GroundTests(ITestOutputHelper o) => _out = o;
    private static readonly GroundCatalog Cat = Load();
    private static GroundCatalog Load() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null && !Directory.Exists(Path.Combine(d.FullName, "content", "ground"))) d = d.Parent; return GroundCatalog.LoadFromDirectory(Path.Combine(d!.FullName, "content")); }
    private static GroundBattle Of(string id, int k, int player = -1) => Cat.Start(Cat.Def(id)!, player, (ulong)(k * 104729 + 3));
    private static readonly string[] All = { "anvils_rest", "terraces", "cold_dock", "generals_road" };
    /// <summary>A side that is not thinking: it does this at the start, and again every so often.</summary>
    private delegate void Habit(GroundBattle b, int side);
    private static GroundBattle Fight(GroundBattle b, int side = -1, Habit? habit = null, double every = 5) { b.Player = side; for (int i = 0; !b.Over; i++) { if (habit != null && i % (int)(every * 10) == 0) habit(b, side); GS.Tick(b); } return b; }
    private double Won(string what, string id, int n, int side = -1, Habit? habit = null, Action<GroundBattle>? with = null)
    {
        var L = new GroundBattle[n]; Parallel.For(0, n, k => { var b = Of(id, k); with?.Invoke(b); L[k] = Fight(b, side, habit); }); double won = L.Count(b => b.Winner == 0) / (double)n;
        _out.WriteLine($"{id}, {what}: attacker {won:0.00}, {L.Average(b => b.Time) / 60:0.0} minutes; {string.Join(", ", L.GroupBy(b => b.Ended + (b.Winner == 0 ? "+" : "-")).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count() * 100 / n))}; broke {L.Average(b => b.Events.Count(e => e.What == "broke")):0.0}, lost {L.Average(b => b.Events.Count(e => e.What == "lost")):0.0}, rallied {L.Average(b => b.Events.Count(e => e.What == "rally")):0.0}, flanked {L.Average(b => b.Events.Count(e => e.What == "flank")):0.0}, captains {string.Join("/", new[] { "killed", "hit", "taken" }.Select(f => L.Average(b => b.Sides.Count(s => s.Fate == f)).ToString("0.0")))}; fell {L.Average(b => GroundProse.Fell(b, 0)):0} and {L.Average(b => GroundProse.Fell(b, 1)):0}");
        return won;
    }
    private static List<string> Ids(GroundBattle b, int side) => b.Companies.Where(c => c.Side == side && c.Fights).Select(c => c.Id).ToList();
    private static readonly Habit Nothing = (_, _) => { }, ToTheGate = (b, s) => { foreach (var id in Ids(b, s)) if (b.Of(id)!.Path.Count == 0) GS.March(b, new[] { id }, new[] { GroundField.Gate }); };
    private static readonly Habit AtTheNearest = (b, s) => { foreach (var id in Ids(b, s)) { var c = b.Of(id)!; if (c.Target == null && b.Companies.Where(f => f.Side != s && f.Fights).OrderBy(f => f.At.To(c.At)).FirstOrDefault() is { } t) GS.Charge(b, new[] { id }, t.Id); } };

    [Fact]
    public void TheWrittenBattles_AreOpen_AndTheStaffIsRight()
    {
        var all = All.Select(id => (Cat.Def(id)!.Chance / 100.0, Won: Won("two captains", id, 160))).ToList(); foreach (var (said, won) in all) { Assert.InRange(won, .3, .7); Assert.InRange(won, said - .11, said + .11); }
    }

    [Fact]
    public void NoHabitWins_AndTacticsTell()
    {
        var sum = new double[7]; foreach (var id in new[] { "terraces", "generals_road" })
        {
            double[] x = { Won("two captains", id, 100), Won("all straight for the gate", id, 60, 0, ToTheGate), Won("each at whoever is nearest", id, 60, 0, AtTheNearest), Won("the defender gives no orders", id, 60, 1, Nothing), Won("the defender rushes out", id, 60, 1, AtTheNearest),
                Won("9 against 2", id, 60, with: b => { b.Sides[0].Tactics = 9; b.Sides[1].Tactics = 2; }), Won("2 against 9", id, 60, with: b => { b.Sides[0].Tactics = 2; b.Sides[1].Tactics = 9; }) }; for (int i = 0; i < 7; i++) sum[i] += x[i] / 2;
        }
        double fair = sum[0]; Assert.True(sum[1] < fair - .12); Assert.True(sum[2] < fair - .04);   // on open farmland pressing hard is nearly as good as thinking; in a city it is not
         Assert.True(sum[3] > fair + .1); Assert.True(sum[4] > fair + .08); Assert.True(sum[5] > fair + .08); Assert.True(sum[6] < fair - .08);
    }

    [Fact]
    public void TheSameOrders_GiveTheSameBattle()
    {
        string Tale() { var b = Fight(Of("cold_dock", 5), 0, ToTheGate); return b.Ended + b.Time + string.Join(";", b.Events) + string.Join(";", b.Companies.Select(c => $"{c.X:R} {c.Y:R} {c.Men:R}")); }
        Assert.Equal(Tale(), Tale());
    }

    [Fact]
    public void NobodyWalksThroughAWall_AndEverywhereCanBeReached()
    {
        foreach (var id in All)
        {
            var b = Of(id, 9); int bad = 0; while (!b.Over) { GS.Tick(b); foreach (var c in b.Companies.Where(c => !c.Off)) if (b.Field.Solid.Any(s => { double t = s.Turn * Math.PI / 180, u = (c.X - s.X) * Math.Cos(t) + (c.Y - s.Y) * Math.Sin(t), v = -(c.X - s.X) * Math.Sin(t) + (c.Y - s.Y) * Math.Cos(t); return Math.Abs(u) < s.W / 2 && Math.Abs(v) < s.D / 2; })) bad++; } Assert.Equal(0, bad);
            var from = new GroundPoint(b.Field.Land, -60); int shut = 0, open = 0; for (double x = -180; x <= 180; x += 6) for (double y = -88; y <= 92; y += 6) if (b.Field.Open(x, y)) { open++; if (b.Field.Way(from, new(x, y)).Count == 0) shut++; }
            _out.WriteLine($"{id}: {open} open, {shut} shut off"); Assert.True(shut <= open * .02); Assert.NotEmpty(b.Field.Way(from, GroundField.Gate)); Assert.True(open > 1100);
        }
    }

    private static GroundBattle Bare(params (string Id, string Kind, int Side, double X, double Y, double Face)[] L)
    {
        var b = new GroundBattle { Seed = 7, Kind = "ice", Player = 0, Field = new GroundField("ice", 0, new[] { new GroundField.Block(60, 0, 20, 20, 9, 0) }, new[] { new GroundField.Shelter(-60, 0, 10, .5) }), Sides = new[] { new GroundSide { X = 0, Y = -85, Tactics = 5 }, new GroundSide { X = 0, Y = 90, Tactics = 5, Mind = new GroundIntent { Next = 9999 } } } };
        foreach (var x in L) b.Companies.Add(new GroundCompany { Id = x.Id, Name = x.Id, Kind = x.Kind, Side = x.Side, X = x.X, Y = x.Y, Face = x.Face }); return b;
    }
    private const double Up = Math.PI / 2, Down = -Math.PI / 2;

    [Fact]
    public void AFlankIsWorthMoreThanAFront_AndCoverMoreThanNone()
    {
        double Lost(params (string, string, int, double, double, double)[] L) { var b = Bare(L); b.Of("d")!.Face = Down; double t = 0; for (int i = 0; i < 60; i++) { var d = b.Of("d")!; t += GS.Fire(b, b.Of("a")!, d); } return t; }
        double front = Lost(("a", "line", 0, 0, -30, Up), ("d", "line", 1, 0, 0, Down)), side = Lost(("a", "line", 0, 30, 0, Math.PI), ("d", "line", 1, 0, 0, Down)), rear = Lost(("a", "line", 0, 0, 30, Down), ("d", "line", 1, 0, 0, Down)), wood = Lost(("a", "line", 0, -60, -30, Up), ("d", "line", 1, -60, 0, Down));
        Assert.True(side > front * 1.3); Assert.True(rear > side * 1.25); Assert.True(wood < front * .6);
        var h = Bare(("a", "line", 0, 60, -20, Up), ("d", "line", 1, 60, 20, Down)); Assert.Equal(0, GS.Fire(h, h.Of("a")!, h.Of("d")!));   // a house between them
    }

    [Fact]
    public void ACompanyBreaks_Runs_AndRalliesIfItIsLetAlone()
    {
        var b = Bare(("a", "line", 0, 0, 0, Up), ("a2", "line", 0, 14, 0, Up), ("d", "line", 1, 5, 26, Down), ("e", "line", 1, -90, 80, Down)); b.Of("d")!.Spirit = 40; double y = 26;
        for (int i = 0; i < 900 && !b.Events.Any(e => e.What == "broke"); i++) GS.Tick(b); Assert.Contains(b.Events, e => e.What == "broke" && e.Company == "d"); y = b.Of("d")!.Y; GS.Run(b, 5); Assert.True(b.Of("d")!.Y > y + 15);
        GS.Run(b, 60); Assert.Contains(b.Events, e => e.What == "rally" && e.Company == "d"); Assert.True(b.Of("a")!.Won + b.Of("a2")!.Won == 1);
    }

    [Fact]
    public void OrdersAreFollowed_WhereverTheyLead()
    {
        var b = Bare(("a", "line", 0, 30, -20, Up), ("b", "assault", 0, 10, -60, Up), ("d", "guns", 1, -150, 90, Down));
        GS.March(b, new[] { "a" }, new[] { new GroundPoint(30, 0), new GroundPoint(90, 20) }); GS.Run(b, 40); Assert.True(b.Of("a")!.At.To(new(90, 20)) < 1);                 // round the house, by the way that was drawn
        GS.March(b, new[] { "a", "b" }, new[] { new GroundPoint(-20, -40) }); GS.Run(b, 60); Assert.InRange(b.Of("a")!.At.To(b.Of("b")!.At), 10, 22);                              // two do not stand in one another
        GS.March(b, new[] { "d" }, new[] { new GroundPoint(0, 0) }); GS.Halt(b, new[] { "d" }); Assert.Empty(b.Of("d")!.Path); GS.Charge(b, new[] { "b" }, "d"); GS.Run(b, 45); Assert.True(b.Of("b")!.At.To(b.Of("d")!.At) < 60 || b.Of("d")!.Off);
    }

    [Fact]
    public void TheSky_StrikesOnce_WhereItWasSent_AndSparesNobodyUnderIt()
    {
        var b = Bare(("a", "line", 0, 0, 40, Up), ("d", "line", 1, 0, 50, Down), ("e", "line", 1, -120, 60, Down)); b.Sides[0].SkyStrike = true; Assert.True(GS.Sky(b, 0, 0, 46)); Assert.False(GS.Sky(b, 0, 0, 46)); GS.Run(b, GS.SkyDelay + .2);
        Assert.True(b.Of("d")!.Men < 85); Assert.True(b.Of("a")!.Men < 85); Assert.Equal(100, b.Of("e")!.Men); Assert.Contains(b.Events, e => e.What == "sky" && e.Men > 20);
    }

    [Fact]
    public void TheGate_AndTheDark_EndIt()
    {
        var b = Bare(("a", "line", 0, 0, 88, Up), ("d", "line", 1, -150, 90, Down)); GS.Run(b, GS.GateTime + 1); Assert.Equal((0, "citadel"), (b.Winner, b.Ended));
        var c = Bare(("a", "line", 0, 0, -80, Up), ("d", "line", 1, 0, 80, Down)); c.Time = GS.Dark - 1; GS.Run(c, 2); Assert.Equal((1, "dark"), (c.Winner, c.Ended));
    }

    [Fact]
    public void EveryLineIsToldInWords_AndEveryCaptainHasTheirs()
    {
        foreach (var id in All) foreach (int me in new[] { 0, 1 })
        {
            var d = Cat.Def(id)!; var voices = new[] { d.Attacker.Voice, d.Defender.Voice }; Assert.All(voices, v => Assert.True(v.Took.Count >= 2 && v.Lost.Count >= 2 && new[] { v.Low, v.Won, v.Fell, v.Last }.All(x => x.Length > 0)));
            for (int k = 0; k < 4; k++)
            {
                var b = Fight(Of(id, 50 + k)); b.Player = me; foreach (var e in b.Events) { string s = GroundProse.Line(b, e, d.Places); Assert.DoesNotContain("  ", s); Assert.DoesNotContain("{", s); if (s.Length > 0) { Assert.True(char.IsUpper(s[0]), s); Assert.EndsWith(".", s); } }
                string end = GroundProse.Ending(b, d.Places) + " " + GroundProse.Best(b); if (k == 0) { _out.WriteLine(end); foreach (var e in b.Events.Take(5)) _out.WriteLine("   " + GroundProse.Line(b, e, d.Places)); }
            }
        }
    }
}
