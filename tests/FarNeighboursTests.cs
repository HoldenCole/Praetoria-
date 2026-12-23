using System.Linq;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Galaxy;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The five far neighbours' cards (docs/BEYOND.md, "The far neighbours"; content/events/neighbours.json).</summary>
public class FarNeighboursTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static readonly string[] Far = { "karsk", "orrin", "selkath", "tallow", "veyran" };

    private static NationSystem Beyond() => new(Content.Nations, new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction));
    private static World Begun()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        NationSystem.Seed(w, Content.Nations); Beyond().Tick(w);
        return w;
    }
    private static EvalContext Ctx(World w) => new(w, new Binding(w.ProtagonistId), TestContent.Rng(), Content);
    private static bool Open(World w, EventDef e) => e.Conditions.All(c => c.Evaluate(Ctx(w)));
    private static EventDef[] Cards(string nation) => Content.Events.Where(e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag == NationSystem.QuietFlag + nation)).ToArray();

    [Fact]
    public void EachNation_HasAnOpening_AndTwoCardsThatFollowFromTwoOfItsAnswers()
    {
        foreach (var n in Far)
        {
            var cards = Cards(n); Assert.Equal(3, cards.Length);
            var first = Assert.Single(cards, c => !c.Conditions.OfType<EventFiredCondition>().Any());
            var set = first.Choices.SelectMany(c => c.Effects.OfType<SetCharFlagEffect>()).Select(f => f.Flag).ToHashSet();
            var read = cards.Where(c => c != first).Select(c =>
            {
                var after = Assert.Single(c.Conditions.OfType<EventFiredCondition>()); Assert.Equal(first.Id, after.EventId); Assert.Equal(2, after.Years);
                return Assert.Single(c.Conditions.OfType<CharFlagCondition>()).Flag;   // on the one who answered: a successor is not told "you gave a name"
            }).ToHashSet();
            Assert.Equal(set, read); Assert.Equal(2, set.Count);
        }
    }

    [Fact]
    public void TheirCardsCome_OnlyWhileTheNationIsQuiet()
    {
        var w = Begun(); w.Turn = 10;
        foreach (var n in Far)
        {
            var first = Cards(n).Single(c => !c.Conditions.OfType<EventFiredCondition>().Any());
            Assert.True(Open(w, first), first.Id);
            w.WorldFlags.Remove(NationSystem.QuietFlag + n); Assert.False(Open(w, first), first.Id);
        }
        var veyran = w.Nations.Single(n => n.Id == "veyran"); veyran.SubduedUntil = 99;
        Beyond().Tick(w);
        Assert.False(w.HasFlag(NationSystem.QuietFlag + "veyran")); Assert.True(w.HasFlag(NationSystem.QuietFlag + "karsk"));
    }

    [Fact]
    public void AnAnswer_MovesTheirRegard_AndTheChipAndWhatCameOfItSaySo()
    {
        var w = Begun(); var nation = w.Nations.Single(n => n.Id == "veyran"); int was = nation.Disposition;
        var card = Content.Events.Single(e => e.Id == "a_question_from_ashmere"); var send = card.Choices.Single(c => c.Id == "send_the_book");
        var chip = ChoiceStakes.Items(send, Ctx(w), w.Protagonist!).Single(i => i.Kind == "nation:veyran");
        Assert.Equal("+12", chip.Figure); Assert.Equal("with the Veyran Regency", FigureWords.Of(chip));
        foreach (var e in send.Effects) e.Apply(Ctx(w));
        Assert.Equal(was + 12, nation.Disposition);
        nation.Disposition = 95; new AdjustNationEffect("veyran", 12).Apply(Ctx(w)); Assert.Equal(100, nation.Disposition);
        Assert.DoesNotContain(ChoiceStakes.Items(send, Ctx(w), w.Protagonist!), i => i.Kind == "nation:veyran");   // no chip for what will not move
        new AdjustNationEffect("nobody", 5).Apply(Ctx(w));
    }
}
