using Praetoria.Core.Presentation;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>No two openings alike (docs/EVENTS.md): what the player had in the first years of their last sagas comes less readily in the next.</summary>
public class OpeningsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static HashSet<string> Opening(ulong seed, IEnumerable<string> seen)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_risen_officer"), seed); w.SeenBefore.UnionWith(seen);
        var tc = new TurnController(w, Content); var had = new HashSet<string>();
        for (int y = 0; y < 5 && !w.IsDynastyDead; y++)
        {
            foreach (var b in tc.BeginTurn()) { if (StartPlot.NameOf(b.Fired.Def) == null) had.Add(b.Fired.Def.Id);   /* the start's own story opens the same way each time, and is meant to */ if (tc.Offer(b).FirstOrDefault(c => c.Available) is { } c) tc.Resolve(b, c.Choice.Id); }
            tc.EndTurn();
        }
        return had;
    }

    [Fact]
    public void A_saga_seldom_opens_on_what_the_last_one_did()
    {
        int plain = 0, remembered = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var last = Opening(seed, Array.Empty<string>());
            plain += Opening(seed + 1, Array.Empty<string>()).Count(last.Contains); remembered += Opening(seed + 1, last).Count(last.Contains);
        }
        Assert.True(remembered * 2 <= plain, $"{remembered} reports repeated, against {plain} with nothing remembered");
    }

    [Fact]
    public void What_was_seen_is_kept_in_a_save()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 1); w.SeenBefore.Add("the_petition");
        Assert.Contains("the_petition", SaveSystem.Deserialize(SaveSystem.Serialize(w)).SeenBefore);
    }

    /// <summary>A brother the start names stands at a graveside as "your younger brother", never as "of your blood" (the price trend, 2026-12-23).</summary>
    [Theory]
    [InlineData("the_old_lion", "bastien_castellan", "your younger brother")]
    [InlineData("the_circling_heir", "serval_castor", "your cousin")]
    [InlineData("the_fallen_house", "voss_mira", "your younger sister")]
    public void Kin_a_start_names_are_called_by_the_starts_own_word(string start, string who, string says)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 1);
        Assert.Equal(says, YearMoments.Tie(w, w.Protagonist!, w.Char(who)!));
    }
}
