using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The shapes of the galaxy (docs/GALAXY_SHAPES.md): every saga's map is laid out from its seed, off the middle, with few ways between the
/// realms and one road from end to end.</summary>
public class GalaxyShapeTests
{
    private static readonly string Root = ContentLocator.FindContentDir(); private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World Laid(string shape, ulong seed, string size = "small") { var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), seed); GalaxyGrowth.Grow(w, Content, size, shape); return w; }
    public static IEnumerable<object[]> Shapes => GalaxyLayout.Shapes.Select(s => new object[] { s });

    private static int Crossed(Galaxy g)
    {
        double Side(StarSystem a, StarSystem b, StarSystem c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); int n = 0; var ls = g.Lanes;
        for (int i = 0; i < ls.Count; i++) for (int j = i + 1; j < ls.Count; j++)
        {
            if (new[] { ls[i].A, ls[i].B }.Intersect(new[] { ls[j].A, ls[j].B }).Any()) continue; var (p, q, r, s) = (g.Systems[ls[i].A], g.Systems[ls[i].B], g.Systems[ls[j].A], g.Systems[ls[j].B]);
            if (Side(p, q, r) * Side(p, q, s) < 0 && Side(r, s, p) * Side(r, s, q) < 0) n++;
        }
        return n;
    }

    [Theory, MemberData(nameof(Shapes))]
    public void A_galaxy_of_any_shape_is_whole_and_every_land_in_it_is_one_piece(string shape)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var g = Laid(shape, seed).Galaxy!; Assert.Equal(shape, g.Shape); Assert.InRange(g.Systems.Count, 236, 250); Assert.Empty(g.Problems()); Assert.Equal(0, Crossed(g));
            Assert.All(g.Systems.Keys, s => Assert.True(g.Hops(g.Capital, s) >= 0, $"{shape} {seed}: {s} is cut off"));
            foreach (var r in g.Regions) { var mine = g.SystemsIn(r.Id).Select(s => s.Id).ToHashSet(); Assert.All(mine, s => Assert.True(g.Hops(mine.First(), s, x => !mine.Contains(x)) >= 0, $"{shape} {seed}: {r.Id} is in pieces")); }
        }
    }

    [Theory, MemberData(nameof(Shapes))]
    public void Few_ways_join_the_realms_and_the_keys_are_few_and_apart(string shape)
    {
        var g = Laid(shape, 2).Galaxy!; int doors = g.Lanes.Count(l => (g.RingOf(l.A) == Ring.Beyond) != (g.RingOf(l.B) == Ring.Beyond)); Assert.InRange(doors, 1, 12);
        var keys = g.Chokepoints(); Assert.InRange(keys.Count, 8, g.Systems.Count / 8); Assert.DoesNotContain(keys, k => g.Neighbors(k).Any(keys.Contains)); Assert.Contains(keys, g.OnRoad);
    }

    /// <summary>The Road is the Reach's own (docs/GREAT_ROAD.md): it goes on past the capital both ways, and through the Reach's land.</summary>
    [Theory, MemberData(nameof(Shapes))]
    public void The_road_never_stops_at_the_capital_nor_passes_the_reach_by(string shape)
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var g = Laid(shape, seed).Galaxy!; var line = g.RoadLine(); Assert.NotEqual(g.Capital, line[0]); Assert.NotEqual(g.Capital, line[^1]);
            Assert.True(line.Count(s => g.RingOf(s) != Ring.Beyond) >= GalaxyLayout.RoadInReach, $"{shape} {seed}");
        }
    }

    [Theory, MemberData(nameof(Shapes))]
    public void One_road_runs_through_the_court_with_two_ends(string shape)
    {
        var g = Laid(shape, 1).Galaxy!; var road = g.Lanes.Where(l => l.Road).ToList(); Assert.True(road.Count >= 20); Assert.True(g.OnRoad(g.Capital));
        var ends = road.SelectMany(l => new[] { l.A, l.B }).GroupBy(s => s).ToList(); Assert.Equal(2, ends.Count(e => e.Count() == 1)); Assert.All(ends, e => Assert.InRange(e.Count(), 1, 2));
    }

    [Fact]
    public void The_seed_makes_the_map_and_another_makes_another()
    {
        string Of(ulong seed) => string.Join(";", Laid("random", seed).Galaxy!.Systems.Values.OrderBy(s => s.Id, StringComparer.Ordinal).Select(s => $"{s.Id}{s.X},{s.Y}"));
        Assert.Equal(Of(5), Of(5)); Assert.NotEqual(Of(5), Of(6));
        Assert.True(Enumerable.Range(1, 12).Select(s => Laid("random", (ulong)s).Galaxy!.Shape).Distinct().Count() >= 3);
    }

    [Fact]
    public void The_reach_is_seldom_in_the_middle()
    {
        int off = 0, all = 0;
        foreach (var shape in GalaxyLayout.Shapes) for (ulong seed = 1; seed <= 4; seed++)
        {
            var g = Laid(shape, seed).Galaxy!; var s = g.Systems.Values; double cx = (s.Min(x => x.X) + s.Max(x => x.X)) / 2, cy = (s.Min(x => x.Y) + s.Max(x => x.Y)) / 2, half = Math.Max(s.Max(x => x.X) - cx, s.Max(x => x.Y) - cy);
            var mine = s.Where(x => g.RingOf(x.Id) != Ring.Beyond).ToList(); all++; if (Math.Sqrt(Math.Pow(mine.Average(x => x.X) - cx, 2) + Math.Pow(mine.Average(x => x.Y) - cy, 2)) > half * 0.25) off++;
        }
        Assert.True(off * 10 >= all * 7, $"{off} of {all}");
    }

    [Fact]
    public void Each_nation_has_a_march_in_the_reach_and_its_worlds_where_it_should()
    {
        var w = Laid("spiral", 3); var g = w.Galaxy!;
        foreach (var d in Content.Nations.Defs) { var m = NationSystem.Marches(w, d); Assert.NotEmpty(m); Assert.All(m, s => Assert.NotEqual(Ring.Beyond, g.RingOf(s))); }
    }

    [Fact]
    public void The_road_is_the_quick_way_and_its_keys_pay_double()
    {
        var w = Laid("road", 1); var g = w.Galaxy!; var pace = new FleetSystem.PaceView(w, Content.Fleets, "castellan"); var far = g.Lanes.First(l => l.Road && g.RingOf(l.A) == Ring.Beyond && g.RingOf(l.B) == Ring.Beyond);
        Assert.Equal(FleetSystem.MainLane, pace.Kind(far.A, far.B)); var off = g.Lanes.First(l => !l.Road && g.RingOf(l.A) == Ring.Beyond && g.RingOf(l.B) == Ring.Beyond); Assert.Equal(FleetSystem.CommonLane, pace.Kind(off.A, off.B));
        Assert.Equal(Economy.TollCredits * 2, Economy.TollAt(w, far.A)); Assert.Equal(Economy.TollCredits, Economy.TollAt(w, g.Systems.Keys.First(s => !g.OnRoad(s))));
    }

    [Fact]
    public void What_a_house_feeds_is_the_same_asked_at_once_or_one_by_one()
    {
        var w = Laid("ring", 2); var turn = new TurnController(w, Content);
        foreach (var house in w.Houses.Keys.OrderBy(k => k, StringComparer.Ordinal).Take(12)) { var fed = turn.Fleets.Supplied(w, house); Assert.All(w.Galaxy!.Systems.Keys, s => Assert.Equal(turn.Fleets.InSupply(w, house, s), fed.Contains(s))); }
    }

    [Fact]
    public void A_course_follows_the_lanes_and_bends_to_the_road()
    {
        var g = Laid("rifts", 2).Galaxy!; int bent = 0; var all = g.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        for (int i = 0; i + 40 < all.Count; i += 3)
        {
            var p = g.Path(all[i], all[i + 40]); Assert.Equal(all[i], p[0]); Assert.Equal(all[i + 40], p[^1]); foreach (var (a, b) in p.Zip(p.Skip(1))) Assert.Contains(b, g.Neighbors(a));
            int hops = g.Hops(all[i], all[i + 40]); Assert.InRange(p.Count - 1, hops, hops * 3 / 2); if (p.Zip(p.Skip(1)).Count(x => g.IsRoad(x.First, x.Second)) > 0) bent++;
        }
        Assert.True(bent > 10);
    }

    [Fact]
    public void A_laid_out_map_is_kept_in_the_save_and_grows_to_any_size()
    {
        var w = Laid("islands", 4, "large"); var g = w.Galaxy!; Assert.True(g.Systems.Count > 190); Assert.Equal(0, Crossed(g)); Assert.All(g.Systems.Keys, s => Assert.True(g.Hops(g.Capital, s) >= 0));
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)).Galaxy!; Assert.Equal("islands", back.Shape); Assert.Equal(g.Lanes.Count(l => l.Road), back.Lanes.Count(l => l.Road)); Assert.Equal(g.Marches.Count, back.Marches.Count); Assert.Equal(g.Chokepoints().OrderBy(x => x), back.Chokepoints().OrderBy(x => x));
    }

    [Fact]
    public void The_chart_as_written_is_left_alone()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1); double x = w.Galaxy!.Systems[w.Galaxy.Capital].X; GalaxyGrowth.Grow(w, Content, "small");
        Assert.Equal("", w.Galaxy.Shape); Assert.Equal(x, w.Galaxy.Systems[w.Galaxy.Capital].X); Assert.DoesNotContain(w.Galaxy.Lanes, l => l.Road);
    }
}
