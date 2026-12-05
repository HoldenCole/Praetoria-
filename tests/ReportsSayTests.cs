using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Reports say what matters (docs/QOL_PLAYTEST.md, item 15): one who asks to be named heir names who loses by it, with what they
/// think of you and what they are like; leading from the front shows its chips; an answer whose change comes at the year's end does not
/// say that nothing changed.</summary>
public class ReportsSayTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, TurnController tc, Character me) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        var tc = new TurnController(w, Content); tc.BeginTurn(); return (w, tc, w.Protagonist!);
    }

    [Fact]
    public void One_who_asks_to_be_named_heir_names_who_loses_by_it()
    {
        var (w, tc, me) = Start(); var heir = DynastySystem.FindHeir(w, me)!;
        var asker = AmbitionSystem.Members(w, w.House(me.HouseId)!).First(c => c.Id != heir.Id);
        asker.NatureTraits = new HashSet<string> { Content.Traits.Nature[0].Id };
        asker.Pursuit ??= new Pursuit(); asker.Pursuit.Request = AmbitionSystem.Heir; asker.Pursuit.RequestSince = w.Turn;
        Assert.Equal(heir.Id, AmbitionSystem.PassedOverBy(w, me, asker)?.Id);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Key == Questions.Request + ":" + asker.Id);
        Assert.Contains($"stands before {heir.Name}", q.Body); Assert.Contains("who stands first by the law of the house now", q.Body);
        Assert.Contains(Regard.Signed(w.GetRelationship(asker.Id, me.Id)?.Disposition ?? 0), q.Facts);
        Assert.Contains(ProfileProjection.TraitName(Content, Content.Traits.Nature[0].Id).ToLowerInvariant(), q.Facts);
        Assert.Contains($"the regard of {heir.Name}, who would have had it", q.Facts);
        var grant = Assert.Single(q.Answers, a => a.Id == "grant");
        Assert.Contains(grant.Items, s => s.PersonId == heir.Id && s.Amount == -AmbitionSystem.PassedOverRegard);
        Assert.Contains(grant.Items, s => s.PersonId == asker.Id && s.Amount == AmbitionSystem.GrantRegard);
        Assert.DoesNotContain("—", q.Body + q.Facts);
    }

    [Fact]
    public void Leading_from_the_front_shows_its_power_and_its_risk()
    {
        var (w, _, me) = Start(); var def = Content.Event("the_front_or_the_flag")!; var front = def.Choice("the_front")!;
        var ctx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var items = ChoiceStakes.Items(front, ctx, me);
        var power = Assert.Single(items, i => i.Kind == "front:power"); Assert.Equal("+10%", power.Figure); Assert.True(power.Good);
        var risk = Assert.Single(items, i => i.Kind == "front:risk"); Assert.Equal("×2", risk.Figure); Assert.False(risk.Good);
        Assert.Equal("Twice the risk of dying in battle", risk.Words);
        Assert.Contains("+10 percent power in battle, and twice the risk of dying in it", ChoiceStakes.Of(front, ctx, me));
    }

    [Fact]
    public void An_answer_that_leaves_a_mark_for_the_years_end_is_pending_and_one_that_only_writes_is_not()
    {
        var (w, tc, me) = Start();
        var named = Content.Event("the_heir_is_named")!;
        var before = Changes.Take(w, Content);
        tc.Engine.Resolve(new FiredEvent(named, new Binding(me.Id)), w, "let_it_be_known_quietly");
        Assert.Empty(Changes.Since(w, Content, before)); Assert.False(Changes.Pending(w, before));
        var front = Content.Event("the_front_or_the_flag")!;
        before = Changes.Take(w, Content);
        tc.Engine.Resolve(new FiredEvent(front, new Binding(me.Id)), w, "the_front");
        Assert.True(Changes.Pending(w, before));
    }
}
