using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Sieges with choices (docs/MILITARY.md, "Storm, starve or bribe"; the players' wish 9, the war gamer's W8): a siege that has
/// stood a year is pressed by starving it, storming it or buying its governor, with the odds and the cost shown with their sums; other
/// houses choose by a simple rule; the rolls are by hash, so a game reloaded agrees.</summary>
public class WishSiegeCTests
{
    private static (ContentDatabase content, World w, FleetSystem fleets) Fresh()
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1);
        return (content, w, new FleetSystem(content.Fleets, content.Holdings));
    }

    /// <summary>House Vega (the player's) at war with Corwin, besieging the Anvil of Corwin with a fleet of <paramref name="hulls"/>; the
    /// siege stands at <paramref name="turns"/> of <paramref name="required"/> years.</summary>
    private static (ContentDatabase content, World w, FleetSystem fleets, Holding h, Siege s) Besieging(int hulls = 6, int turns = 1, int required = 5, string besieger = "vega", string holder = "corwin", string at = "anvil", string holding = "corwin_forge")
    {
        var (content, w, fleets) = Fresh();
        fleets.DeclareWar(w, besieger, holder);
        w.Fleets.Remove("fleet_" + holder);
        var f = w.Fleets["fleet_" + besieger]; f.SystemId = at; f.Strength = hulls; f.Ships.Clear(); f.Readiness = 100; f.DestinationId = "";
        var h = w.Holding(holding)!;
        var s = new Siege { HoldingId = holding, BesiegerId = besieger, Turns = turns, Required = required };
        w.Sieges[holding] = s;
        w.House(besieger)!.Treasury.Manpower = 50; w.House(besieger)!.Treasury.Credits = 100;
        return (content, w, fleets, h, s);
    }

    [Fact]
    public void Starving_IsCertainWhenTheClockRunsOut_AndMoreLikelyEachYearBefore()
    {
        var s = new Siege { Required = 4 };
        Assert.Equal(0, FleetSystem.StarveChance(s, 1));                       // the first year: the blockade is only laid
        Assert.Equal(FleetSystem.StarveYieldPerYear, FleetSystem.StarveChance(s, 2));
        Assert.Equal(2 * FleetSystem.StarveYieldPerYear, FleetSystem.StarveChance(s, 3));
        Assert.Equal(100, FleetSystem.StarveChance(s, 4));                      // the clock: it falls
    }

    [Fact]
    public void TheThreeWays_AreShown_WithTheirOddsAndCostsAndSums()
    {
        var (_, w, fleets, h, s) = Besieging(hulls: 6, turns: 1, required: 5);
        var ways = fleets.SiegeChoices(w, h, "vega");
        Assert.Equal(new[] { FleetSystem.Starve, FleetSystem.Storm, FleetSystem.Bribe }, ways.Select(x => x.Way));
        Assert.True(ways.Single(x => x.Way == FleetSystem.Starve).Ordered);    // the blockade is the order a siege stands under

        // the storm: 6 hulls at readiness 100 against 3 years of walls left (5 − 1 − 1) at 2 each: 6 against 6, 50 in 100
        var storm = ways.Single(x => x.Way == FleetSystem.Storm);
        Assert.Null(storm.Refusal);
        Assert.Equal(50, storm.Chance);
        Assert.Contains("6 hulls at readiness 100", storm.Sums);
        Assert.Contains("6 against 6: 50 in 100", storm.Sums);
        Assert.Equal(FleetSystem.StormManpowerPerWall * 3, storm.Manpower);
        Assert.Contains("6 manpower", storm.Cost); Assert.Contains("1 hull if it carries, 3 hulls if it is thrown back", storm.Cost);

        // the bribe: the commander of a world with no governor is at loyalty 50: 20 + 25 + 5 for each of 2 years stood = 55
        h.GovernorId = "";
        var bribe = fleets.SiegeChoices(w, h, "vega").Single(x => x.Way == FleetSystem.Bribe);
        Assert.Null(bribe.Refusal);
        Assert.Equal(55, bribe.Chance);
        Assert.Equal(FleetSystem.BribeBase + 3 * FleetSystem.BribePerWall, bribe.Credits);
        Assert.Contains("1,400 credits", bribe.Cost);

        // the starve line says the clock and this year's chance
        var starve = fleets.SiegeChoices(w, h, "vega").Single(x => x.Way == FleetSystem.Starve);
        Assert.Equal(FleetSystem.StarveYieldPerYear, starve.Chance);
        Assert.Contains("1 of 5 years spent", starve.Sums);
    }

    [Fact]
    public void StormOdds_FollowTheFleetAndTheWalls()
    {
        var (_, w, _, h, _) = Besieging(hulls: 6);
        int strong = FleetSystem.StormOdds(w, h, "vega", 2).chance;
        w.Fleets["fleet_vega"].Strength = 2;
        int weak = FleetSystem.StormOdds(w, h, "vega", 2).chance;
        int weakTallWalls = FleetSystem.StormOdds(w, h, "vega", 4).chance;
        w.Fleets["fleet_vega"].Readiness = 40;
        int weakTired = FleetSystem.StormOdds(w, h, "vega", 2).chance;
        Assert.True(strong > weak && weak > weakTallWalls && weak > weakTired, $"{strong} {weak} {weakTallWalls} {weakTired}");
        Assert.Equal(60, strong);                                                // 6 against 4
        Assert.Equal(33, weak);                                                  // 2 against 4
    }

    [Fact]
    public void AStormOrdered_IsMadeAtTheTurnOfTheYear_AndCostsWhatItSaid()
    {
        int carried = 0, thrown = 0;
        for (int turn = 1; turn <= 60; turn++)
        {
            var (_, w, fleets, h, s) = Besieging(hulls: 6, turns: 1, required: 5);
            w.Turn = turn;
            var ctx = new CommandContext(w, TestContent.Rng());
            var order = new SiegeOrderCommand(w.ProtagonistId, h.Id, FleetSystem.Storm, fleets);
            Assert.Null(order.Refusal(ctx));
            new CommandExecutor().TryExecute(order, ctx);
            Assert.Equal(FleetSystem.Storm, s.Way);
            int manBefore = w.House("vega")!.Treasury.Manpower;
            fleets.ResolveConquests(w);                                          // the year turns: 2 of 5 stood, 3 years of walls left
            Assert.Equal(manBefore - 6, w.House("vega")!.Treasury.Manpower);
            if (w.Counter(FleetSystem.StormsCarriedCounter) == 1)
            {
                carried++;
                Assert.Equal("vega", h.OwnerId);
                Assert.Equal(5, w.Fleets["fleet_vega"].Strength);                // a storm that carries costs one hull for every two years of walls
            }
            else
            {
                thrown++;
                Assert.Equal(1, w.Counter(FleetSystem.StormsFailedCounter));
                Assert.Equal(3, w.Fleets["fleet_vega"].Strength);                // one thrown back, a hull for each year of walls
                Assert.Equal(100 - FleetSystem.StormReadiness, w.Fleets["fleet_vega"].Readiness);
                if (h.OwnerId == "corwin")                                       // (unless the blockade starved it out the same year)
                {
                    Assert.Equal(1, w.Sieges[h.Id].StormsFailed);
                    Assert.Equal(2, w.Sieges[h.Id].Turns);                      // the years already spent are kept
                    Assert.Equal("", w.Sieges[h.Id].Way);                       // a storm is tried once: the blockade goes on
                }
            }
        }
        // the roll goes as the odds say (50 in 100 here): neither always nor never, over sixty years
        Assert.InRange(carried, 15, 45);
        Assert.True(thrown > 10, $"thrown back {thrown} times of 60");
    }

    [Fact]
    public void TheRolls_AreByHash_SoAGameReloadedAgrees()
    {
        string Run()
        {
            var (_, w, fleets, h, s) = Besieging(hulls: 4, turns: 2, required: 6);
            w.Turn = 17; s.Way = FleetSystem.Storm;
            fleets.ResolveConquests(w);
            var back = SaveSystem.Deserialize(SaveSystem.Serialize(w));
            return $"{h.OwnerId}:{w.Fleets["fleet_vega"].Strength}:{(w.Sieges.TryGetValue(h.Id, out var x) ? x.Turns : -1)}|{back.Holding(h.Id)!.OwnerId}";
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void AStorm_IsRefused_WithoutTheManpower_OrWhenTheWorldFallsAnyway()
    {
        var (_, w, fleets, h, s) = Besieging(hulls: 6, turns: 1, required: 5);
        w.House("vega")!.Treasury.Manpower = 2;
        Assert.Contains("6 manpower", fleets.SiegeOrderRefusal(w, h, "vega", FleetSystem.Storm));
        s.Turns = 4;                                                             // the next turn of the year is the last
        w.House("vega")!.Treasury.Manpower = 50;
        Assert.Contains("falls to the blockade when the year turns", fleets.SiegeOrderRefusal(w, h, "vega", FleetSystem.Storm));
        Assert.Contains("not besieging", fleets.SiegeOrderRefusal(w, w.Holding("drake_port"), "vega", FleetSystem.Storm));
    }

    [Fact]
    public void ABribe_GoesByTheGovernor_AndARefusalIsTalkedAbout()
    {
        var (_, w, fleets, h, s) = Besieging(hulls: 3, turns: 1, required: 5);
        var gov = w.Char("corwin_lucan")!;   // the head governs it in person: no purse would be taken
        h.GovernorId = gov.Id;
        Assert.Contains("governs it in person", fleets.SiegeOrderRefusal(w, h, "vega", FleetSystem.Bribe));

        // a governor who is not the head: an upright one will not take it; a grasping one is likelier to
        var other = w.LivingCharacters().First(c => c.HouseId != "vega" && c.Id != gov.Id);
        h.GovernorId = other.Id; other.NatureTraits.Clear(); other.AptitudeTraits.Clear(); other.Ambition = "";
        other.NatureTraits.Add("Honorable");
        Assert.Contains("upright", fleets.SiegeOrderRefusal(w, h, "vega", FleetSystem.Bribe));
        other.NatureTraits.Clear();
        var (_, loyalty, greedy, never) = FleetSystem.Governor(w, h);
        Assert.Null(never); Assert.False(greedy);
        other.AptitudeTraits.Add("Greedy");
        Assert.True(FleetSystem.Governor(w, h).greedy);
        Assert.Equal(FleetSystem.BribeChance(loyalty, false, 2) + FleetSystem.BribeGreed, FleetSystem.BribeChance(loyalty, true, 2));

        // refused: the purse is gone, the house's name suffers, and nobody carries a second
        int refused = 0;
        for (int turn = 1; turn <= 40 && refused == 0; turn++)
        {
            var (_, w2, f2, h2, s2) = Besieging(hulls: 3, turns: 1, required: 6);
            var g2 = w2.LivingCharacters().First(c => c.HouseId != "vega" && c.Id != "corwin_lucan");
            h2.GovernorId = g2.Id; g2.NatureTraits.Clear(); g2.AptitudeTraits.Clear(); g2.Ambition = "";
            w2.Turn = turn; s2.Way = FleetSystem.Bribe;
            int credits = w2.House("vega")!.Treasury.Credits, legit = w2.House("vega")!.Legitimacy;
            f2.ResolveConquests(w2);
            Assert.Equal(credits - FleetSystem.BribePrice(4), w2.House("vega")!.Treasury.Credits);   // 2 of 6 stood: 4 years of walls left
            if (w2.Counter(FleetSystem.BribesRefusedCounter) == 1)
            {
                refused++;
                Assert.True(!w2.Sieges.TryGetValue(h2.Id, out var still) || still.BribeRefused);
                Assert.Equal(Math.Max(0, legit - FleetSystem.BribeTalk), w2.House("vega")!.Legitimacy);
                if (h2.OwnerId == "corwin") Assert.Contains("refused", f2.SiegeOrderRefusal(w2, h2, "vega", FleetSystem.Bribe));
            }
            else
            {
                Assert.Equal(1, w2.Counter(FleetSystem.BribesTakenCounter));
                Assert.Equal("vega", h2.OwnerId);
                Assert.Equal("", h2.GovernorId);                                // the governor went with the purse
            }
        }
        Assert.Equal(1, refused);
    }

    [Fact]
    public void OtherHouses_ChooseByASimpleRule()
    {
        // Corwin besieges Tessaly, the player's world; at the turn of its third year (2 of 5 counted) there are 3 years of walls, worth 6
        var (_, w, _, h, s) = Besieging(hulls: 9, turns: 2, required: 5, besieger: "corwin", holder: "vega", at: "tessaly", holding: "vega_barony");
        h.GovernorId = "";
        Assert.Equal(FleetSystem.Storm, FleetSystem.NpcSiegeWay(w, h, s));      // 9 against 6: 60 in 100, and the manpower in hand
        w.Fleets["fleet_corwin"].Strength = 3;
        Assert.Equal(FleetSystem.Bribe, FleetSystem.NpcSiegeWay(w, h, s));      // 3 against 6 will not do; the garrison's commander at 55 in 100 will
        w.House("corwin")!.Treasury.Credits = FleetSystem.BribePrice(3) + FleetSystem.NpcBribeReserve - 1;
        Assert.Equal(FleetSystem.Starve, FleetSystem.NpcSiegeWay(w, h, s));     // the purse would leave it too little
        w.House("corwin")!.Treasury.Credits = 100; w.Fleets["fleet_corwin"].Strength = 9; s.Turns = 1;
        Assert.Equal(FleetSystem.Starve, FleetSystem.NpcSiegeWay(w, h, s));     // a siege stands a year before it is pressed otherwise
    }

    [Fact]
    public void ThePlayer_IsTold_WhenAnotherHouseStormsTheirWorld()
    {
        var (_, w, fleets, h, s) = Besieging(hulls: 12, turns: 1, required: 5, besieger: "corwin", holder: "vega", at: "tessaly", holding: "vega_barony");
        h.GovernorId = "";
        fleets.ResolveConquests(w);                                             // 2 of 5: 12 against 6, 67 in 100: Corwin storms
        Assert.True(w.Counter(FleetSystem.StormsCarriedCounter) + w.Counter(FleetSystem.StormsFailedCounter) == 1);
        Assert.Contains(w.News, n => n.Text.Contains("stormed Tessaly Reach"));
    }

    [Fact]
    public void TheSiegesYourHouseLays_AreMarkedForTheirChoices_OnTheWarsList()
    {
        var (content, w, _, h, _) = Besieging();
        Assert.Equal("vega", w.Protagonist!.HouseId);
        var tc = new TurnController(w, content);
        var line = CourtProjection.Build(tc, content).Sieges.Single(x => x.HoldingId == h.Id);
        Assert.True(line.Laying); Assert.False(line.Ours);
        Assert.Equal(3, tc.Fleets.SiegeChoices(w, h, "vega").Count);              // what the card's three plates read
        Assert.Empty(tc.Fleets.SiegeChoices(w, h, "corwin"));                     // the holder is shown none
    }
}
