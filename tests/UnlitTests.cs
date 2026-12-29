using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The empty country (docs/UNLIT.md): at least half of every map laid out is nobody's; it is dark until a ship of the house has been there; what lives in it goes to heat and by what is dark.</summary>
public class UnlitTests
{
    private static readonly string Root = ContentLocator.FindContentDir(); private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Laid(string shape, ulong seed, string size = "small") { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, size, shape); return w; }
    public static IEnumerable<object[]> Shapes => GalaxyLayout.Shapes.Select(s => new object[] { s });
    private static Fleet Send(World w, string to) { var f = w.Fleets.Values.Where(x => x.OwnerId == w.Protagonist!.HouseId && x.Strength > 1).OrderByDescending(x => x.Strength).First(); f.Route.Clear(); f.DestinationId = ""; f.Track.Clear(); f.Then = ""; f.SystemId = to; return f; }

    [Theory, MemberData(nameof(Shapes))]
    public void At_least_half_the_map_is_nobodys(string shape)
    {
        foreach (var (size, seeds) in new[] { ("small", 3), ("medium", 1), ("large", 1) }) for (ulong seed = 1; seed <= (ulong)seeds; seed++)
        {
            var w = Laid(shape, seed, size); _ = new TurnController(w, Content); var g = w.Galaxy!; int free = g.Systems.Keys.Count(s => w.PlanetHolder(s) == null && NationSystem.Wild(w, s));
            Assert.True(free * 2 >= g.Systems.Count, $"{shape} {size} {seed}: {free} of {g.Systems.Count}");
            var unlit = g.SystemsIn(OpenCountry.Unlit).ToList(); Assert.InRange(unlit.Count, g.Systems.Count / 14, g.Systems.Count / 4); Assert.All(unlit, s => Assert.False(g.OnRoad(s.Id)));
        }
    }

    [Theory, MemberData(nameof(Shapes))]
    public void Every_place_there_is_to_find_has_somewhere_to_be(string shape)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var w = Laid(shape, seed); var u = UnlitSystem.Of(w)!; Assert.True(u.Places.Count >= Content.Growth.Places.Count - 1, $"{shape} {seed}: {u.Places.Count}"); Assert.Equal(u.Places.Count, u.Places.Select(p => p.SystemId).Distinct().Count());
            Assert.All(u.Places, p => Assert.True(u.Dark.Contains(p.SystemId))); Assert.True(u.Herds.Count >= 3); Assert.All(u.Herds, h => Assert.True(UnlitSystem.InUnlit(w, h.SystemId)));
            if (u.BackA.Length > 0) Assert.True(w.Galaxy!.Hops(u.BackA, u.BackB) >= 7);
        }
    }

    [Fact]
    public void A_chart_as_written_has_no_empty_country() { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1); GalaxyGrowth.Grow(w, Content, "small"); Assert.Null(UnlitSystem.Of(w)); Assert.Empty(UnlitSystem.Unknown(w, w.Protagonist!.HouseId) ?? new()); }

    [Fact]
    public void Nothing_is_shown_of_a_star_nobody_has_been_to()
    {
        var w = Laid("spiral", 2); var u = UnlitSystem.Of(w)!; var nodes = GalaxyProjection.Nodes(w).ToDictionary(n => n.SystemId);
        Assert.All(u.Dark, s => { var n = nodes[s]; Assert.True(n.Dark); Assert.Equal(UnlitSystem.Uncharted, n.Name); Assert.Null(n.Deposits); Assert.Null(n.Bodies); }); Assert.DoesNotContain(GalaxyProjection.Lanes(w), l => u.Dark.Contains(l.A) && u.Dark.Contains(l.B));
        Assert.All(w.Galaxy!.Systems.Keys.Where(s => !NationSystem.Wild(w, s)), s => Assert.False(nodes[s].Dark));
    }

    [Fact]
    public void A_ship_charts_where_it_goes_and_goes_one_lane_into_the_dark()
    {
        var w = Laid("spiral", 2); var turn = new TurnController(w, Content); var u = UnlitSystem.Of(w)!; var g = w.Galaxy!; var ctx = new CommandContext(w, new SplitMix64Rng(1));
        string edge = u.Dark.OrderBy(s => s, StringComparer.Ordinal).First(s => UnlitSystem.Edge(w, s)), deep = u.Dark.OrderBy(s => s, StringComparer.Ordinal).First(s => !UnlitSystem.Edge(w, s)), beside = g.Neighbors(edge).First(n => !u.Dark.Contains(n));
        var f = Send(w, beside); f.Loyalty = 90; w.House(f.OwnerId)!.Treasury.Helium3 = 200; var no = new MoveFleetCommand(w.ProtagonistId, f.Id, deep, Content.Fleets).Refusal(ctx); Assert.Contains("no chart of yours", no);
        var go = new MoveFleetCommand(w.ProtagonistId, f.Id, edge, Content.Fleets); Assert.True(go.Refusal(ctx) is null or "" || !go.Refusal(ctx)!.Contains("chart"));
        f.SystemId = edge; UnlitSystem.Tick(w); Assert.False(u.Dark.Contains(edge)); Assert.All(g.Neighbors(edge), n => Assert.False(u.Dark.Contains(n)));
    }

    [Fact]
    public void They_go_to_the_warm_and_go_by_the_dark()
    {
        World Met(bool dark, out Fleet f) { var w = Laid("spiral", 2); var u = UnlitSystem.Of(w)!; var h = u.Herds[0]; f = Send(w, h.SystemId); f.Dark = dark; h.Heard = 1; h.HeardAt = h.SystemId; UnlitSystem.Tick(w); return w; }
        var warm = Met(false, out var a); Assert.Contains(UnlitSystem.MetFlag, warm.WorldFlags); Assert.Equal(a.SystemId, warm.Unlit!.Herds[0].SystemId); int hulls = a.Strength;
        UnlitSystem.Act(warm, "guns", 1, ""); Assert.Equal(hulls - 1, a.Strength); Assert.True(warm.Unlit.Herds[0].Away > warm.Turn); Assert.NotEmpty(warm.Unlit.Lost.Where(l => l.Ours));
        var cold = Met(true, out var b); Assert.DoesNotContain(UnlitSystem.MetFlag, cold.WorldFlags); Assert.Contains(UnlitSystem.PassedFlag, cold.WorldFlags); Assert.Equal(hulls, b.Strength);
    }

    [Theory, MemberData(nameof(Shapes))]
    public void They_never_come_out_onto_the_road_or_beside_a_settled_world(string shape)
    {
        var w = Laid(shape, 3); _ = new TurnController(w, Content); var u = UnlitSystem.Of(w)!; var g = w.Galaxy!; var f = Send(w, g.Systems.Keys.OrderBy(s => s, StringComparer.Ordinal).First(s => NationSystem.Wild(w, s) && g.OnRoad(s))); f.Strength = 60; f.Ships.Clear();
        for (int i = 0; i < 40; i++) { w.Turn++; UnlitSystem.Tick(w); Assert.All(u.Herds, h => Assert.True(NationSystem.Wild(w, h.SystemId) && !g.OnRoad(h.SystemId))); }
        Assert.Equal(60, f.Strength); Assert.InRange(u.Lost.Count, 6, 26);
    }

    [Fact]
    public void Going_dark_is_half_the_pace_and_the_count_of_the_shutter_gives_some_of_it_back()
    {
        var w = Laid("spiral", 2); var ctx = new CommandContext(w, new SplitMix64Rng(1)); string s = w.Unlit!.Herds[0].SystemId; var f = Send(w, s); f.Readiness = 100; f.Supply = 100; string n = w.Galaxy!.Neighbors(s).First(); var pace = new FleetSystem.PaceView(w, Content.Fleets, f.OwnerId);
        int lit = pace.Halves(f, s, n); var dim = new GoDarkCommand(w.ProtagonistId, f.Id, true, Content.Fleets); Assert.Null(dim.Refusal(ctx)); dim.Execute(ctx); Assert.Equal(lit * 2, pace.Halves(f, s, n)); UnlitSystem.Act(w, "shutter", 1, ""); Assert.InRange(pace.Halves(f, s, n), lit + 1, lit * 2 - 1);
        Send(w, w.Galaxy.Capital); Assert.NotNull(new GoDarkCommand(w.ProtagonistId, f.Id, false, Content.Fleets).Refusal(ctx) is null ? "lit" : null); UnlitSystem.Tick(w); Assert.False(f.Dark); Assert.NotNull(dim.Refusal(ctx));
    }

    [Fact]
    public void A_voyage_is_told_and_what_it_found_is_the_houses_when_it_is_home()
    {
        var w = Laid("spiral", 2); var u = UnlitSystem.Of(w)!; var h = w.House(w.Protagonist!.HouseId)!; int had = h.Treasury.Exotics; string far = u.Places.First(p => p.Id == "quiet_yard").SystemId; u.Herds.Clear();
        var f = Send(w, far); w.Turn = 5; UnlitSystem.Tick(w); Assert.NotNull(u.Voyage); Assert.Contains(UnlitSystem.PlacePrefix + "quiet_yard", w.WorldFlags); UnlitSystem.Dealt(w); w.Turn = 6; UnlitSystem.Tick(w); Assert.Contains(UnlitSystem.VoyageFlag, w.WorldFlags); Assert.DoesNotContain(UnlitSystem.PlacePrefix + "quiet_yard", w.WorldFlags);
        UnlitSystem.Act(w, "hold", 4, ""); Assert.Equal(had, h.Treasury.Exotics); Send(w, w.Galaxy!.Capital); w.Turn = 7; UnlitSystem.Tick(w); Assert.Contains(UnlitSystem.HomeFlag, w.WorldFlags); Assert.True(h.Treasury.Exotics >= had + 4); UnlitSystem.Dealt(w); Assert.Null(u.Voyage);
        f = Send(w, far); w.Turn = 9; UnlitSystem.Tick(w); w.Fleets.Remove(f.Id); w.Turn = 10; UnlitSystem.Tick(w); Assert.Contains(UnlitSystem.LostFlag, w.WorldFlags);
    }

    [Fact]
    public void The_way_round_opens_one_lane_and_is_kept_in_a_save()
    {
        var w = Laid("spiral", 2); var u = UnlitSystem.Of(w)!; if (u.BackA.Length == 0) return; int lanes = w.Galaxy!.Lanes.Count; UnlitSystem.Act(w, "back", 1, ""); UnlitSystem.Act(w, "back", 1, "");
        Assert.Equal(lanes + 1, w.Galaxy.Lanes.Count); Assert.Equal(1, w.Galaxy.Hops(u.BackA, u.BackB)); var b = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.True(b.Unlit!.BackOpen); Assert.Contains(b.Galaxy!.Lanes, l => l.Back); Assert.Equal(u.Dark.Count, b.Unlit.Dark.Count); Assert.Equal(u.Places.Count, b.Unlit.Places.Count);
    }

    [Fact]
    public void Every_place_and_every_turn_of_it_has_its_report()
    {
        var flags = Content.Events.SelectMany(e => e.Conditions).OfType<WorldFlagCondition>().Where(c => c.Value).Select(c => c.Flag).ToHashSet();
        Assert.All(Content.Growth.Places, p => Assert.Contains(UnlitSystem.PlacePrefix + p.Id, flags)); Assert.All(Content.Events.Where(e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag.StartsWith(UnlitSystem.PlacePrefix) || c.Flag is UnlitSystem.MetFlag or UnlitSystem.PassedFlag or UnlitSystem.VoyageFlag or UnlitSystem.HomeFlag or UnlitSystem.LostFlag)), e => Assert.True(e.Moment, e.Id));
        foreach (var f in new[] { UnlitSystem.MetFlag, UnlitSystem.PassedFlag, UnlitSystem.VoyageFlag, UnlitSystem.HomeFlag, UnlitSystem.LostFlag }) Assert.Contains(f, flags);
    }
}
