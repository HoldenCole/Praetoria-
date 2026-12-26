using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>The wings of a line (docs/MILITARY.md, "The wings").</summary>
public class WingsTests
{
    private readonly ITestOutputHelper _out; public WingsTests(ITestOutputHelper o) => _out = o;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static readonly FleetSystem Fs = new(Content.Fleets, Content.Holdings, Content.ShipClasses);

    private delegate List<string> Policy(JoinedBattle b, List<string> theirs, Random r);

    /// <summary>The share of battles won by "a", played by hand by a policy, against an admiral of the game who orders the wings of "d".</summary>
    private static double Wins(int n, Policy? mine, bool theyOrder = true, int att = 6, int def = 6, int tactics = 3)
    {
        int won = 0; var r = new Random(7);
        for (int k = 0; k < n; k++)
        {
            var b = Fs.Sample(att, 1, def, 1, "press", "press", (ulong)(k * 7919 + 13)); b.HandOf = "a"; b.Id = "s" + k;
            b.Attacker.Tactics = b.Defender.Tactics = tactics; Lanes.Form(b.Attacker); Lanes.Form(b.Defender);
            Fs.FightOutAlone(b, null, x =>
            {
                var theirs = theyOrder ? Fs.TheirOrders(null, x, x.Defender) : new List<string> { "", "", "" };
                x.Defender.Orders = theirs; if (mine != null) x.Attacker.Orders = mine(x, theirs, r);
            });
            if (FleetSystem.WinnerOf(b) == "a") won++;
        }
        return won / (double)n;
    }

    /// <summary>Orders for the wings that may take one, as many as can be signalled.</summary>
    private static List<string> Give(JoinedBattle b, Func<int, string> order)
    {
        var o = new List<string> { "", "", "" }; int left = Lanes.Signals(b.Attacker);
        foreach (int l in new[] { 1, 0, 2 }) if (left > 0 && FleetSystem.WingRefusal(b, "a", l) == null && order(l) is { Length: > 0 } x) { o[l] = x; left--; }
        return o;
    }
    private static Policy Always(string o) => (b, _, _) => Give(b, _ => o);
    private static Policy Reads(double right) => (b, theirs, r) => Give(b, l =>
        Lanes.IsShaken(b.Defender, l) || Lanes.Afloat(b.Defender, l) == 0 ? Lanes.On : r.NextDouble() < right ? Lanes.Counter(theirs[l]) : Lanes.Orders[r.Next(3)]);

    [Fact]
    public void Wings_AreWorthHavingARead_AndNoHabitPays()
    {
        const int N = 4000;
        double none = Wins(N, null, theyOrder: false), idle = Wins(N, null), on = Wins(N, Always("on")), back = Wins(N, Always("back")), across = Wins(N, Always("across"));
        double fair = Wins(N, Reads(0.55)), good = Wins(N, Reads(0.8)), sure = Wins(N, Reads(1)), few = Wins(N, Reads(0.7), att: 5), skilled = Wins(N, Reads(0.7), tactics: 6), skilledOn = Wins(N, Always("on"), tactics: 6);
        _out.WriteLine($"no wings {none:0.000}, idle {idle:0.000}; always on {on:0.000}, back {back:0.000}, across {across:0.000}");
        _out.WriteLine($"reads .55 {fair:0.000}, .8 {good:0.000}, 1 {sure:0.000}; 5v6 reading {few:0.000}; tactics 6 reading {skilled:0.000}, always on {skilledOn:0.000}");
        Assert.InRange(idle - none, -0.06, 0.05);
        foreach (double x in new[] { on, back, across }) Assert.InRange(x - none, -0.09, 0.09);
        Assert.True(good > none + 0.08, $"a good read is worth {good - none:0.000}"); Assert.True(good > fair);
    }

