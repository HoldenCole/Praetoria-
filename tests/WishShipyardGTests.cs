using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Wish 11 of the persona playtest (P5): a real shipyard reached from the fleet. The shipyard is read only (<see cref="Shipyard"/>);
/// what it offers is the engine's own orders, so each berth must say what the order says, and the hulls must go where the yard said.</summary>
public class WishShipyardGTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, CommandContext ctx) Fresh(string scenario = "academy_crucible", ulong seed = 1)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        return (w, new CommandContext(w, TestContent.Rng()));
    }

    private static void Rich(House house) { var t = house.Treasury; t.Credits = 500; t.Materials = 400; t.Manpower = 200; t.Exotics = 10; t.RareEarths = 20; t.Isotopes = 20; }

    [Theory]
    [InlineData("academy_crucible")]
    [InlineData("the_old_lion")]
    [InlineData("the_fallen_house")]
    [InlineData("the_new_man")]
    [InlineData("the_circling_heir")]
    public void TheYards_AreTheHousesWorlds_AndEachBerthSaysWhatTheOrderWouldSay(string scenario)
    {
        var (w, ctx) = Fresh(scenario);
        var p = w.Protagonist!; var house = w.House(p.HouseId)!;
        var view = Shipyard.Of(w, Content, ctx);

        Assert.Equal(w.HoldingsOf(house.Id).Where(h => h.SystemId.Length > 0).Select(h => h.Id).OrderBy(x => x, StringComparer.Ordinal), view.Yards.Select(y => y.HoldingId));
        Assert.Equal(Content.ShipClasses.Defs.Select(c => c.Id), view.Classes.Select(c => c.Id));
        foreach (var y in view.Yards)
            foreach (var cls in Content.ShipClasses.Defs)
            {
                var berth = y.Berth(cls.Id)!;
                Assert.Equal(new RaiseFleetCommand(p.Id, y.HoldingId, Content.Fleets, Content.ShipClasses, cls.Id, Content.Titles).Refusal(ctx), berth.Refusal);
                Assert.Equal(berth.Refusal == null ? RaiseFleetCommand.Affordable(house.Treasury, cls, Shipyard.MostInOneOrder) : 0, berth.Affordable);
            }
        foreach (var f in view.Fleets)
            Assert.Equal(new RefitFleetCommand(p.Id, f.FleetId).Refusal(ctx), f.RefitRefusal);
    }

    [Fact]
    public void EachClass_SaysWhatItCostsGivesAndNeeds()
    {
        var (w, ctx) = Fresh();
        var view = Shipyard.Of(w, Content, ctx);
        var frigate = view.Class("frigate")!; var def = Content.ShipClasses.ById("frigate")!;
        Assert.Equal((def.Attack, def.Defense, def.Cost.Materials, def.Upkeep.Credits), (frigate.Attack, frigate.Defense, frigate.Cost.Materials, frigate.Upkeep.Credits));
        Assert.Equal("", frigate.Needs);
        var carrier = view.Class("carrier")!;
        Assert.Contains("a shipyard world", carrier.Needs);
        Assert.Contains("the rank of", carrier.Needs);
        Assert.Contains("on the slips", Shipyard.HowLong);   // round 1, J-05: each class takes its time, and the yard keeps a queue
        Assert.Contains("half a year", frigate.Build); Assert.Equal(6, frigate.Months);
    }

    [Fact]
    public void HullsLaidDownAtAYard_JoinTheSquadronTheYardNamed_AndTheYearsLinesSaySo()
    {
        var (w, ctx) = Fresh();
        var p = w.Protagonist!; var house = w.House(p.HouseId)!; Rich(house);
        var view = Shipyard.Of(w, Content, ctx);
        var yard = view.Yards.First(y => y.Berth("frigate")!.Refusal == null);
        var into = RaiseFleetCommand.Receiving(w, house.Id, yard.SystemId);
        if (into == null)   // put one of the house's squadrons there, so this test is of joining one
        {
            into = w.Fleets.Values.First(f => f.OwnerId == house.Id && !f.Office && f.LevyOf.Length == 0); into.SystemId = yard.SystemId; into.DestinationId = "";
            view = Shipyard.Of(w, Content, ctx); yard = view.ById(yard.HoldingId)!;
        }
        Assert.Equal(into.Id, yard.JoinsFleetId);
        Assert.Contains(into.Name, yard.Joins);
        int before = into.Strength;
        Assert.True(new CommandExecutor().TryExecute(new RaiseFleetCommand(p.Id, yard.HoldingId, Content.Fleets, Content.ShipClasses, "frigate", Content.Titles, 3), ctx));
        // round 1, J-05: they go on the slips, and the yard's queue says when they will be ready; they join as the year turns
        Assert.Equal(before, w.Fleets[into.Id].Strength);
        var slip = Assert.Single(Shipyard.Of(w, Content, ctx).Slips); Assert.Equal("3 frigates", slip.What); Assert.Equal($"the summer of year {w.Turn}", slip.Ready);
        Assert.Contains(Shipyard.Of(w, Content, ctx).ThisYear, t => t.StartsWith(house.Name + " lays down 3 frigates at " + yard.Name, StringComparison.Ordinal));
        new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses).Yards(w);
        Assert.Equal(before + 3, w.Fleets[into.Id].Strength);
        var after = Shipyard.Of(w, Content, ctx);
        Assert.Contains(after.ThisYear, t => t.StartsWith(into.Name + " takes on 3 frigates at " + yard.Name, StringComparison.Ordinal));
    }

    [Fact]
    public void AtAYardWithNoSquadron_TheYardSaysANewOneIsFounded_AndOneIs()
    {
        var (w, ctx) = Fresh();
        var p = w.Protagonist!; var house = w.House(p.HouseId)!; Rich(house);
        var yard = Shipyard.Of(w, Content, ctx).Yards.First(y => y.Berth("corvette")!.Refusal == null);
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house.Id && f.SystemId == yard.SystemId).ToList()) f.SystemId = "elsewhere";
        yard = Shipyard.Of(w, Content, ctx).ById(yard.HoldingId)!;
        Assert.Null(yard.JoinsFleetId);
        Assert.Contains("new squadron", yard.Joins);
        var had = w.Fleets.Keys.ToHashSet();
        Assert.True(new CommandExecutor().TryExecute(new RaiseFleetCommand(p.Id, yard.HoldingId, Content.Fleets, Content.ShipClasses, "corvette", Content.Titles), ctx));
        new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses).Yards(w);   // round 1, J-05: built through the year as it turns
        var made = w.Fleets[Assert.Single(w.Fleets.Keys.Except(had))];
        Assert.Equal((yard.SystemId, Shipyard.NewSquadronReadiness, 1), (made.SystemId, made.Readiness, made.Strength));
        Assert.Contains(Shipyard.Of(w, Content, ctx).ThisYear, t => t.StartsWith(house.Name + " lays down a squadron at " + yard.Name, StringComparison.Ordinal));
    }

    [Fact]
    public void AFleetAtAYard_IsRefittedFromIt_AndOneUnderWayIsNot()
    {
        var (w, ctx) = Fresh();
        var p = w.Protagonist!; var house = w.House(p.HouseId)!; Rich(house);
        var yard = Shipyard.Of(w, Content, ctx).Yards[0];
        var f = w.Fleets.Values.First(x => x.OwnerId == house.Id && !x.Office && x.LevyOf.Length == 0);
        f.SystemId = yard.SystemId; f.DestinationId = ""; f.Readiness = 40; f.LaidUp = false;
        var seen = Shipyard.Of(w, Content, ctx).Fleets.Single(x => x.FleetId == f.Id);
        Assert.True(seen.AtYard);
        Assert.Null(seen.RefitRefusal);
        Assert.Equal(RefitFleetCommand.MaterialsPerHull * f.Strength, seen.RefitMaterials);
        Assert.Equal(yard.HoldingId, Shipyard.Of(w, Content, ctx).Pick(f.SystemId)!.HoldingId);   // opened from this fleet, the yard is the one it lies at

        Assert.True(new CommandExecutor().TryExecute(new RefitFleetCommand(p.Id, f.Id), ctx));
        Assert.Equal(100, f.Readiness);
        Assert.Contains(Shipyard.Of(w, Content, ctx).ThisYear, t => t.StartsWith(f.Name + " is refitted at", StringComparison.Ordinal));

        f.Readiness = 40; f.DestinationId = w.Galaxy!.Systems.Keys.First(s => s != f.SystemId);
        seen = Shipyard.Of(w, Content, ctx).Fleets.Single(x => x.FleetId == f.Id);
        Assert.False(seen.AtYard);
        Assert.StartsWith("it is under way", seen.RefitRefusal);
    }
}
