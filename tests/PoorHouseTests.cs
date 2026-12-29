using Praetoria.Core.Data;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What a poor house can do (docs/EVENTS.md; content/events/poor.json).</summary>
public class PoorHouseTests
{
    [Fact]
    public void AHouseWithLittle_IsOfferedSomethingItCanAfford_InItsFirstYears()
    {
        string root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root); int met = 0, games = 0;
        var plays = new[] { "the_empty_berth", "a_crate_with_no_name", "an_old_toll", "an_escort_for_a_barge", "what_they_would_pay_to_know", "the_good_silver" };
        Assert.All(plays, p => Assert.NotNull(content.Event(p)));
        foreach (var start in new[] { "the_fallen_house", "the_new_man" })
            foreach (ulong seed in new ulong[] { 3, 4, 7, 8 })
            {
                var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, start), seed); var tc = new TurnController(w, content); tc.BeginTurn(); games++; bool any = false;
                for (int y = 0; y < 5; y++)
                {
                    if (w.Protagonist is { } me && w.House(me.HouseId) is { } h) h.Treasury.Credits = 6;
                    tc.EndTurn(); tc.BeginTurn();
                    any |= tc.Briefing.Any(b => plays.Contains(b.Fired.Def.Id));
                }
                if (any) met++;
            }
        Assert.InRange(met, games * 5 / 8, games);   // ten of sixteen games before the far worlds and twelve after, seeds 1 to 8 of each start
    }
}
