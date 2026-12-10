using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The players' wish 14 (the reader of science fiction's S10, docs/ECONOMY.md "The scale of things"): a hull priced against
/// the works a reader weighs it by, and the price said all in beside the bundle; the people of the Reach in a believable range over
/// thirty years, a settled world never doubling in a few years whatever its laws; and a word in the glossary on why a lane takes a
/// year and what helium-3 is for, which the engine bears out.</summary>
public class WishScaleDTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc) Start(string scenario, int seed)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
        return (w, new TurnController(w, Content));
    }

    /// <summary>A bundle all in at the market's usual prices, in credits (`praetoria scale` reckons it the same way).</summary>
    private static double AllIn(Resources cost)
    {
        double sum = cost.Credits * 100.0;
        foreach (var r in Resource.All.Where(r => r != Resource.Credits))
            sum += cost.Get(r) * 100.0 * (Content.Market.Goods.FirstOrDefault(g => g.Id == r)?.Base ?? (r == Resource.Influence ? 4 : 0));
        return sum;
    }

    [Fact]
    public void A_hull_is_priced_against_the_works_a_reader_weighs_it_by_as_the_docs_say()
    {
        var hulls = Content.ShipClasses.Defs.ToList();
        double Hull(string id) => AllIn(Content.ShipClasses.Resolve(id).Cost);
        double Work(string id) => AllIn(Content.Holdings.Works.Single(x => x.Id == id).Cost);
        double barracks = Work("barracks_quarter"), slipways = Work("slipways");
        double cheapestBuilding = Content.Holdings.Buildings.Min(b => AllIn(b.Cost));
        double leastGreatWork = Content.Holdings.Works.Where(x => x.IsMegastructure).Min(x => AllIn(x.Cost));

        // each class dearer than the one before it, and dearer for each point of attack and defence it brings: a heavy hull is bought
        // for what it carries in one place under one commander, not because it is cheap
        for (int i = 1; i < hulls.Count; i++)
        {
            Assert.True(AllIn(hulls[i].Cost) > AllIn(hulls[i - 1].Cost), $"{hulls[i].Name} is not dearer than {hulls[i - 1].Name}");
            Assert.True(AllIn(hulls[i].Cost) / (hulls[i].Attack + hulls[i].Defense) >= AllIn(hulls[i - 1].Cost) / (hulls[i - 1].Attack + hulls[i - 1].Defense),
                $"{hulls[i].Name} is cheaper a point than {hulls[i - 1].Name}");
        }
        // the ratios of docs/ECONOMY.md: a corvette under the cheapest building; a cruiser more than a barracks quarter and the slipways
        // that lay its keel, but not half as much again; a battleship about three barracks quarters, and under the least great work
        Assert.True(Hull("corvette") < cheapestBuilding, $"a corvette {Hull("corvette"):N0} against the cheapest building {cheapestBuilding:N0}");
        Assert.InRange(Hull("cruiser") / barracks, 1.0, 1.5);
        Assert.True(Hull("cruiser") > slipways, $"a cruiser {Hull("cruiser"):N0} against the slipways {slipways:N0}");
        Assert.InRange(Hull("battleship") / barracks, 2.5, 3.5);
        Assert.True(Hull("battleship") < leastGreatWork, $"a battleship {Hull("battleship"):N0} against the least great work {leastGreatWork:N0}");
    }

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_new_man")]
    public void The_shipyard_says_a_hull_s_price_all_in_as_the_build_table_says_a_building_s(string scenario)
    {
        var (w, tc) = Start(scenario, 1); tc.BeginTurn();
        var m = CourtProjection.Build(tc, Content);
        var ships = m.Holdings.SelectMany(h => h.Ships).ToList();
        if (ships.Count == 0) return;   // a landless start has no yard
        foreach (var s in ships)
        {
            var cls = Content.ShipClasses.Resolve(s.ClassId);
            // the same reckoning as a building's cost in the build table (BuildYields.CostWorth) and a work's on the system panel
            Assert.Contains($"{CourtProjection.Bundle(cls.Cost)}: about {Money.Show(Economy.WorthOf(w, cls.Cost))} in all at this year's prices", s.Label);
            Assert.DoesNotContain("—", s.Label);
        }
    }

    [Fact]
    public void A_settled_world_grows_three_in_the_hundred_of_its_points_at_most_and_a_colony_fills_as_before()
    {
        // a world of 40 at the growth of nine (every law, estate and edict that speeds it, and a thriving world): 1.2 of a point a year,
        // where before it was 3.6, and its citizens (the square of the points) six in the hundred more, not nineteen
        var settled = new Holding { Population = 40 };
        int whole = Economy.Grow(settled, 9);
        Assert.Equal(1, whole); Assert.Equal(20, settled.GrowthCarry);
        // at the growth of two it is what it was: 0.8 of a point (docs/PERSONA_PLAYTEST.md B13)
        var usual = new Holding { Population = 40 }; Economy.Grow(usual, 2); Assert.Equal(80, usual.GrowthCarry);
        // a colony under the settlers' floor fills as before: a quarter of a point for each point of growth
        var colony = new Holding { Population = 10 }; Assert.Equal(1, Economy.Grow(colony, 4)); Assert.Equal(0, colony.GrowthCarry);
        // and a world that shrinks is not held back: a law that slows it slows it by the same share as before
        var shrinking = new Holding { Population = 40 }; Assert.Equal(-4, Economy.Grow(shrinking, -9)); Assert.Equal(40, shrinking.GrowthCarry);
    }

    [Theory]
    [InlineData("the_old_lion", 1)]
    [InlineData("the_new_man", 2)]
    public void The_people_of_the_Reach_stay_in_a_believable_range_over_thirty_years(string scenario, int seed)
    {
        var (w, tc) = Start(scenario, seed);
        var history = new Dictionary<string, List<(int year, long citizens, int points, bool besieged)>>();
        void Count(int year)
        {
            foreach (var h in w.Holdings.Values.Where(h => h.IsPlanet && !World.Outsider(h.OwnerId)))
            {
                if (!history.TryGetValue(h.Id, out var l)) history[h.Id] = l = new();
                l.Add((year, Census.Citizens(w, h), h.Population, w.Sieges.ContainsKey(h.Id)));
            }
        }
        Count(0);
        for (int y = 1; y <= 30 && !w.IsDynastyDead; y++)
        {
            foreach (var i in tc.BeginTurn()) if (tc.Offer(i).FirstOrDefault(o => o.Available) is { } c) tc.Resolve(i, c.Choice.Id);
            tc.EndTurn(); Count(y);
        }
        Assert.False(w.IsDynastyDead);

        // no world past fifteen billion (the largest measured is 12.1 billion, and Earth holds eight)
        var every = history.Values.SelectMany(l => l).ToList();
        Assert.True(every.Max(x => x.citizens) <= 15_000_000_000, $"a world of {Census.Say(every.Max(x => x.citizens))}");
        // the Reach grows by half again to three times in thirty years: two to three in the hundred a year, a frontier filling
        long reach0 = history.Values.Sum(l => l[0].year == 0 ? l[0].citizens : 0), reach30 = history.Values.Sum(l => l[^1].year == 30 ? l[^1].citizens : 0);
        Assert.InRange(reach30 / (double)reach0, 1.5, 3.0);
        // the middle world at thirty years holds between three hundred million and three billion
        var at30 = history.Values.Where(l => l[^1].year == 30 && l[^1].citizens > 0).Select(l => l[^1].citizens).OrderBy(x => x).ToList();
        Assert.InRange(at30[at30.Count / 2], 300_000_000L, 3_000_000_000L);
        // a world of a billion or more never grows by more than seven tenths in seven years (B13 was 842 million to 2.16 billion in
        // seven, and with every growth law a world of 2.62 billion became 5.7 billion in seven before the cap); and a world under a
        // siege never grows
        foreach (var (id, l) in history)
            for (int i = 0; i < l.Count; i++)
            {
                if (i > 0 && l[i - 1].besieged) Assert.True(l[i].points <= l[i - 1].points, $"{id} grew under a siege in year {l[i].year}");
                int j = l.FindIndex(x => x.year == l[i].year + 7);
                if (j >= 0 && l[i].citizens >= 1_000_000_000)
                    Assert.True(l[j].citizens <= l[i].citizens * 1.7, $"{id}: {Census.Say(l[i].citizens)} in year {l[i].year}, {Census.Say(l[j].citizens)} seven years on");
            }
    }

    [Fact]
    public void The_glossary_says_why_a_lane_takes_a_month_and_what_helium_3_is_for_and_the_engine_bears_it_out()
    {
        var lane = Assert.Single(Content.Academy.Glossary, t => t.Id == "lane");
        var helium = Assert.Single(Content.Academy.Glossary, t => t.Id == "helium_3");
        Assert.Equal("Lane", Content.Academy.Find("lane")[0].Term); Assert.Equal("Helium-3", Content.Academy.Find("helium")[0].Term);
        Assert.Equal("galaxy", lane.Where); Assert.Equal("military", helium.Where);
        foreach (var t in new[] { lane, helium })
        {
            Assert.DoesNotContain("—", t.Means);
            foreach (var word in new[] { "god", "temple", "priest", "faith", "pray", "holy", "sacred", "church", "worship", "divine" })
                Assert.DoesNotContain(word, t.Means.Split(' ', ',', '.', ';', ':').Select(x => x.ToLowerInvariant()));
        }
        Assert.Contains("a lane between worlds of the core and middle rings takes a month", lane.Means);   // round 1, J-01, and the pace of content/fleets/rules.json (monthsMainLane)
        Assert.Contains("a hull laid up burns none", helium.Means);

        // a fleet sent one lane is there within the year, and one sent two lanes takes the months of both lanes (round 1, J-01: the pace;
        // MoveFleetCommand: the voyage is the lanes it crosses, each in the months its lane takes)
        var (w, tc) = Start("the_old_lion", 1); tc.BeginTurn();
        string mine = w.Protagonist!.HouseId;
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == mine && !f.Moving && f.Strength > 0).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        string from = fleet.SystemId;
        var g = w.Galaxy!;
        var near = g.Systems.Keys.Where(s => g.Hops(from, s) == 1).OrderBy(s => s, StringComparer.Ordinal).First();
        var far = g.Systems.Keys.Where(s => g.Hops(from, s) == 2).OrderBy(s => s, StringComparer.Ordinal).First();
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.True(new CommandExecutor().TryExecute(new MoveFleetCommand(w.ProtagonistId, fleet.Id, near, Content.Fleets), ctx));
        Assert.Equal(1, fleet.Eta); Assert.Single(fleet.Route);
        fleet.DestinationId = ""; fleet.Eta = 0; fleet.Voyage = 0; fleet.Route.Clear();   // called back before it sails, and sent further
        new MoveFleetCommand(w.ProtagonistId, fleet.Id, far, Content.Fleets).Execute(ctx);
        var legs = FleetSystem.Plan(w, Content.Fleets, fleet, far); Assert.Equal(2, legs.Count); Assert.Equal(2, fleet.Route.Count);
        Assert.Equal(FleetSystem.YearsOf(legs), fleet.Eta);

        // and every navy of two hulls or more burns helium-3 every year, whether it sails or lies in port; a hull laid up burns none
        int burn = FleetSystem.FuelBillFor(w, mine, Content.Fleets.FuelHullsPerUnit);
        Assert.True(burn > 0, "the old lion's navy burns nothing");
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine)) f.LaidUp = true;
        Assert.Equal(0, FleetSystem.FuelBillFor(w, mine, Content.Fleets.FuelHullsPerUnit));
    }
}
