using System.Linq;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The whole map (docs/GALAXY.md): the Reach is one realm among eleven, not most of the sky.</summary>
public class WholeMapTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Start(int seed = 3) { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed); NationSystem.Seed(w, Content.Nations); return w; }

    [Fact]
    public void TheReach_IsWellUnderHalfOfTheMap_AndHasNeighboursOnEverySide()
    {
        var g = Start().Galaxy!; var reach = g.Systems.Values.Where(s => g.RingOf(s.Id) != Ring.Beyond).ToList(); var beyond = g.Systems.Values.Where(s => g.RingOf(s.Id) == Ring.Beyond).ToList();
        Assert.True(reach.Count * 100 / g.Systems.Count < 35, $"{reach.Count} of {g.Systems.Count}");
        Assert.True(beyond.Min(s => s.X) < reach.Min(s => s.X) - 300); Assert.True(beyond.Max(s => s.X) > reach.Max(s => s.X) + 300);
        Assert.True(beyond.Min(s => s.Y) < reach.Min(s => s.Y) - 300); Assert.True(beyond.Max(s => s.Y) > reach.Max(s => s.Y) + 300);
    }

    [Fact]
    public void NoTwoLanesCross_AndEverySystemCanBeReached()
    {
        var g = Start().Galaxy!; double Side(StarSystem a, StarSystem b, StarSystem c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        var mine = g.Lanes.Where(l => g.RingOf(l.A) == Ring.Beyond || g.RingOf(l.B) == Ring.Beyond).ToList();
        foreach (var p in mine) foreach (var q in g.Lanes)
        {
            if (p.A == q.A || p.A == q.B || p.B == q.A || p.B == q.B) continue;
            var (a, b, c, d) = (g.System(p.A)!, g.System(p.B)!, g.System(q.A)!, g.System(q.B)!);
            Assert.False(Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0, $"{p.A} to {p.B} crosses {q.A} to {q.B}");
        }
        Assert.All(g.Systems.Keys, s => Assert.True(g.Hops("aurelia_prime", s) >= 0, s));
    }

    [Fact]
    public void TheWilds_AreNobodys_AndNoColonyIsFoundedThere()
    {
        var w = Start(); var wilds = w.Galaxy!.Systems.Keys.Where(s => NationSystem.Wild(w, s)).ToList();
        Assert.Equal(15, wilds.Count); Assert.All(wilds, s => Assert.Null(w.PlanetHolder(s)));
        Assert.False(NationSystem.Wild(w, "veyra")); Assert.False(NationSystem.Wild(w, "sorrow")); Assert.False(NationSystem.Wild(w, "the_long_dark"));   // the Long Dark lies in the Compact's space
    }

    [Fact]
    public void AGameBegunOnTheSmallerMap_KeepsItsNations_AndIsGivenNoneWithNowhereToStand()
    {
        // the map as it was: five nations with three to five worlds, and nothing in the north
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 3); var g = w.Galaxy!;
        var before = new[] { "khal_orda", "tul_aimag", "the_long_grass", "ardent_gate", "concordia", "brandt", "marrek", "thessar", "pellas", "port_meront", "the_wardenry", "mallow", "wrenn", "pikes_landing", "the_long_dark", "porphyra", "chrysopolis", "melitene", "chalke" };
        foreach (var s in g.Systems.Keys.Where(s => g.RingOf(s) == Ring.Beyond && !before.Contains(s)).ToList()) { g.Systems.Remove(s); g.Lanes.RemoveAll(l => l.A == s || l.B == s); }
        NationSystem.Seed(w, Content.Nations);
        Assert.Equal(new[] { "compact", "concord", "hollow_crown", "thessar", "vashti" }, w.Nations.Select(n => n.Id).OrderBy(x => x));
        Assert.All(w.Nations, n => Assert.True(n.OnMap, n.Id)); Assert.Equal(3, w.HoldingsOf("nation_vashti").Count());
        Assert.All(w.Nations, n => Assert.All(NationSystem.Worlds(w, Content.Nations.Def(n.Id)!), x => Assert.NotNull(g.System(x.System))));
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); var tc = new TurnController(back, Content);
        for (int t = 0; t < 4; t++) { tc.BeginTurn(); tc.EndTurn(); }
        Assert.Equal(5, back.Nations.Count);
    }

    [Fact]
    public void EachNation_SaysHowItStands_InALineShortEnoughForItsLand()
    {
        var w = Start(); var rows = MapNations.For(w, Content.Nations).ToList(); Assert.Equal(10, rows.Count);
        Assert.All(rows, r => { Assert.InRange(r.Line.Length, 5, 40); Assert.Contains(r.Tone, new[] { "war", "warn", "good", "plain" }); Assert.NotEmpty(r.Ruler); Assert.NotNull(w.Galaxy!.System(r.Seat)); });
        NationSystem.DeclareWar(w, Content.Nations, "karsk", w.Protagonist!.HouseId); Assert.Equal("war", MapNations.For(w, Content.Nations).Single(r => r.Id == "karsk").Tone);
    }
}
