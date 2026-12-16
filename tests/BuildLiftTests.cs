using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What a building's prosperity lifts (docs/ALIVE_PLAN.md, item 4; the persona round 5, the economic player: "world buildings
/// pay back in 12 to 27 years" on their own line, while each lifts where the world's prosperity settles, which scales the world's own
/// line and the house's ventures in its system).</summary>
public class BuildLiftTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (TurnController tc, World w, House mine, Holding home) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var mine = w.House(w.Protagonist!.HouseId)!;
        var home = w.HoldingsOf(mine.Id).Where(h => h.IsPlanet).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        return (tc, w, mine, home);
    }
    private static double Lines(World w, Economy eco, Ledger l, Holding home) =>
        l.Lines.Where(x => x.Source == home.Name).Sum(x => Math.Max(0, x.Delta.Credits) + Math.Max(0, x.Delta.Materials) * Economy.WorthOf(w, Resource.Materials))
        + w.Businesses.Values.Where(b => b.OwnerId == home.OwnerId && b.SystemId == home.SystemId && b.CompanyId.Length == 0).Sum(b => { var v = eco.VentureLine(w, b); return Math.Max(0, v.Credits) + Math.Max(0, v.Materials) * Economy.WorthOf(w, Resource.Materials); });

    [Fact]
    public void A_building_lifts_the_world_by_what_its_prosperity_brings_once_the_world_has_climbed()
    {
        var (tc, w, mine, home) = Start(); var eco = tc.Economy!;
        int target = eco.ProsperityTarget(w, home); Assert.True(target < 97, $"the home world settles at {target}");
        home.Prosperity = target;   // settled where it settles
        var ledger = eco.Compute(w, mine.Id);
        var def = Content.Holdings.Buildings.First(b => !b.Megastructure && b.RequiresDeposit == null && b.Yield.Credits > b.Upkeep.Credits && b.FitsSpecialization(home.Specialization) && !home.Buildings.Contains(b.Id));
        var plain = BuildYields.OfBuilding(w, home, def);
        var y = BuildYields.Lifted(w, eco, ledger, mine.Id, home, Economy.ProsperityPerBuilding, plain);
        Assert.Equal(target, y.LiftFrom); Assert.Equal(target + Economy.ProsperityPerBuilding, y.LiftTo); Assert.True(y.Lifts); Assert.True(y.Lift > 0);
        // the payback counts the lift, and comes sooner than on the building's own line
        Assert.Equal(y.PerYearExact + y.LiftExact, y.AllExact);
        Assert.True(y.Payback < plain.Payback, $"{y.Payback} against {plain.Payback}");
        Assert.Equal(y.CostWorth / (y.Worth + y.Lift), y.Payback, 9);
        // and the lift is what the world's own line and the ventures bring more, the world at its new height
        double before = Lines(w, eco, ledger, home);
        home.Prosperity = y.LiftTo;
        double after = Lines(w, eco, eco.Compute(w, mine.Id), home);
        int lines = 1 + w.Businesses.Values.Count(b => b.OwnerId == mine.Id && b.SystemId == home.SystemId);
        Assert.InRange(after - before - y.Lift, -lines, lines);   // each line is rounded to the hundred
        string says = BuildYields.LiftSays(w, home, y, Economy.ProsperityPerBuilding);
        Assert.StartsWith($"{home.Name}'s prosperity settles at {y.LiftTo}, not {y.LiftFrom}: {Money.SignedExact(y.LiftExact)} a year on the world's own line", says);
    }

    [Fact]
    public void A_building_that_lifts_a_world_to_thriving_says_it_draws_people()
    {
        // docs/ALIVE_PLAN.md, item 4: growth from a building. A thriving world (Economy.ThrivingAt) has a point more of growth a year.
        var (tc, w, mine, home) = Start(); var eco = tc.Economy!;
        var spec = Content.Holdings.Spec(home.Specialization)!;
        var y = new BuildYield(new Resources(), new Resources(), new Resources { Credits = 1 }, 1, 10) { Lift = 1, LiftFrom = Economy.ThrivingAt - 2, LiftTo = Economy.ThrivingAt + 1 };
        string says = BuildYields.LiftSays(w, home, y, Economy.ProsperityPerBuilding, null, Content.Holdings);
        if (spec.PopGrowth > 0) Assert.EndsWith($"; and thriving at {Economy.ThrivingAt}, it draws people: a point more of growth a year", says);
        else Assert.DoesNotContain("draws people", says);
        var below = y with { LiftTo = Economy.ThrivingAt - 1 };
        Assert.DoesNotContain("draws people", BuildYields.LiftSays(w, home, below, Economy.ProsperityPerBuilding, null, Content.Holdings));
        // and the growth rule reads the same threshold
        home.Prosperity = Economy.ThrivingAt - 1; home.Unrest = 0; int under = eco.GrowthPoints(w, home, mine.Id, spec);
        home.Prosperity = Economy.ThrivingAt; Assert.Equal(under + (spec.PopGrowth > 0 ? 1 : 0), eco.GrowthPoints(w, home, mine.Id, spec));
    }

    [Fact]
    public void A_world_at_the_height_is_lifted_by_nothing_and_says_so()
    {
        var (tc, w, mine, home) = Start(); var eco = tc.Economy!;
        var ledger = eco.Compute(w, mine.Id);
        while (eco.ProsperityTarget(w, home) < 100) home.Buildings.Add("granary_relief");   // buildings enough that it settles at the height
        var y = BuildYields.Lifted(w, eco, ledger, mine.Id, home, Economy.ProsperityPerBuilding, new BuildYield(new Resources(), new Resources(), new Resources { Credits = 1 }, 1, 10));
        Assert.False(y.Lifts); Assert.Equal(0, y.Lift); Assert.Equal(10, y.PaybackYears);
        Assert.Contains("already settles at 100, the height", BuildYields.LiftSays(w, home, y, Economy.ProsperityPerBuilding));
    }

    [Fact]
    public void A_work_in_another_house_system_lifts_only_the_house_ventures_there()
    {
        var (tc, w, mine, _) = Start(); var eco = tc.Economy!;
        var theirs = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != mine.Id && w.House(h.OwnerId) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First(h => eco.ProsperityTarget(w, h) < 95);
        var ledger = eco.Compute(w, mine.Id);
        var y = BuildYields.Lifted(w, eco, ledger, mine.Id, theirs, 5, new BuildYield(new Resources(), new Resources(), new Resources(), 0, 10));
        bool mineThere = w.Businesses.Values.Any(b => b.OwnerId == mine.Id && b.SystemId == theirs.SystemId && b.CompanyId.Length == 0);
        Assert.Equal(mineThere, y.Lift > 0);   // none of their world's own line comes to you
    }
}
