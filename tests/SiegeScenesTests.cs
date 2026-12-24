using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Scenes under the walls (docs/MILITARY.md; content/events/siege.json).</summary>
public class SiegeScenesTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, Siege s, Holding h) Pressed(int turns = 1, int required = 4)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var me = w.Protagonist!;
        var h = w.Holdings.Values.First(x => x.IsPlanet && x.OwnerId.Length > 0 && x.OwnerId != me.HouseId && w.House(x.OwnerId) is { } o && Economy.HeadOf(w, o) is { Alive: true });
        var s = new Siege { HoldingId = h.Id, BesiegerId = me.HouseId, Turns = turns, Required = required }; w.Sieges[h.Id] = s; SiegeScenes.Project(w); return (w, s, h);
    }

    [Fact]
    public void ThePressedSiege_IsMarked_WithWhoHoldsIt_AndNamed()
    {
        var (w, s, h) = Pressed();
        Assert.True(w.HasFlag(SiegeScenes.PressedFlag)); Assert.False(w.HasFlag(SiegeScenes.NearFlag));
        var holder = Assert.Single(w.Characters.Values, c => c.Flags.Contains(SiegeScenes.HolderChar)); Assert.Equal(h.OwnerId, holder.HouseId);
        var ec = new EvalContext(w, new Binding(w.ProtagonistId).With("holder", holder.Id), WorldBuilder.RngFor(w), Content);
        Assert.Equal(h.Name, TextRenderer.Substitute("{fact:siege_world|a world}", ec));
        s.Turns = 3; SiegeScenes.Project(w); Assert.True(w.HasFlag(SiegeScenes.NearFlag));
        w.Sieges.Clear(); SiegeScenes.Project(w); Assert.False(w.HasFlag(SiegeScenes.PressedFlag)); Assert.DoesNotContain(w.Characters.Values, c => c.Flags.Contains(SiegeScenes.HolderChar));
    }

    [Fact]
    public void AnAnswer_MovesTheClock_NeverToTheEnd_AndTheChipSaysSo()
    {
        var (w, s, h) = Pressed(); var ec = new EvalContext(w, new Binding(w.ProtagonistId), WorldBuilder.RngFor(w), Content);
        var before = Changes.Take(w, Content); new SiegeClockEffect(1).Apply(ec); Assert.Equal(2, s.Turns);
        var chip = Assert.Single(Changes.Since(w, Content, before), i => i.Kind == "siege"); Assert.Equal("−1 year", chip.Figure); Assert.Contains(h.Name, chip.Words); Assert.True(chip.Good);
        new SiegeClockEffect(5).Apply(ec); Assert.Equal(3, s.Turns); new SiegeClockEffect(1).Apply(ec); Assert.Equal(3, s.Turns);
        new SiegeClockEffect(-9).Apply(ec); Assert.Equal(0, s.Turns);
    }

    [Fact]
    public void WhileASiegeStands_TheReportsBringAScene()
    {
        var ids = Content.Events.Where(e => e.Conditions.OfType<WorldFlagCondition>().Any(c => c.Flag == SiegeScenes.PressedFlag)).Select(e => e.Id).ToHashSet(); Assert.Equal(6, ids.Count);
        var (w, s, h) = Pressed(1, 9); var me = w.Protagonist!; var fleet = w.Fleets.Values.First(f => f.OwnerId == me.HouseId);
        fleet.SystemId = h.SystemId; fleet.DestinationId = ""; fleet.Strength = 30; w.Wars.Add(new War { HouseA = me.HouseId, HouseB = h.OwnerId });
        foreach (var f in w.Fleets.Values.Where(f => f.SystemId == h.SystemId && f.OwnerId != me.HouseId).ToList()) w.Fleets.Remove(f.Id);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var told = Assert.Single(tc.Briefing, b => ids.Contains(b.Fired.Def.Id));
        foreach (var o in tc.Offer(told).Where(o => o.Available)) if (tc.Resolve(told, o.Choice.Id)) break;
        Assert.NotNull(told.Reply);
        SiegeScenes.Project(w); Assert.False(SiegeScenes.Due(w)); w.Turn += 2; Assert.True(SiegeScenes.Due(w));
    }
}