    /// <summary>A battle of the player's in a real game, joined and drawn up.</summary>
    private static (World W, FleetSystem Fs, JoinedBattle B, string Me) Joined(ulong seed = 99, int mine = 6, int theirs = 6)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 5); var me = w.Protagonist!;
        var foe = w.Houses.Values.First(h => h.Id != me.HouseId && w.Fleets.Values.Any(f => f.OwnerId == h.Id));
        var a = w.Fleets.Values.First(f => f.OwnerId == me.HouseId); var d = w.Fleets.Values.First(f => f.OwnerId == foe.Id);
        d.SystemId = a.SystemId; d.DestinationId = ""; a.Strength = mine; d.Strength = theirs; w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.Id });
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses) { HandBattles = true };
        var b = fs.Engage(w, a.SystemId, me.HouseId, foe.Id, seed); b.HandOf = me.HouseId; w.Joined.Add(b);
        return (w, fs, b, me.HouseId);
    }

    [Fact]
    public void TheSigns_ComeTrue_AsOftenAsTheySay()
    {
        var (w, fs, b, me) = Joined(); var by = new Dictionary<int, (int Said, int True)>();
        for (int k = 0; k < 4000; k++)
        {
            b.Seed = (ulong)(k * 104729 + 3); b.Other(me).Tactics = k % 9; b.Other(me).Doctrine = k % 2 == 0 ? "press" : "line";
            var truth = fs.TheirOrders(w, b, b.Other(me));
            foreach (var s in fs.SignsOf(w, b, me)) { var x = by.GetValueOrDefault(s.InTen); by[s.InTen] = (x.Said + 1, x.True + (truth[s.Lane] == s.Order ? 1 : 0)); }
        }
        foreach (var (n, x) in by.OrderBy(x => x.Key)) _out.WriteLine($"{n} in 10: {x.True} of {x.Said}, {10.0 * x.True / x.Said:0.0}");
        foreach (var (n, x) in by.Where(x => x.Value.Said > 300)) Assert.InRange(10.0 * x.True / x.Said, n - 0.9, n + 0.9);
    }

    [Fact]
    public void ABeatenWing_IsShaken_LosesTheHulls_AndTheFlagshipSteadiesIt()
    {
        var b = Fs.Sample(9, 2, 9, 1, "press", "press", 5); b.HandOf = "a"; Lanes.Form(b.Attacker); Lanes.Form(b.Defender);
        b.Defender.Names = Enumerable.Range(0, 9).Select(i => "ship " + i + " of " + Lanes.Of(b.Defender, i)).ToList(); b.Defender.FlagLane = 2;
        b.Attacker.Orders = new() { "back", "", "" }; b.Defender.Orders = new() { "on", "", "" };
        var r = Fs.SampleRound(b, "press");
        Assert.Equal(new[] { 1, 0, 0 }, r.WingWon); Assert.Contains(0, b.Defender.Shaken); Assert.Empty(b.Attacker.Shaken); Assert.True(r.DefenderLost > 0);
        Assert.Equal(Math.Min(3, r.DefenderLost), r.DefenderWingLost[0]); Assert.Equal(r.DefenderLost, r.DefenderWingLost.Sum());
        for (int i = 0; i < 9; i++) Assert.EndsWith(" of " + Lanes.Of(b.Defender, i), b.Defender.Names[i]);   // every list turned together
        Assert.Equal(Enumerable.Range(0, 9), b.Defender.Places.OrderBy(x => x));
        Assert.NotNull(FleetSystem.WingRefusal(b, "d", 0));
        if (Lanes.Afloat(b.Defender, 0) > 0) { Assert.NotNull(FleetSystem.OrdersRefusal(b, "d", new[] { "on", "", "" })); Assert.Null(FleetSystem.OrdersRefusal(b, "d", new[] { "on", "", "" }, 0)); }
        Assert.NotNull(FleetSystem.OrdersRefusal(b, "a", new[] { "on", "on", "on" }));   // more than can be signalled
        Assert.Null(FleetSystem.OrdersRefusal(b, "a", new[] { "", "on", "back" })); Assert.NotNull(FleetSystem.OrdersRefusal(b, "a", new[] { "", "charge" }));
        var said = BattleProse.WingsSay(r, true); Assert.Single(said); Assert.StartsWith("On the left you drew back as they came on, and yours had the better of it", said[0]);
        b.Attacker.Orders = new() { "across", "", "" }; var two = Fs.SampleRound(b, "press");
        Assert.Equal(1, two.WingWon[0]); Assert.DoesNotContain(0, b.Defender.Shaken);   // beaten for certain, and steady after
    }

    [Fact]
    public void WithNoOrders_ARoundIsFoughtAsItWas_AndKeepsNothingOfTheWings()
    {
        for (int k = 0; k < 200; k++)
        {
            var plain = Fs.Sample(7, 1, 6, 1.1, "press", "line", (ulong)k); var winged = Fs.Sample(7, 1, 6, 1.1, "press", "line", (ulong)k); winged.HandOf = "a"; Lanes.Form(winged.Attacker); Lanes.Form(winged.Defender);
            Fs.FightOutAlone(plain); Fs.FightOutAlone(winged);
            Assert.Equal(plain.Rounds.Select(r => (r.AttackerStruck, r.DefenderStruck, r.AttackerLost, r.DefenderLost)), winged.Rounds.Select(r => (r.AttackerStruck, r.DefenderStruck, r.AttackerLost, r.DefenderLost)));
            Assert.All(winged.Rounds, r => { Assert.Empty(r.WingWon); Assert.Equal("", r.AttackerHow); });
        }
    }

    [Fact]
    public void APlayersOrders_GoByTheCommand_AndTheBattleSaysWhatTurnedIt()
    {
        int turned = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (w, fs, b, me) = Joined(seed); var ctx = new CommandContext(w, WorldBuilder.RngFor(w)); var ex = new CommandExecutor(); bool att = b.Attacker.HouseId == me; string id = w.ProtagonistId;
            Assert.True(FleetSystem.InWings(b)); Assert.Equal(3, fs.SignsOf(w, b, me).Count);
            Assert.Equal(b.Side(me).Worth.Count, b.Side(me).LaneOf.Count);
            var signs = fs.SignsOf(w, b, me); var truth = fs.TheirOrders(w, b, b.Other(me));
            Assert.False(ex.TryExecute(new PlayTacticCommand(id, b.Id, "press", fs, orders: new[] { "sideways" }), ctx));
            Assert.True(ex.TryExecute(new PlayTacticCommand(id, b.Id, "press", fs, orders: new[] { "back", "", "" }, flag: Lanes.FlagIn(b.Side(me)) >= 0 ? 0 : -1), ctx));
            var r = b.Rounds[0]; Assert.Equal("back", r.OrderOf(att, 0)); if (r.DefenderTactic != "withdraw" && r.AttackerTactic != "withdraw") for (int l = 0; l < 3; l++) Assert.Equal(truth[l], r.OrderOf(!att, l));
            while (!b.Over) Assert.True(ex.TryExecute(new PlayTacticCommand(id, b.Id, "press", fs), ctx));
            var rec = w.Battles.Last(); string says = FleetSystem.TurnedIn(rec, me); if (says.Length > 0) { turned++; _out.WriteLine(says); Assert.Matches("^The battle turned (your way|against you) in round [1-3], ", says); }
        }
        Assert.True(turned > 4);
    }
}
