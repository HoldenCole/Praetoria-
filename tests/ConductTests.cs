using System.Text.RegularExpressions;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What they say of you (docs/EVENTS.md): the answers a head gives make their name for them.</summary>
public sealed class ConductTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Lion() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 5UL);
    private static FiredEvent Fired(World w, string id) { return new FiredEvent(Content.Event(id)!, new Binding(w.ProtagonistId)); }
    private static IEnumerable<string> Of(string way) => Content.Conduct.Answers.Where(a => a.Value == way).Select(a => a.Key);
    private static bool Give(World w, string key) { var p = key.Split(':'); return Conduct.Given(w, Content, Fired(w, p[0]), p[1]); }

    [Fact]
    public void Every_way_is_a_trait_with_answers_enough_and_a_card_that_says_it()
    {
        Assert.Equal(8, Content.Conduct.Ways.Count);
        foreach (var way in Content.Conduct.Ways)
        {
            Assert.Contains(way.Kind == "nature" ? Content.Traits.Nature : Content.Traits.Aptitude, t => t.Id == way.Id);
            Assert.True(Of(way.Id).Count() >= 20, way.Id); Assert.EndsWith(".", way.Says);
            var card = Content.Event(Conduct.CalledPrefix + way.Id.ToLowerInvariant()); Assert.NotNull(card); Assert.True(card!.Moment && card.Repeatable);
            Assert.Contains(card.Choice(Conduct.WearIt)!.Effects.OfType<AddTraitEffect>(), e => e.Trait == way.Id && e.Kind == way.Kind);
            Assert.All(way.Against, a => Assert.NotNull(Content.Conduct.Way(a)));
        }
        foreach (var key in Content.Conduct.Answers.Keys) { var p = key.Split(':'); Assert.True(Content.Event(p[0])?.Choice(p[1]) != null, key); }
    }

    [Fact]
    public void Two_answers_of_a_kind_open_what_is_kept_for_it_and_four_bring_the_card()
    {
        var w = Lion(); var me = w.Protagonist!; me.NatureTraits.Clear(); me.AptitudeTraits.Clear(); me.NatureTraits.Add("Proud");
        var ec = new EvalContext(w, Fired(w, "the_inherited_debt").Binding, null!, Content); var debt = Content.Event("the_inherited_debt")!.Choice("honor_it")!;
        Assert.Equal("needs one who is Honourable (you are Proud), or who has acted so twice", ChoiceStakes.Unmet(debt, ec));
        var keys = Of("Honorable").Take(4).ToList();
        Assert.False(Give(w, keys[0])); Assert.Contains("or who has acted so twice: you have once", ChoiceStakes.Unmet(debt, ec));
        Assert.False(Give(w, keys[1])); Assert.All(debt.Requirements, r => Assert.True(r.Evaluate(ec)));
        Assert.Equal(("Honorable", 2, 4), Conduct.Toward(Content, me).Select(x => (x.Way, x.Count, x.Of)).First());
        // an answer of the opposite kind takes one back
        Give(w, Of("Schemer").First()); Assert.Equal(1, Conduct.Count(me, "Honorable")); Give(w, keys[1]);
        Assert.False(Give(w, keys[2])); Assert.True(Give(w, keys[3])); Assert.True(w.HasFlag("called_honorable"));
    }

    [Fact]
    public void To_wear_the_name_makes_it_your_nature_and_ends_its_opposite_and_to_refuse_it_lives_it_down()
    {
        var w = Lion(); var me = w.Protagonist!; me.NatureTraits.Clear(); me.AptitudeTraits.Clear(); me.AptitudeTraits.Add("Schemer");
        foreach (var k in Of("Honorable").Take(4)) Give(w, k);
        var card = Fired(w, "called_honorable"); var ec = new EvalContext(w, card.Binding, null!, Content);
        foreach (var e in card.Def.Choice(Conduct.WearIt)!.Effects.OfType<AddTraitEffect>()) e.Apply(ec);
        Conduct.Given(w, Content, card, Conduct.WearIt);
        Assert.Contains("Honorable", me.NatureTraits); Assert.DoesNotContain("Schemer", me.AptitudeTraits); Assert.False(w.HasFlag("called_honorable"));
        Assert.Contains(w.History, h => h.Text.Contains("any longer"));

        foreach (var k in Of("Greedy").Take(4)) Give(w, k);
        Assert.True(w.HasFlag("called_greedy")); Conduct.Given(w, Content, Fired(w, "called_greedy"), "give_something_away");
        Assert.Equal(1, Conduct.Count(me, "Greedy")); Assert.DoesNotContain("Greedy", me.AptitudeTraits);
    }

    [Fact]
    public void An_heir_is_not_told_what_the_dead_were_called()
    {
        var w = Lion(); foreach (var k in Of("Just").Take(4)) Give(w, k);
        bool had = Conduct.Has(w.Protagonist!, "Just"); Assert.Equal(!had, w.HasFlag("called_just"));
        w.Protagonist!.Conduct.Clear(); Conduct.Settle(w, Content); Assert.False(w.HasFlag("called_just"));
    }

    [Fact]
    public void An_answer_that_shows_a_nature_says_so_on_a_chip()
    {
        var w = Lion(); var me = w.Protagonist!; me.NatureTraits.Clear(); me.AptitudeTraits.Clear();
        var chip = Conduct.Chip(Content, w, Content.Event("the_grain_dole")!.Choice("fund_the_dole")!, me)!;
        Assert.Equal("Just", chip.Figure); Assert.Equal("Shows you just: your first of four before people call you so", chip.Words); Assert.True(chip.Good);
        me.NatureTraits.Add("Just"); Assert.Null(Conduct.Chip(Content, w, Content.Event("the_grain_dole")!.Choice("fund_the_dole")!, me));
    }
}
