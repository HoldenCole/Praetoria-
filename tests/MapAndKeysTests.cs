using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The map's and the shell's quality of life (docs/QOL_PLAYTEST.md, items 5, 10, 20, 21, 23 and 24): the fixed number keys, holdings
/// named with their systems, the map's search, the outliner's fleet and construction rows, the war's goal named in the declaration, a
/// quantity of hulls laid down in one order, and the Diplomacy mode's stances.</summary>
public class MapAndKeysTests
{
    private static World Rings(int unrest = 0) { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; return (World)m.Invoke(null, new object[] { unrest })!; }
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls) { var f = new Fleet { Id = id, Name = id, OwnerId = owner, SystemId = sys, Strength = hulls, Readiness = 80, Supply = 100 }; w.Fleets[id] = f; return f; }

    [Fact]
    public void TheRailKeys_StandInOneOrder_ForEveryCareer_AndTheSameDigitClosesItsWindow()
    {
        Assert.Equal("1", ShellKeys.KeyOf("character")); Assert.Equal("5", ShellKeys.KeyOf("military")); Assert.Equal("7", ShellKeys.KeyOf("senate")); Assert.Equal("-", ShellKeys.KeyOf("office"));
        Assert.Equal("", ShellKeys.KeyOf("galaxy"));
        // the role register puts a soldier's windows first on the rail, but not on the keys: the keys are not a function of the role
        foreach (var role in new[] { "military", "stewardship", "law", "" }) { _ = RoleTheme.Priority(role); Assert.Equal("military", ShellKeys.ScreenOf("5")); Assert.Equal("senate", ShellKeys.ScreenOf("7")); }
        Assert.Equal(ShellKeys.KeyOrder.Count, ShellKeys.KeyOrder.Distinct().Count());
        Assert.Equal("military", ShellKeys.Press("5", "galaxy")); Assert.Equal("galaxy", ShellKeys.Press("5", "military")); Assert.Equal("military", ShellKeys.Press("5", "senate"));
        Assert.Null(ShellKeys.Press("=", "galaxy")); Assert.Null(ShellKeys.ScreenOf("x"));
        Assert.True(ShellKeys.EnterHeld(0)); Assert.True(ShellKeys.EnterHeld(499)); Assert.False(ShellKeys.EnterHeld(500)); Assert.False(ShellKeys.EnterHeld(-1));
    }

    [Fact]
    public void AHolding_IsNamedWithItsSystem_UnlessItsNameSaysIt_AndTheMapWritesItUnderTheSystem()
    {
        var w = Rings(); var barony = w.Holding("barony")!; w.HoldingsChanged();
        Assert.Equal("Barony · Tessaly", Places.Holding(w, barony)); Assert.Equal("Barony", Places.Under(w, "tessaly"));
        Assert.Equal("Prime", Places.Holding(w, "prime_seat")); Assert.Equal("", Places.Under(w, "prime"));   // the names agree
        barony.Name = "Tessaly Station"; Assert.Equal("Tessaly Station", Places.Holding(w, barony)); Assert.Equal("", Places.Under(w, "tessaly"));
        Assert.Equal("", Places.Under(w, "empty")); Assert.Equal("nowhere", Places.Holding(w, "nowhere"));
    }

    [Fact]
    public void TheMapsSearch_FindsASystemByAnyOfItsNames_YoursFirst_OneRowASystem()
    {
        var w = Rings(); w.HoldingsChanged();
        Assert.Empty(Places.Find(w, "t"));   // fewer than two letters
        var bar = Places.Find(w, "bar"); Assert.Single(bar); Assert.Equal("tessaly", bar[0].SystemId); Assert.Equal("Barony · Tessaly", bar[0].Label); Assert.True(bar[0].Mine);
        var tess = Places.Find(w, "TESS"); Assert.Single(tess); Assert.Equal("Tessaly · Barony", tess[0].Label); Assert.Equal("yours · The Rim", tess[0].Sub);
        var mid = Places.Find(w, "mid"); Assert.Equal("mid1", mid[0].SystemId); Assert.Equal("House Corwin · The Middle", mid[0].Sub);
        // "e" is in Prime, Tessaly, Empty and Midway's names: two letters "em" begin only Empty
        Assert.Equal(new[] { "empty" }, Places.Find(w, "em").Select(h => h.SystemId));
        Assert.Equal("held by no one · The Rim", Places.Find(w, "em")[0].Sub);
    }

    [Fact]
    public void AFleetsRow_SaysItsErrand_TheYearItArrives_ItsBattle_AndItsSiege()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 10; w.HoldingsChanged();
        var f = At(w, "f", "vega", "tessaly", 3);
        var at = Outline.Fleet(w, f, fs); Assert.Equal("At Tessaly", at.Line); Assert.Equal(0, at.ArrivesYear); Assert.True(at.InSupply); Assert.False(at.SupplyLow); Assert.False(at.ReadinessLow);
        f.DestinationId = "mid1"; f.Eta = 2;
        // the row says when it comes as the fleet bar and the map do (FleetSystem.ThereIn: it comes as year 11 turns, and is there
        // when year 12 opens); with no route laid it says the year alone
        var moving = Outline.Fleet(w, f, fs); Assert.Equal("To Midway, there in " + FleetSystem.ThereIn(w, f, fs.Rules), moving.Line); Assert.Equal("To Midway, there in year 11", moving.Line); Assert.Equal(12, moving.ArrivesYear);
        f.DestinationId = ""; f.SystemId = "mid1"; f.Readiness = 30; f.Supply = 10;
        w.Wars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = 9 });
        var enemy = At(w, "e", "corwin", "mid1", 2);
        var battle = Outline.Fleet(w, f, fs); Assert.True(battle.InBattle); Assert.Equal("In battle at Midway", battle.Line); Assert.True(battle.ReadinessLow); Assert.True(battle.SupplyLow);
        Assert.Contains("House Corwin lies there with 2 hulls", battle.Tip);
        w.Fleets.Remove("e");
        w.Sieges["s"] = new Siege { HoldingId = "corwin_world", BesiegerId = "vega", Turns = 1, Required = 4 };
        var siege = Outline.Fleet(w, f, fs); Assert.True(siege.Besieging); Assert.Equal($"Besieging Midway, 1 of 4 years spent, falls at the end of year {w.Turn + 2}", siege.Line);   // the one clock (round 2, H-06)
        f.LaidUp = true; w.Sieges.Clear(); Assert.Equal("Laid up at Midway", Outline.Fleet(w, f, fs).Line); Assert.False(Outline.Fleet(w, f, fs).ReadinessLow);
    }

    [Fact]
    public void UnderConstruction_ListsTheHousesWorks_NearestDoneFirst_WithWhereAndTheYearsLeft()
    {
        var w = Rings(); w.HoldingsChanged();
        w.Projects.Add(new Project { Id = "p1", OwnerId = "vega", Kind = Project.Building, DefId = "granary", Name = "Granary", TargetId = "barony", TurnsLeft = 3 });
        w.Projects.Add(new Project { Id = "p2", OwnerId = "vega", Kind = Project.Colony, Name = "A colony", TargetId = "empty", TurnsLeft = 1, Paused = true });
        w.Projects.Add(new Project { Id = "p3", OwnerId = "corwin", Kind = Project.Building, Name = "Not ours", TargetId = "corwin_world", TurnsLeft = 1 });
        var rows = Outline.Rising(w, "vega");
        Assert.Equal(new[] { "p2", "p1" }, rows.Select(r => r.Id));
        Assert.Equal("Empty", rows[0].Where); Assert.Equal("paused", rows[0].State); Assert.Equal("galaxy:empty", rows[0].Go);
        Assert.Equal("Barony · Tessaly", rows[1].Where); Assert.Equal(3, rows[1].YearsLeft); Assert.Equal("tessaly", rows[1].SystemId); Assert.Equal("", rows[1].State);
    }

    [Fact]
    public void TheWarsGoal_IsNamedInTheDeclaration_AndOpensTheCampaignAtOnce_ForBothPrices()
    {
        var w = Rings(); w.HoldingsChanged(); var ctx = new CommandContext(w, TestContent.Rng()); w.Pools["self"].Influence = 10; At(w, "f", "vega", "tessaly", 3);
        Assert.Equal(new[] { "mid1" }, DeclareWarCommand.Goals(w, "vega", "corwin"));
        Assert.NotNull(DeclareWarCommand.GoalRefusal(w, "vega", "corwin", "prime"));   // Aurelian's, not Corwin's
        Assert.False(new DeclareWarCommand("self", "corwin", Content.Fleets, "prime").CanExecute(ctx));
        var cmd = new DeclareWarCommand("self", "corwin", Content.Fleets, "mid1"); Assert.True(cmd.CanExecute(ctx)); cmd.Execute(ctx);
        Assert.True(w.AtWar("vega", "corwin")); Assert.Equal("mid1", FleetSystem.CampaignTarget(w, "vega"));
        Assert.Equal(10 - DeclareWarCommand.Cost(Content.Fleets, true), w.Pools["self"].Influence);
        Assert.Equal(Content.Fleets.DeclareWarCost + Content.Fleets.CampaignCost, DeclareWarCommand.Cost(Content.Fleets, true));
        // a goal cannot be named while a campaign is under way; a war with no goal is declared as before
        Assert.Equal("a campaign is already under way", DeclareWarCommand.GoalRefusal(w, "vega", "aurelian", "prime"));
        var plain = new DeclareWarCommand("self", "aurelian", Content.Fleets); Assert.True(plain.CanExecute(ctx)); plain.Execute(ctx);
        Assert.Equal("mid1", FleetSystem.CampaignTarget(w, "vega"));
    }

    [Fact]
    public void HullsAreLaidDown_SeveralInOneOrder_AtTheirPriceTimesTheCount()
    {
        var w = TestContent.EconomyWorld(credits: 100, materials: 100); var house = w.House("vega")!; house.Treasury.Manpower = 100;
        var g = new Praetoria.Core.Galaxy.Galaxy { Id = "g", Name = "G" }; g.Systems["s"] = new Praetoria.Core.Galaxy.StarSystem { Id = "s", Name = "S", RegionId = "r" }; w.Galaxy = g; w.Holding("barony")!.SystemId = "s";
        var ctx = new CommandContext(w, TestContent.Rng()); var cls = Content.ShipClasses.Resolve("corvette");
        var three = new RaiseFleetCommand("self", "barony", Content.Fleets, Content.ShipClasses, "corvette", null, 3);
        Assert.Null(three.Refusal(ctx)); three.Execute(ctx);
        new FleetSystem(Content.Fleets, null, Content.ShipClasses).Yards(w);   // round 1, J-05: a corvette takes a season on the slips
        var fleet = w.Fleets.Values.Single(f => f.OwnerId == "vega"); Assert.Equal(3, fleet.Ships["corvette"]); Assert.Equal(3, fleet.Strength);
        Assert.Equal(100 - 3 * cls.Cost.Credits, house.Treasury.Credits); Assert.Equal(3, w.Counter("ships_raised"));
        house.Treasury.Credits = 2 * cls.Cost.Credits;
        Assert.Equal(2, RaiseFleetCommand.Affordable(house.Treasury, cls, 10));
        Assert.NotNull(new RaiseFleetCommand("self", "barony", Content.Fleets, Content.ShipClasses, "corvette", null, 3).Refusal(ctx));
        Assert.Null(new RaiseFleetCommand("self", "barony", Content.Fleets, Content.ShipClasses, "corvette", null, 2).Refusal(ctx));
    }

    [Fact]
    public void TheDiplomacyMode_ColoursAHolderByItsStanceTowardYou()
    {
        var w = Rings(); w.HoldingsChanged();
        Assert.Equal(MapModes.Mine, MapModes.Stance(w, "vega", "vega")); Assert.Equal("", MapModes.Stance(w, "vega", null));
        Assert.Equal(MapModes.Neutral, MapModes.Stance(w, "vega", "corwin"));
        w.Wars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = 1 }); Assert.Equal(MapModes.War, MapModes.Stance(w, "vega", "corwin"));
        Assert.Equal("at war with you", MapModes.Say(MapModes.War)); Assert.Equal("held by no one", MapModes.Say(""));
        Assert.Equal(1.0, MapModes.Restless(10, true)); Assert.Equal(0.4, MapModes.Restless(40, false), 6);
        var s = w.Galaxy!.System("tessaly")!; s.Deposits["helium3"] = 2; s.Deposits["isotopes"] = 1; Assert.Equal(3, MapModes.Richness(s));
    }

    [Fact]
    public void A_rival_world_on_the_map_says_the_truce_and_the_clientship_between_the_houses()
    {
        var w = Rings(); w.HoldingsChanged();
        var mine = w.House("vega")!; var them = w.House("corwin")!;
        Assert.Empty(Ties.Standing(w, mine, them));
        w.PastWars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = w.Turn - 4, Ended = w.Turn - 1, TruceUntil = w.Turn + 3 });
        them.PatronId = "vega";
        var says = Ties.Standing(w, mine, them);
        Assert.Equal(2, says.Count);
        Assert.StartsWith($"Truce until year {w.Turn + 3}", says[0]);
        Assert.Equal($"{them.Name} is your house's client.", says[1]);
        them.PatronId = ""; mine.PatronId = "corwin";
        Assert.Equal($"Your house is the client of {them.Name}.", Ties.Standing(w, mine, them)[1]);
    }

    [Fact]
    public void The_diplomacy_mode_colours_a_client_a_patron_and_a_truce_above_the_regard_and_keys_them_only_where_they_stand()
    {
        var w = Rings(); w.HoldingsChanged();
        var mine = w.House("vega")!; var them = w.House("corwin")!;
        Assert.DoesNotContain(MapModes.Truce, MapModes.KeyStances(w, "vega")); Assert.Contains(MapModes.Neutral, MapModes.KeyStances(w, "vega"));
        w.PastWars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = w.Turn - 4, Ended = w.Turn - 1, TruceUntil = w.Turn + 3 });
        Assert.Equal(MapModes.Truce, MapModes.Stance(w, "vega", "corwin"));
        Assert.Equal($"under a truce with you until year {w.Turn + 3}", MapModes.Says(w, "vega", "corwin", MapModes.Truce));
        Assert.Equal("indifferent to you", MapModes.Says(w, "vega", "corwin", MapModes.Neutral));
        Assert.Contains(MapModes.Truce, MapModes.KeyStances(w, "vega"));
        them.PatronId = "vega"; Assert.Equal(MapModes.Client, MapModes.Stance(w, "vega", "corwin"));
        Assert.Contains(MapModes.Client, MapModes.KeyStances(w, "vega")); Assert.DoesNotContain(MapModes.Truce, MapModes.KeyStances(w, "vega"));
        them.PatronId = ""; mine.PatronId = "corwin"; Assert.Equal(MapModes.Patron, MapModes.Stance(w, "vega", "corwin"));
        Assert.Equal("your house's patron", MapModes.Say(MapModes.Patron));
        w.Wars.Add(new War { HouseA = "vega", HouseB = "corwin", Since = w.Turn }); Assert.Equal(MapModes.War, MapModes.Stance(w, "vega", "corwin"));
        Assert.DoesNotContain(MapModes.Patron, MapModes.KeyStances(w, "vega"));
    }

    [Fact]
    public void The_prosperity_mode_says_how_grown_a_world_is_and_what_your_house_has_standing_there()
    {
        var w = Rings(); w.HoldingsChanged();
        Assert.Equal(MapModes.Lean, MapModes.Grown(34)); Assert.Equal(MapModes.Middling, MapModes.Grown(35));
        Assert.Equal(MapModes.Middling, MapModes.Grown(74)); Assert.Equal(MapModes.Thriving, MapModes.Grown(75));
        var mine = w.Holdings.Values.First(h => h.OwnerId == "vega" && h.IsPlanet);
        var theirs = w.Holdings.Values.First(h => h.OwnerId != "vega" && !string.IsNullOrEmpty(h.OwnerId) && h.IsPlanet);
        mine.Prosperity = 62; mine.Buildings.Clear();
        Assert.Equal("62, and settled there; nothing built there yet", MapModes.ProsperitySays(w, null, mine, "vega"));
        mine.Buildings.Add("granary"); mine.Buildings.Add("forge");
        w.BodyWorks.Add(new BodyWork { Id = "x", SystemId = mine.SystemId, Body = 1, DefId = "skimmer", BuiltBy = "vega" });
        w.BodyWorks.Add(new BodyWork { Id = "y", SystemId = mine.SystemId, Body = 2, DefId = "skimmer", BuiltBy = "corwin" });   // not your house's
        Assert.Equal("62, and settled there; 2 buildings and 1 work in the system standing", MapModes.ProsperitySays(w, null, mine, "vega"));
        theirs.Prosperity = 40;   // another house's world: only how grown it is
        Assert.Equal("40, and settled there", MapModes.ProsperitySays(w, null, theirs, "vega"));
        var eco = new Economy(Content.Holdings); int target = eco.ProsperityTarget(w, mine);
        Assert.Contains(target == 62 ? "and settled there" : $"settling at {target}", MapModes.ProsperitySays(w, eco, mine, "vega"));
    }
    [Fact]
    public void The_lawlessness_mode_says_how_lawless_a_regions_lanes_are_what_the_raiders_take_and_what_keeps_them_down()
    {
        var w = Rings(); w.HoldingsChanged();
        Assert.Equal(MapModes.Kept, MapModes.Lawless(PirateSystem.DissolveLawlessness - 1)); Assert.Equal(MapModes.Unsettled, MapModes.Lawless(PirateSystem.DissolveLawlessness));
        Assert.Equal(MapModes.Unsettled, MapModes.Lawless(PirateSystem.SpawnLawlessness - 1)); Assert.Equal(MapModes.Raided, MapModes.Lawless(PirateSystem.SpawnLawlessness));
        Assert.Equal(new[] { MapModes.Raided, MapModes.Unsettled, MapModes.Kept }, MapModes.LawKinds);
        Assert.Equal("raided: lawlessness 60 and more, where raiders gather", MapModes.SayLawless(MapModes.Raided));
        Assert.Equal("unsettled: lawlessness 30 to 59", MapModes.SayLawless(MapModes.Unsettled));
        Assert.Equal("kept: lawlessness under 30", MapModes.SayLawless(MapModes.Kept));
        Assert.Equal(32, MapModes.RaidersTake(64)); Assert.Equal(0, MapModes.RaidersTake(1));

        var region = w.Galaxy!.ReachRegions.First(); string name = region.Name;
        foreach (var f in w.Fleets.Values.Where(f => w.Galaxy.System(f.SystemId)?.RegionId == region.Id).ToList()) w.Fleets.Remove(f.Id);
        RegionSystem.StateOf(w, region.Id).Lawlessness = 64;
        Assert.Equal($"{name}: lawlessness 64; the raiders take 32 in the hundred of what its worlds and ventures earn in credits and materials; raiders gather on its lanes. A chain of beacons would take it down {LateSinks.BeaconAtOnce} at once and {LateSinks.BeaconRelief} more a year for good, for {Praetoria.Core.Money.Credits(LateSinks.BeaconCost)} (the House window, To spend on)", MapModes.LawSays(w, region.Id));
        RegionSystem.StateOf(w, region.Id).Lawlessness = 0;
        Assert.Equal($"{name}: lawlessness 0", MapModes.LawSays(w, region.Id));   // kept lanes are offered no beacons
        RegionSystem.StateOf(w, region.Id).Lawlessness = PirateSystem.DissolveLawlessness - 1;
        Assert.DoesNotContain("beacons", MapModes.LawSays(w, region.Id));

        // what keeps it down: the hulls lying in the region, up to the cap, and the beacons on its lanes
        string sys = w.Galaxy.SystemsIn(region.Id).First().Id;
        w.Fleets["f_law"] = new Fleet { Id = "f_law", OwnerId = "vega", SystemId = sys, Strength = 6 };
        w.WorldCounters[LateSinks.BeaconsKey(region.Id)] = 1;
        RegionSystem.StateOf(w, region.Id).Lawlessness = 40;
        Assert.Equal($"{name}: lawlessness 40; the raiders take 20 in the hundred of what its worlds and ventures earn in credits and materials; "
            + $"6 hulls lying in the region ease it {4 * RegionSystem.LawlessnessFleetRelief} a year, as much as hulls can, and a chain of beacons eases it {LateSinks.BeaconRelief} a year"
            + $". A chain of beacons would take it down {LateSinks.BeaconAtOnce} at once and {LateSinks.BeaconRelief} more a year for good, for {Praetoria.Core.Money.Credits(LateSinks.BeaconMoreCost)} (the House window, To spend on)", MapModes.LawSays(w, region.Id));
        w.WorldCounters[LateSinks.BeaconsKey(region.Id)] = LateSinks.BeaconsMost;   // a region with all its chains is offered none
        Assert.DoesNotContain("would take it down", MapModes.LawSays(w, region.Id)); w.WorldCounters[LateSinks.BeaconsKey(region.Id)] = 1;
        w.Fleets["f_law"].Strength = 3;
        Assert.Contains($"; 3 hulls lying in the region ease it {3 * RegionSystem.LawlessnessFleetRelief} a year, and a chain", MapModes.LawSays(w, region.Id));
        Assert.Equal("", MapModes.LawSays(w, "no_such_region"));
    }
}
