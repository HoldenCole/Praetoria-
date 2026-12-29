using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>How you came here: a start's opening scenes (docs/EVENTS.md).</summary>
public class PrologueTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    public static IEnumerable<object[]> Starts() => Content.Prologue.All.Keys.Select(k => new object[] { k });

    [Fact]
    public void EveryOpenStart_HasItsScenes()
    {
        Assert.Equal(new[] { "the_academy", "the_circling_heir", "the_fallen_house", "the_imperial_court", "the_institute", "the_middle_watch", "the_new_man", "the_old_lion", "the_risen_officer" },
            Content.Prologue.All.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Empty(Content.Campaigns.All.Where(c => Content.Prologue.Of(c.Start).Count > 0));
    }

    [Theory, MemberData(nameof(Starts))]
    public void ItsScenesAreDueOnce_AndEachAnswerIsKept(string start)
    {
        int answers = Content.Prologue.Of(start)[^1].Choices.Count; Assert.Equal(3, answers);
        for (int i = 0; i < answers; i++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 5); var tc = new TurnController(w, Content); tc.BeginTurn();
            var scenes = PrologueCommand.Due(w, Content); Assert.Equal(3, scenes.Count);
            foreach (var s in scenes)
            {
                var ec = PrologueCommand.Context(w, Content, s, WorldBuilder.RngFor(w));
                if (s.Who.Length > 0) Assert.NotNull(w.Char(s.Who));
                foreach (var line in new[] { s.Text }.Concat(s.Choices.SelectMany(c => new[] { c.Label, c.Says, c.Came }))) Assert.DoesNotContain("{", Praetoria.Core.Events.TextRenderer.Substitute(line, ec));
            }
            var pick = scenes[^1].Choices[i];
            Assert.True(tc.Executor.TryExecute(new PrologueCommand(w.ProtagonistId, Content, pick.Id), new CommandContext(w, WorldBuilder.RngFor(w))));
            Assert.EndsWith(pick.Came, w.Came); Assert.Contains("came:" + pick.Id, w.WorldFlags);
            Assert.Empty(PrologueCommand.Due(w, Content));
            Assert.False(tc.Executor.TryExecute(new PrologueCommand(w.ProtagonistId, Content, pick.Id), new CommandContext(w, WorldBuilder.RngFor(w))));
        }
    }

    [Fact]
    public void AfterTheFirstYear_NoneIsDue()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_new_man"), 5); w.Turn = 2;
        Assert.Empty(PrologueCommand.Due(w, Content));
    }
}
