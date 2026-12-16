using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>One seat for every screen (the persona round 5, the science fiction reader: "my house's seat drifted on its own ... and I
/// never learned why": the office took the house's first world by its id).</summary>
public class SeatRuleTests
{
    private static World Fresh(string scenario) => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), 7UL);

    [Fact]
    public void The_seat_is_the_one_built_else_the_old_seat_else_the_most_peopled_world_and_says_why()
    {
        var w = Fresh("the_old_lion"); var house = w.House("castellan")!;
        var march = w.Holding("castellan_march")!; var keep = w.Holding("castellan_seat")!;
        Assert.True(march.Population > keep.Population);   // the old seat is not the most peopled world
        var (seat, why) = WarLedger.SeatAndWhy(w, house.Id);
        Assert.Equal(keep.Id, seat?.Id); Assert.StartsWith("it was the house's seat before the story began", why);
        Assert.Equal(keep.Id, TutorialProjection.SeatOf(w, house)?.Id);   // the map opens where the office says
        // a world taken whose id sorts first does not move it
        var taken = w.Holdings.Values.Where(h => h.IsPlanet && h.OwnerId != house.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        taken.OwnerId = house.Id; Assert.Equal(keep.Id, WarLedger.SeatOf(w, house.Id)?.Id);
        // the old seat lost, the most peopled world is the seat, and it says so
        keep.OwnerId = "oriel";
        (seat, why) = WarLedger.SeatAndWhy(w, house.Id);
        Assert.Equal(w.HoldingsOf(house.Id).Where(h => h.IsPlanet).OrderByDescending(h => h.Population).ThenBy(h => h.Id, StringComparer.Ordinal).First().Id, seat?.Id);
        Assert.StartsWith("it is the most peopled of the house's worlds", why);
        // a seat built is the seat
        house.SeatGrade = 1; house.SeatHoldingId = taken.Id;
        (seat, why) = WarLedger.SeatAndWhy(w, house.Id); Assert.Equal(taken.Id, seat?.Id); Assert.Equal("the house built its seat there", why);
    }
}
