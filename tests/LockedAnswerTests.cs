using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>A greyed answer says what it lacks (the price trend, 2026-12-24: "Make the house feared: not open to you", and no more).</summary>
public class LockedAnswerTests
{
    [Fact]
    public void Every_answer_that_may_be_locked_says_what_it_lacks()
    {
        string root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "the_old_lion"), 1); var t = new TurnController(w, content); t.SyncRng(); t.BeginTurn();
        var others = w.LivingCharacters().Where(c => c.Id != w.ProtagonistId).Select(c => c.Id).ToList(); var mute = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in content.Events)
        {
            var b = new Binding(w.ProtagonistId!); int i = 0; foreach (var r in e.Roles) if (!b.IsBound(r.Name)) b = b.With(r.Name, others[i++ % others.Count]);
            var ctx = new EvalContext(w, b, t.Engine.Rng, content);
            foreach (var c in e.Choices) foreach (var q in c.Requirements.Where(q => q is not PeaceTermCondition))   // said by the war's own condition: nobody is at war here
                if (ChoiceStakes.Needs(new Choice { Id = c.Id, Requirements = new[] { q }, Effects = c.Effects, Cost = c.Cost }, ctx).Count == 0) mute.Add($"{q.GetType().Name}: {e.Id}/{c.Id}");
        }
        Assert.True(mute.Count == 0, mute.Count + " say nothing:\n" + string.Join("\n", mute.Take(60)));
    }
}
