using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The capital of the Republic taken by a house (docs/MILITARY.md, "The capital taken").</summary>
public class CapitalFallTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, Holding seat, string from) Fallen()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var me = w.Protagonist!;
        var seat = w.PlanetOf(w.Galaxy!.Capital)!; string from = seat.OwnerId; if (from == me.HouseId) { from = w.Houses.Keys.First(h => h != me.HouseId && w.OfTheReach(h)); }
        seat.OwnerId = me.HouseId; CapitalFall.Taken(w, seat, me.HouseId, from); return (w, seat, from);
    }

    [Fact]
    public void TheHousesTakeSides_AndTheRepublicIsNotSound()
    {
        var w0 = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5);
        var (w, _, from) = Fallen(); var against = CapitalFall.Against(w); Assert.NotEmpty(against); Assert.DoesNotContain(against, c => c.HouseId == from || c.HouseId == w.Protagonist!.HouseId);
        foreach (var c in against) Assert.Equal(Math.Max(-100, Opinion.OfYou(w0, c.Id) - CapitalFall.AgainstLoses), Opinion.OfYou(w, c.Id));
        Assert.True(w.HasFlag(CapitalFall.TakenFlag)); Assert.Contains(CaesarSystem.Troubles(w), t => t.Contains("capital")); Assert.Contains("sent word", w.Facts[CapitalFall.SidesFact]);
        w.Turn += CapitalFall.Fresh; Assert.DoesNotContain(CaesarSystem.Troubles(w), t => t.Contains("capital"));
    }

    [Fact]
    public void KeptByForce_TheStrongestGoToWar_GivenBack_TheyAreEased()
    {
        var (w, _, _) = Fallen(); var c = CapitalFall.Against(w).First(); int was = Opinion.OfYou(w, c.Id); CapitalFall.Answer(w, CapitalFall.Give); Assert.Equal(was + CapitalFall.GivenBack, Opinion.OfYou(w, c.Id)); Assert.Empty(CapitalFall.Against(w));
        var (w2, _, _) = Fallen(); string mine = w2.Protagonist!.HouseId; var tc = new TurnController(w2, Content);
        var ec = new EvalContext(w2, new Binding(w2.ProtagonistId), WorldBuilder.RngFor(w2), Content); int wars = w2.Wars.Count(x => x.Involves(mine)); new CapitalTermsEffect("rule").Apply(ec);
        CapitalFall.Tick(w2, tc.Fleets); Assert.InRange(w2.Wars.Count(x => x.Involves(mine)) - wars, 1, CapitalFall.League); Assert.False(w2.HasFlag(CapitalFall.LeagueFlag));
        CapitalFall.Tick(w2, tc.Fleets); Assert.Empty(CapitalFall.Against(w2));
    }

    [Fact]
    public void TheYearAfter_TheKeysAreAlwaysBrought()
    {
        var (w, _, _) = Fallen(); var tc = new TurnController(w, Content); tc.BeginTurn();
        var keys = Assert.Single(tc.Briefing, b => b.Fired.Def.Id == "the_keys_of_the_house"); Assert.Contains("sent word", TextRenderer.Substitute(Content.Text("the_keys_of_the_house")!.Body, new EvalContext(w, keys.Fired.Binding, WorldBuilder.RngFor(w), Content)));
        Assert.True(tc.Resolve(keys, "give_the_keys_back")); Assert.NotNull(keys.Reply);
    }
}
