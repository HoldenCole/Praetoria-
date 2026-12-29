using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Narrows (docs/NARROWS.md): one key of the lanes with a keeper, a story and an edge for whoever holds it.</summary>
public class NarrowsTests
{
    private static readonly string Root = ContentLocator.FindContentDir(); private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World New(ulong seed, string shape = GalaxyLayout.Spiral, string size = "small") { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, size, shape); return w; }
    private static FleetSystem Fleets => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    /// <summary>A small world whose Narrows are given to a house, whoever holds them on the map.</summary>
    private static World Held(string by, out string at)
    {
        var w = New(3); at = w.Narrows!.SystemId; string sys = at; var h = w.PlanetOf(sys);
        if (h == null) { h = new Holding { Id = "narrows_world", Name = "The Gate", Kind = "planet", SystemId = sys, OwnerId = by }; w.Holdings[h.Id] = h; }
        h.OwnerId = by; return w;
    }

    [Theory, InlineData("spiral"), InlineData("ring"), InlineData("road"), InlineData("islands"), InlineData("rifts")]
    public void Every_laid_out_map_has_one_and_it_is_a_key_of_the_reach(string shape)
    {
        for (ulong seed = 1; seed <= 3; seed++) { var w = New(seed, shape); var n = NarrowsSystem.Of(w); Assert.NotNull(n); Assert.True(w.Galaxy!.IsChokepoint(n!.SystemId)); Assert.NotEqual(Ring.Beyond, w.Galaxy.RingOf(n.SystemId)); Assert.NotEqual(w.Galaxy.Capital, n.SystemId); }
        Assert.Null(New(1, GalaxyLayout.Written).Narrows);
    }

    [Fact]
    public void Its_holder_fights_with_an_edge_until_an_enemy_knows_the_second_channel()
    {
        var w = New(3); string mine = w.Protagonist!.HouseId, foe = w.Houses.Keys.First(h => h != mine && !World.Outsider(h) && !w.Foreign(h)); w = Held(foe, out var at);
        double plain = Math.Min(Content.Fleets.GroundCap, Content.Fleets.DefenderBonus + Fleets.Defense(w, at, foe));
        Assert.Equal(plain + NarrowsSystem.Edge, Fleets.GroundBonus(w, at, foe), 6); Assert.Contains("Narrows", Fleets.GroundSays(w, at, foe)); Assert.Equal(0, NarrowsSystem.EdgeOf(w, at, mine));
        w.WorldFlags.Add(NarrowsSystem.ChartFlag); NarrowsSystem.Tick(w); Assert.Contains(mine, w.Narrows!.Charts);
        Assert.Equal(NarrowsSystem.Edge, NarrowsSystem.EdgeOf(w, at, foe));   // no war, no use of it
        w.Wars.Add(new War { HouseA = mine, HouseB = foe }); Assert.Equal(0, NarrowsSystem.EdgeOf(w, at, foe));
    }

    [Fact]
    public void Its_story_is_added_to_when_it_changes_hands_is_fought_for_and_when_its_keeper_dies()
    {
        var w = New(3); string mine = w.Protagonist!.HouseId; w.Narrows!.Holder = "nobody_yet"; w = Held(mine, out var at); w.Narrows!.Holder = ""; NarrowsSystem.Tick(w);
        var n = w.Narrows; Assert.Single(n.Deeds); Assert.Contains(w.House(mine)!.Name, n.Deeds[0].Text); Assert.True(w.HasFlag(NarrowsSystem.OursFlag)); Assert.False(w.HasFlag(NarrowsSystem.FoughtFlag));
        NarrowsSystem.Tick(w); Assert.Single(n.Deeds);
        w.Turn = 5; NarrowsSystem.Fought(w, w.Galaxy!.Capital, "Elsewhere"); Assert.Single(n.Deeds); NarrowsSystem.Fought(w, at, "A fight"); Assert.Equal(2, n.Deeds.Count); NarrowsSystem.WriteFlags(w); Assert.True(w.HasFlag(NarrowsSystem.FoughtFlag));
        string keeper = NarrowsSystem.Keeper(n); w.Turn = n.KeeperSince + NarrowsSystem.Serves; NarrowsSystem.Tick(w); Assert.NotEqual(keeper, NarrowsSystem.Keeper(n)); Assert.Contains(keeper, n.Deeds[^1].Text);
    }
}
