using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Allies in the line (docs/MILITARY.md): a house in a war for another's sake stands in the other's line, is counted in the odds and in
/// the battle, and sails to where its friend fights.</summary>
public class AlliesInLineTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    /// <summary>The Old Lion at war with Oriel, a third house in it for his sake, and the ships of all three at one star.</summary>
    private static (World W, TurnController T, string Me, string Friend, string At) Set(bool forMe = true)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5); var t = new TurnController(w, Content); t.SyncRng(); t.BeginTurn();
        string me = w.Protagonist!.HouseId, friend = w.Houses.Values.Where(h => h.Id != me && h.Id != "oriel" && !World.Outsider(h.Id) && w.Fleets.Values.Any(f => f.OwnerId == h.Id && f.Strength > 0) && Economy.HeadOf(w, h) is { Alive: true }).OrderBy(h => h.Id, StringComparer.Ordinal).First().Id;
        w.Wars.Clear(); w.Joined.Clear();
        w.Wars.Add(new War { HouseA = me, HouseB = "oriel", Since = w.Turn, BegunAtTurn = w.Turning });
        w.Wars.Add(new War { HouseA = friend, HouseB = "oriel", Since = w.Turn, BegunAtTurn = w.Turning, ForAlly = forMe ? me : "" });
        string at = w.HoldingsOf("oriel").First(h => h.SystemId.Length > 0).SystemId;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == me || f.OwnerId == friend || f.OwnerId == "oriel")) { f.SystemId = at; f.DestinationId = ""; f.Readiness = 100; }
        return (w, t, me, friend, at);
    }

    [Fact]
    public void AnAlly_StandsInTheLine_AndItIsOneBattle()
    {
        var (w, t, me, friend, at) = Set(); t.Fleets.HandBattles = true;
        var alone = t.Fleets.OddsAt(w, me, Array.Empty<Fleet>(), at, seeAll: true)!.Chance;
        t.Fleets.ResolveBattles(w, TestContent.Rng());
        var b = Assert.Single(w.Joined); var us = b.Side(me); Assert.Equal(friend, Assert.Single(us.Wings).HouseId); Assert.True(us.Support > 0); Assert.Empty(b.Other(me).Wings);
        Assert.Equal(FleetSystem.StrengthAt(w, friend, at), us.Wings[0].Classes.Count);
        Assert.Contains(FleetSystem.ChanceWorking(w, b, me), l => l.Contains(w.House(friend)!.Name) && l.Contains("in your line"));
        Assert.DoesNotContain(t.Fleets.LastBattles, r => r.SystemId == at);   // and the ally fights no other battle of its own there
        int with = b.Attacker.HouseId == me ? b.Chance : 100 - b.Chance; Assert.InRange(alone, with - 3, with + 3);   // the staff's odds count them as the battle does
        w.Wars.RemoveAll(x => x.HouseA == friend); Assert.True(t.Fleets.OddsAt(w, me, Array.Empty<Fleet>(), at, seeAll: true)!.Chance <= alone);
    }

    [Fact]
    public void TwoWithTheSameEnemy_AndNothingBetweenThem_DoNotStandTogether()
    {
        var (w, _, me, friend, _) = Set(forMe: false); Assert.False(FleetSystem.StandsWith(w, friend, me, "oriel"));
        w.Wars.Single(x => x.HouseA == friend).ForAlly = me; Assert.True(FleetSystem.StandsWith(w, friend, me, "oriel")); Assert.True(FleetSystem.StandsWith(w, me, friend, "oriel")); Assert.False(FleetSystem.StandsWith(w, "oriel", me, "oriel"));
    }

    [Fact]
    public void AnAlly_SailsToWhereYouFight()
    {
        int sailed = 0;
        for (ulong seed = 1; seed <= 4 && sailed == 0; seed++)
        {
            var (w, t, me, friend, at) = Set();
            var home = w.HoldingsOf(friend).First(h => h.SystemId.Length > 0).SystemId; foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == friend)) { f.SystemId = home; f.Readiness = 100; if (f.Strength < 6) f.Strength = 6; }
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == "oriel").Skip(1)) f.Strength = 0;
            t.EndTurn(); sailed += w.Counter("allies_sailed");
        }
        Assert.True(sailed > 0);
    }

    [Fact]
    public void AHouseTakesTheSideItThinksBetterOf_WhenThatSideIsNoStronger_AndStopsWhenItsFriendHasPeace()
    {
        var (w, t, me, friend, _) = Set(); w.Tutorial = null; w.Wars.RemoveAll(x => x.HouseA == friend); w.Wars.Single().Since = w.Turn - 1;
        foreach (var h in w.Houses.Values.Where(h => h.Id != me && h.Id != "oriel" && h.Id != friend)) foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == h.Id)) f.Strength = 0;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId is "oriel")) f.Strength = 9; foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == friend)) f.Strength = 6;
        string head = Economy.HeadOf(w, w.House(friend)!)!.Id, foe = Economy.HeadOf(w, w.House("oriel")!)!.Id;
        RegardBook.Move(w, head, foe, -80, RegardBook.War, "", "test"); RegardBook.Move(w, head, w.ProtagonistId, 60, RegardBook.Gift, "", "test");
        Assert.Contains(WarSides.Would(w, me, "oriel"), x => x.house == friend); Assert.Empty(WarSides.Would(w, "oriel", me));
        for (int i = 0; i < 4 && !w.AtWar(friend, "oriel"); i++) { WarSides.Tick(w, t.Fleets, Content.ShipClasses.Words); w.Turn++; }
        var war = w.Wars.Single(x => x.HouseA == friend); Assert.True(war.Side); Assert.Equal(me, war.ForAlly); Assert.Contains(w.News, n => n.Text.Contains("takes your side") && n.Text.Contains("writes: “") && !n.Text.Contains("{"));
        t.Fleets.MakePeace(w, me, "oriel", false); WarSides.Tick(w, t.Fleets, Content.ShipClasses.Words); Assert.False(w.AtWar(friend, "oriel"));
    }
}
