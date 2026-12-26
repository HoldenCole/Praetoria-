using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Things to do in the first years: letters from the agents of a scheme (SchemeSteps), and the friend with the keys, who may turn (FamilyThread; docs/EVENTS.md).</summary>
public class EarlyYearsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase C = ContentLoader.LoadFromDirectory(Root);
    private static World Begin(string start = "the_old_lion") => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 5);
    private static Character Other(World w) => w.Houses.Values.Where(h => h.Id != w.Protagonist!.HouseId && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => Economy.HeadOf(w, h)).First(c => c is { Alive: true } && SchemeSystem.StartRefusal(w, w.Protagonist, c, SchemeSystem.Spy) == null)!;

    [Fact]
    public void EveryLetter_HasThreeWaysOn_AndEachIsKeptOnTheScheme()
    {
        foreach (string kind in SchemeSystem.Kinds) for (int letter = 0; letter < 2; letter++)
        {
            var w = Begin(); var me = w.Protagonist!; var h = w.House(me.HouseId)!; h.Treasury.Credits = 50; h.Treasury.Influence = 9; var t = Other(w); var s = SchemeSystem.Start(w, me, t, kind); s.Letters = letter; Assert.Null(SchemeSteps.Waiting(w)); w.Turn++; s.Progress = 30; Assert.Same(s, SchemeSteps.Waiting(w));
            var l = SchemeSteps.Of(s, t); Assert.Equal(3, l.Ways.Select(y => y.Id).Distinct().Count()); Assert.InRange(l.Body.Split(' ').Length, 60, 125); Assert.InRange(l.Title.Split(' ').Length, 2, 7); Assert.Equal(1, l.Body.Split(t.Name).Length - 1);
            foreach (var y in l.Ways) { Assert.InRange(y.Says.Split(' ').Length, 3, 16); Assert.Null(SchemeSteps.Refusal(w, s.Id, y.Id)); Assert.DoesNotContain(l.Ways, o => o != y && o.Edge >= y.Edge && o.Speed >= y.Speed && o.Risk <= y.Risk && o.Credits <= y.Credits && o.Influence <= y.Influence && o.Strain <= y.Strain); }
            var way = l.Ways[letter]; SchemeSteps.Answer(w, s.Id, way.Id); Assert.Equal(way.Edge, s.Edge); Assert.Equal(way.Risk, s.Risk); Assert.Equal(letter + 1, s.Letters); Assert.Equal(50 - way.Credits, h.Treasury.Credits); Assert.Null(SchemeSteps.Waiting(w)); Assert.NotNull(SchemeSteps.Refusal(w, s.Id, way.Id));
        }
    }

    [Theory]
    [InlineData("how_much_sit_down", "whose_coat_is_it", "trust_you_with_all_nine", "what_the_coat_cost")]
    [InlineData("after_the_quarter_day", "whose_coat_is_it", "trust_you_with_all_nine", "what_the_coat_cost")]
    [InlineData("everybody_has_a_sister", "whose_coat_is_it", "trust_you_with_all_nine", "the_door_was_open")]
    [InlineData("how_much_sit_down", "it_suits_you", "change_the_lock", "the_door_was_open")]
    public void TheFriendWithTheKeys_SellsTheHouse_OrDoesNot_ByHowTheyWereDealtWith(string a, string b, string c, string end)
    {
        var w = Begin(); var me = w.Protagonist!; var h = w.House(me.HouseId)!; h.Treasury.Credits = 50; h.Treasury.Influence = 9; var friend = w.LivingCharacters().First(x => x.HouseId == me.HouseId && x.Id != me.Id && x.Age >= 20); friend.Flags.Add("thread_keys"); w.WorldFlags.Add("thread:keys");
        var bind = new Dictionary<string, string> { ["self"] = me.Id, ["friend"] = friend.Id };
        foreach (var (id, how) in new[] { ("one_thing_while_im_here", a), ("a_better_coat", b), ("the_wrong_nail", c) }) { var def = C.Event(id)!; foreach (var e in def.Choices.First(x => x.Id == how).Effects) e.Apply(new EvalContext(w, Binding.From(bind), new Praetoria.Core.Rng.SplitMix64Rng(1), C)); }
        var ctx = new EvalContext(w, Binding.From(bind), new Praetoria.Core.Rng.SplitMix64Rng(1), C); bool turned = C.Event("the_door_was_open")!.Conditions.OfType<CounterCondition>().All(x => x.Evaluate(ctx)), stood = C.Event("what_the_coat_cost")!.Conditions.OfType<CounterCondition>().All(x => x.Evaluate(ctx));
        Assert.Equal(end == "the_door_was_open", turned); Assert.Equal(!turned, stood);
        if (turned) { foreach (var e in C.Event("the_door_was_open")!.Choices.First(x => x.Id == "shut_both_doors").Effects) e.Apply(ctx); Assert.NotEqual(me.HouseId, friend.HouseId); Assert.DoesNotContain(friend.Id, h.Members); Assert.Contains(friend.Id, w.House(friend.HouseId)!.Members); }
    }
}
