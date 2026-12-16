using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the New Man playthrough of 2026-12-16 found in its courts: the clerk said "It was not law" of a praetor who had ruled on the
/// law, as the report under it said.</summary>
public class NewManFindingsTests
{
    private static World Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_new_man"), 7);
        return w;
    }

    [Theory]
    [InlineData(LadderSystem.LawHow, "It was the law")]
    [InlineData(LadderSystem.DoubtfulHow, "The law could have gone either way")]
    [InlineData(LadderSystem.BentHow, "It was not law")]
    [InlineData(LadderSystem.PraetorTermsHow, "Half is not nothing")]
    public void A_suit_lost_is_said_by_how_the_praetor_ruled(string how, string said)
    {
        var w = Start(); var mine = w.Protagonist!.HouseId;
        var them = w.Houses.Values.First(h => h.Id != mine && !World.Outsider(h.Id)).Id;
        w.WorldFlags.Add("case_lost");
        w.Judgments.Add(new JudgmentRecord { Turn = w.Turn, Kind = "suit", WinnerId = them, LoserId = mine, Sum = 10, Set = 10, Matter = "debt", How = how, Judge = "Octavia Marrow" });
        var line = Said.CourtPleaderSays(w);
        Assert.Contains($"“{said},”", line);
        if (how != LadderSystem.BentHow) Assert.DoesNotContain("It was not law", line);
        Assert.EndsWith("”", line);
    }
}
