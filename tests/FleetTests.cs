using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Galaxy;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The fleet layer (GDD §6/§8/§19): transit along lanes, upkeep, incursions, raising ships, and the
/// protagonist house's reported, decaying intel on rival fleets.</summary>
public class FleetTests
{
    private static (ContentDatabase content, World world) Fresh(string scenario = "academy_crucible", ulong seed = 1)
    {
        var root = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(root);
        return (content, WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, scenario, includeBaseline: false), seed));
    }

    [Fact]
    public void ScenarioFleets_LoadIntoTheirSystems_AndRulesLoad()
    {
        var (content, w) = Fresh();
        Assert.Equal(4, w.Fleets.Count);
        Assert.Equal("tessaly", w.Fleets["fleet_vega"].SystemId);
        Assert.Equal(6, content.Fleets.ShipCost.Materials);
        var (_, imperial) = Fresh("the_imperial_court");
        Assert.True(imperial.Fleets["fleet_imperial_home"].Office);          // the §8 office fleet
    }

    [Fact]
    public void MoveOrder_MakesSeveralJumpsAYear_AndErodesReadinessByTheJump()
    {
        // round 1, J-01: a fleet makes several jumps a year by the lanes (it was one a year), and is worn by the jump
        var (content, w) = Fresh();
        var sys = new FleetSystem(content.Fleets);
        var ctx = new CommandContext(w, TestContent.Rng());
        var f = w.Fleets["fleet_vega"]; int was = f.Readiness;
        var legs = FleetSystem.Plan(w, content.Fleets, f, "drake_crossing");   // tessaly, then one of two systems, then drake_crossing = 2
        Assert.Equal(2, legs.Count); Assert.Equal("drake_crossing", legs[^1].SystemId);
        Assert.Equal(1, FleetSystem.YearsOf(legs));
        var cmd = new MoveFleetCommand(w.ProtagonistId, "fleet_vega", "drake_crossing", content.Fleets);
        Assert.True(cmd.CanExecute(ctx));
        new CommandExecutor().TryExecute(cmd, ctx);

        Assert.True(f.Moving); Assert.Equal(legs.Select(l => l.SystemId), f.Route);
        Assert.Equal(1, f.Eta); Assert.Equal(2, f.JumpsNext);
        sys.Tick(w);
        Assert.False(f.Moving);
        Assert.Equal("drake_crossing", f.SystemId);
        Assert.Equal(was - 2 * content.Fleets.ReadinessDecayMoving, f.Readiness);
    }

    [Fact]
    public void ArrivingInAnotherHousesSpace_IsAnIncursion()
    {
        var (content, w) = Fresh();
        var sys = new FleetSystem(content.Fleets);
        var f = w.Fleets["fleet_vega"];
        f.DestinationId = "anvil"; f.Eta = 1;                       // Corwin's system
        sys.Tick(w);
        Assert.Equal(1, w.Counter(FleetSystem.IncursionsCounter));
        Assert.True(w.HasFlag(FleetSystem.IncursionFlag("corwin")));
        Assert.Contains(w.History, h => h.Text.Contains("House Corwin's space"));
    }

    [Fact]
    public void MoveOrder_IsRefused_ForOtherHousesFleets_UnreachableTargets_AndWhileUnderway()
    {
        var (content, w) = Fresh();
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.False(new MoveFleetCommand(w.ProtagonistId, "fleet_corwin", "tessaly", content.Fleets).CanExecute(ctx));   // not ours
        Assert.False(new MoveFleetCommand(w.ProtagonistId, "fleet_vega", "tessaly", content.Fleets).CanExecute(ctx));     // already there
        Assert.False(new MoveFleetCommand(w.ProtagonistId, "fleet_vega", "nowhere", content.Fleets).CanExecute(ctx));
        w.Fleets["fleet_vega"].DestinationId = "anvil"; w.Fleets["fleet_vega"].Eta = 1;
        Assert.False(new MoveFleetCommand(w.ProtagonistId, "fleet_vega", "sato_holdfast", content.Fleets).CanExecute(ctx)); // underway
    }

    [Fact]
    public void Upkeep_IsPaidPerHull_FromTheOwningTreasury()
    {
        var (content, w) = Fresh();
        var sys = new FleetSystem(content.Fleets);
        int before = w.House("corwin")!.Treasury.Credits;             // Corwin fleet strength 2
        sys.Tick(w);
        Assert.Equal(before - 2 * content.Fleets.UpkeepPerStrength.Credits, w.House("corwin")!.Treasury.Credits);
    }

    [Fact]
    public void RaiseFleet_SpendsTheTreasury_AndReinforcesOrFounds()
    {
        var (content, w) = Fresh();
        var house = w.House("vega")!;
        house.Treasury.Materials = 20; house.Treasury.Manpower = 10; house.Treasury.Credits = 10;
        var ctx = new CommandContext(w, TestContent.Rng());

        var cmd = new RaiseFleetCommand(w.ProtagonistId, "vega_barony", content.Fleets, content.ShipClasses, "frigate", content.Titles);
        Assert.True(cmd.CanExecute(ctx));
        new CommandExecutor().TryExecute(cmd, ctx);
        // round 1, J-05: a frigate takes half a year on the slips, paid as it is laid down, and joins as the year turns
        Assert.Equal(1, w.Fleets["fleet_vega"].Strength);
        var order = Assert.Single(w.YardOrders); Assert.Equal(6, order.Months); Assert.Equal(1, order.Instalments);
        Assert.Equal(14, house.Treasury.Materials);
        var sys = new FleetSystem(content.Fleets, content.Holdings, content.ShipClasses);
        sys.Tick(w);
        Assert.Empty(w.YardOrders);
        Assert.Equal(2, w.Fleets["fleet_vega"].Strength);           // reinforced the squadron already at Tessaly
        Assert.Equal(2, w.Fleets["fleet_vega"].Ships["frigate"]);  // the default composition was materialised

        house.Treasury.Materials = 20; house.Treasury.Manpower = 10; house.Treasury.Credits = 10;
        w.Fleets["fleet_vega"].DestinationId = "anvil"; w.Fleets["fleet_vega"].Eta = 1;   // away → a new squadron is founded
        new CommandExecutor().TryExecute(new RaiseFleetCommand(w.ProtagonistId, "vega_barony", content.Fleets, content.ShipClasses, "frigate", content.Titles), ctx);
        sys.Tick(w);
        Assert.Equal(2, w.Fleets.Values.Count(f => f.OwnerId == "vega"));
        Assert.Equal(2, w.Counter("ships_raised"));
        // and when the fleet lies in that port again, the new squadron joins it (docs/ALIVE_PLAN.md, item 3)
        var fresh = w.Fleets.Values.Single(f => f.OwnerId == "vega" && f.Id != "fleet_vega"); var back = w.Fleets["fleet_vega"];
        back.DestinationId = ""; back.Eta = 0; back.Route.Clear(); back.SystemId = fresh.SystemId; int whole = back.Strength + fresh.Strength;
        sys.Tick(w);
        Assert.Equal("fleet_vega", Assert.Single(w.Fleets.Values, f => f.OwnerId == "vega").Id); Assert.Equal(whole, back.Strength);
        Assert.Contains(w.News, n => n.Text.Contains("new hull at") && n.Text.Contains("joins " + back.Name));

        Assert.False(new RaiseFleetCommand(w.ProtagonistId, "corwin_forge", content.Fleets).CanExecute(ctx));   // not our holding
    }

    [Fact]
    public void Intel_SeesNeighbours_AndDecaysWhenOutOfSight()
    {
        var (content, w) = Fresh();                                  // Vega at Tessaly; Corwin at Anvil (adjacent); Drake at Drake Crossing (2 away)
        var sys = new FleetSystem(content.Fleets);
        sys.UpdateIntel(w);
        Assert.Equal(content.Fleets.ConfidenceAdjacent, w.Intel["fleet_corwin"].Confidence);
        Assert.False(w.Intel.ContainsKey("fleet_drake"));            // never seen

        w.Fleets["fleet_corwin"].SystemId = "greywater";             // slips out of sight
        sys.UpdateIntel(w);
        Assert.Equal(content.Fleets.ConfidenceAdjacent - content.Fleets.IntelDecay, w.Intel["fleet_corwin"].Confidence);
        Assert.Equal("anvil", w.Intel["fleet_corwin"].SystemId);     // last-known position stands

        w.Fleets["fleet_corwin"].SystemId = "tessaly";               // in our territory → full confidence
        sys.UpdateIntel(w);
        Assert.Equal(100, w.Intel["fleet_corwin"].Confidence);
    }

    [Fact]
    public void Projection_ShowsOwnFleetsExact_AndRivalsOnlyAsIntel()
    {
        var (content, w) = Fresh();
        new FleetSystem(content.Fleets).UpdateIntel(w);
        var fleets = GalaxyProjection.Fleets(w);
        Assert.Contains(fleets, f => f.FleetId == "fleet_vega" && f.IsPlayer && f.Confidence == 100 && f.Readiness == 100);
        Assert.Contains(fleets, f => f.FleetId == "fleet_corwin" && !f.IsPlayer && f.Confidence == content.Fleets.ConfidenceAdjacent);
        Assert.DoesNotContain(fleets, f => f.FleetId == "fleet_drake");   // unreported → not on the map
    }

    [Fact]
    public void A_rival_seen_sailing_into_your_worlds_is_drawn_under_way_and_an_old_report_only_where_it_stood()
    {
        var (content, w) = Fresh();                                   // Corwin at Anvil, one lane from Vega's Tessaly
        var corwin = w.Fleets["fleet_corwin"];
        corwin.DestinationId = "tessaly"; corwin.Eta = 1;              // seen making for your world (docs/ALIVE_PLAN.md, item 5)
        new FleetSystem(content.Fleets).UpdateIntel(w);
        Assert.Equal("tessaly", w.Intel["fleet_corwin"].BoundFor);
        var seen = Assert.Single(GalaxyProjection.Fleets(w), f => f.FleetId == "fleet_corwin");
        Assert.True(seen.Moving); Assert.Equal("tessaly", seen.DestinationId); Assert.Equal(1, seen.Eta); Assert.Equal("anvil", seen.SystemId);

        w.Turn++;                                                     // a report from another year says only where it was
        var old = Assert.Single(GalaxyProjection.Fleets(w), f => f.FleetId == "fleet_corwin");
        Assert.False(old.Moving); Assert.Equal("", old.DestinationId); Assert.Equal(0, old.Eta);

        corwin.DestinationId = ""; corwin.Eta = 0; corwin.Route.Clear();   // lying still when seen: nothing is drawn under way
        new FleetSystem(content.Fleets).UpdateIntel(w);
        Assert.Equal("", w.Intel["fleet_corwin"].BoundFor);
        Assert.False(Assert.Single(GalaxyProjection.Fleets(w), f => f.FleetId == "fleet_corwin").Moving);
    }

    [Fact]
    public void A_work_of_defence_offered_says_how_much_longer_a_siege_of_the_world_takes()
    {
        // docs/ALIVE_PLAN.md, item 4: "defence felt in a war", said where it is built
        var (content, w) = Fresh(); var sys = new FleetSystem(content.Fleets, content.Holdings);
        var world = w.Holdings.Values.First(h => h.IsPlanet && h.OwnerId == w.Protagonist!.HouseId);
        int now = sys.SiegeRequired(w, world), with = sys.SiegeRequired(w, world, null, 2.0);
        Assert.True(with > now);
        Assert.Equal($"a siege of {world.Name} takes {with} years, not {now}", sys.SiegeLongerSays(w, world, 2.0));
        Assert.Equal("", sys.SiegeLongerSays(w, world, 0));
        Assert.Equal(sys.SiegeRequired(w, world, null, 0.3) > now ? $"a siege of {world.Name} takes {sys.SiegeRequired(w, world, null, 0.3)} years, not {now}" : "", sys.SiegeLongerSays(w, world, 0.3));
    }

    [Fact]
    public void FleetStrengthCondition_ReadsTheHousesHulls()
    {
        var (_, w) = Fresh();
        var ctx = new Praetoria.Core.Events.EvalContext(w, new Praetoria.Core.Events.Binding("vega_marcus"), TestContent.Rng());
        Assert.True(new Praetoria.Core.Events.FleetStrengthCondition("self", Praetoria.Core.Events.CompareOp.Eq, 1).Evaluate(ctx));
        Assert.False(new Praetoria.Core.Events.FleetStrengthCondition("self", Praetoria.Core.Events.CompareOp.Gte, 2).Evaluate(ctx));
    }

    [Fact]
    public void HostileNpc_SendsItsFleetToward_ThePlayersSeat()
    {
        var (content, w) = Fresh();
        w.Relationship("corwin_lucan", "vega_marcus").Disposition = -60;     // Lucan despises Marcus
        var executor = new CommandExecutor();
        new NpcAi().Act(executor, new CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        var corwin = w.Fleets["fleet_corwin"];
        Assert.True(corwin.Moving);
        Assert.Equal("tessaly", corwin.DestinationId);
        Assert.Contains(executor.Log, l => l.Contains("corwin_lucan: move fleet_corwin"));
    }

    [Fact]
    public void Fleets_SurviveASave_AndTheTurnStaysDeterministic()
    {
        var (content, w) = Fresh();
        var tc = new TurnController(w, content);
        for (int t = 0; t < 6; t++) { tc.BeginTurn(); tc.EndTurn(); }
        tc.SyncRng();
        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(w));
        Assert.Equal(w.Fleets.Count, loaded.Fleets.Count);
        Assert.Equal(w.Intel.Count, loaded.Intel.Count);
        foreach (var f in w.Fleets.Values)
            Assert.Equal((f.SystemId, f.Strength, f.Readiness, f.DestinationId, f.Eta), (loaded.Fleets[f.Id].SystemId, loaded.Fleets[f.Id].Strength, loaded.Fleets[f.Id].Readiness, loaded.Fleets[f.Id].DestinationId, loaded.Fleets[f.Id].Eta));
    }
}
