using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>A storm of a besieged world, fought on the ground in the saga (docs/GROUND.md, "A landing in the war").</summary>
public class LandingTests
{
    private readonly ITestOutputHelper _out; public LandingTests(ITestOutputHelper o) => _out = o;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    /// <summary>The player's house (vega) over the forge of corwin, or corwin's fleet over the player's own world.</summary>
    private static (World w, FleetSystem fleets, Holding h, Siege s) Besieging(int hulls = 8, bool ours = true, int turn = 3, bool hand = true)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "academy_crucible"), 1); w.Turn = turn;
        var fleets = new FleetSystem(Content.Fleets, Content.Holdings) { HandBattles = hand, Landings = Content.Landings }; fleets.DeclareWar(w, "vega", "corwin");
        string by = ours ? "vega" : "corwin", of = ours ? "corwin" : "vega"; w.Fleets.Remove("fleet_" + of); var h = ours ? w.Holding("corwin_forge")! : w.HoldingsOf("vega").First(x => x.IsPlanet && x.SystemId.Length > 0);
        var f = w.Fleets["fleet_" + by]; f.SystemId = h.SystemId; f.Strength = hulls; f.Ships.Clear(); f.Readiness = 100; f.DestinationId = "";
        var s = new Siege { HoldingId = h.Id, BesiegerId = by, Turns = 2, Required = 5 }; w.Sieges[h.Id] = s; foreach (var x in new[] { "vega", "corwin" }) { w.House(x)!.Treasury.Manpower = 50; w.House(x)!.Treasury.Credits = 100; }
        if (ours) s.Way = FleetSystem.Storm; return (w, fleets, h, s);
    }
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());

    [Fact]
    public void AStormOfOurs_WaitsToBeLed_AndTakesItsManpower()
    {
        var (w, fleets, h, s) = Besieging(); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings);
        Assert.Equal(0, l.Mine); Assert.Equal("corwin", h.OwnerId); Assert.Equal(50 - l.Manpower, w.House("vega")!.Treasury.Manpower); Assert.InRange(l.Attack.Count, 4, 6); Assert.InRange(l.Defend.Count, 3, 7);
        Assert.All(l.Attack.Concat(l.Defend), c => { Assert.InRange(c.Men, 20, 100); Assert.DoesNotContain("{", c.Name); }); Assert.Equal(l.Attack.Count, l.Attack.Select(c => c.Name).Distinct().Count());
        Assert.Contains("landing", fleets.SiegeOrderRefusal(w, h, "vega", FleetSystem.Bribe)); Assert.Equal(l.Attack.Select(c => c.Name).OrderBy(x => x), w.LandCompanies.Select(c => c.Name).OrderBy(x => x));
    }

    [Fact]
    public void AStormAgainstUs_WaitsToo_AndOneBetweenOthersDoesNot()
    {
        var (w, fleets, h, _) = Besieging(12, ours: false); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); Assert.Equal(1, l.Mine); Assert.Equal("vega", h.OwnerId);
        Assert.NotNull(new CallOffLandingCommand(w.ProtagonistId, l.Id, fleets).Refusal(Ctx(w)));
        var (w2, f2, _, _) = Besieging(hand: false); f2.ResolveConquests(w2); Assert.Empty(w2.Landings); Assert.Equal(1, w2.Counter(FleetSystem.StormsCarriedCounter) + w2.Counter(FleetSystem.StormsFailedCounter));
    }

    [Fact]
    public void TheGarrisonIsAsStrongAsTheWalls_SoTheOddsAreTheStorms()
    {
        for (int hulls = 2; hulls <= 24; hulls += 2)
        {
            var (w, fleets, _, _) = Besieging(hulls); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); l.Leads[0] = l.Leads[1] = "";
            Assert.InRange(FleetSystem.LandingChance(w, l) - l.Chance, -4, 4);
        }
    }

    [Fact]
    public void LeftToThoseWhoLeadIt_ItEnds_AndCostsWhatItCost()
    {
        int won = 0, lost = 0;
        for (int turn = 1; turn <= 14; turn++)
        {
            var (w, fleets, h, s) = Besieging(5, turn: turn); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); int before = l.Attack.Sum(c => c.Men);
            Assert.True(new CommandExecutor().TryExecute(new LeaveLandingCommand(w.ProtagonistId, l.Id, fleets), Ctx(w))); Assert.Empty(w.Landings); Assert.True(l.Fought); Assert.NotEmpty(l.Told);
            if (l.Carried) { won++; Assert.Equal("vega", h.OwnerId); Assert.Equal(l.Leads[0], FleetSystem.LandingLed(w, h.Id)); Assert.False(w.Sieges.ContainsKey(h.Id)); } else { lost++; Assert.Equal(1, s.StormsFailed); }
            Assert.True(l.Attack.Sum(c => c.Men) < before); Assert.All(w.LandCompanies, c => Assert.Equal(1, c.Fights));
            Assert.DoesNotContain("—", string.Join(" ", l.Told)); Assert.DoesNotContain("{", string.Join(" ", l.Told));
        }
        _out.WriteLine($"It carried {won} and was thrown back {lost}"); Assert.True(won > 0 && lost > 0);
    }

    [Fact]
    public void LedByHand_WhatWasFoughtIsWhatHappens_AndTheOldCompaniesComeAgain()
    {
        var (w, fleets, h, s) = Besieging(16); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); var ctx = Ctx(w); var ex = new CommandExecutor();
        var second = FleetSystem.LandingLeaders(w, l, 0).First(c => c.Id != l.Leads[0]); Assert.True(ex.TryExecute(new LandingLeaderCommand(w.ProtagonistId, l.Id, second.Id, fleets), ctx)); Assert.Equal(second.Id, l.Leads[0]);
        Assert.True(ex.TryExecute(new LandingSurgeonsCommand(w.ProtagonistId, l.Id, fleets), ctx)); Assert.Equal(100 - FleetSystem.SurgeonsCost, w.House("vega")!.Treasury.Credits);
        var b = fleets.LandingBattle(w, l, true); Assert.Equal(0, b.Player); Assert.False(ex.TryExecute(new FoughtLandingCommand(w.ProtagonistId, l.Id, b, fleets), ctx));
        b.Winner = 1; b.Ended = "dark"; b.Companies[0].Won = 4; foreach (var c in b.Companies.Where(c => c.Side == 0)) c.Men = 50; string first = l.Attack[0].Name;
        Assert.True(ex.TryExecute(new FoughtLandingCommand(w.ProtagonistId, l.Id, b, fleets), ctx)); Assert.False(l.Carried); Assert.Equal("corwin", h.OwnerId); Assert.Equal(h.Name, w.LandCompanies.Single(c => c.Name == first).Honour);
        s.Way = FleetSystem.Storm; w.Turn++; fleets.ResolveConquests(w); if (w.Landings.Count == 1) { Assert.Contains(w.Landings[0].Attack, c => c.Name == first && c.Men == 100); }
    }

    [Fact]
    public void ItIsStoodDown_WhenThePeaceComesFirst_OrTheFleetGoes()
    {
        var (w, fleets, _, _) = Besieging(); fleets.ResolveConquests(w); fleets.MakePeace(w, "vega", "corwin", false); Assert.Empty(w.Landings); Assert.Equal(50, w.House("vega")!.Treasury.Manpower);
        var (w2, f2, _, _) = Besieging(); f2.ResolveConquests(w2); w2.Fleets["fleet_vega"].SystemId = "elsewhere"; f2.StandDownLandings(w2); Assert.Empty(w2.Landings);
    }

    [Fact]
    public void TheWordsAreAllThere()
    {
        foreach (bool ours in new[] { true, false })
        {
            var (w, fleets, h, _) = Besieging(12, ours); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); string body = LandingProse.Body(w, l); _out.WriteLine("    " + body); Assert.InRange(body.Split(' ').Length, 25, 110);
            var b = fleets.LandingBattle(w, l, true); var d = LandingProse.Written(w, l, b, Content.Landings); Assert.Equal(8, d.Places.Count); Assert.DoesNotContain("{", d.Opening + d.Attacker.Voice.Won + d.Defender.Voice.Fell); _out.WriteLine("    " + d.Opening);
        }
        foreach (var k in Content.Landings.Ground.Fields.Keys) Assert.All(Content.Landings.Places[k], p => Assert.Equal(8, p.Count));
    }

    /// <summary>The figure on the letter against what comes of it when both sides are left to their captains.</summary>
    [Fact]
    public void TheOddsShown_AreTheOddsFought()
    {
        foreach (int hulls in new[] { 3, 6, 14 })
        {
            int n = 60, carried = 0; double said = 0; var (w, fleets, h, _) = Besieging(hulls); fleets.ResolveConquests(w); var l = Assert.Single(w.Landings);
            var runs = new int[n]; string[] grounds = { "forge", "farm", "ice", "city" };
            for (int i = 0; i < n; i++) { l.Seed = (ulong)(i * 7919 + 13) * 0x9E3779B97F4A7C15UL; var b = fleets.LandingBattle(w, l, false); while (!b.Over) GroundSystem.Tick(b); if (b.Winner == 0) carried++; said = b.Chance; }
            _out.WriteLine($"It says {said} on {l.Ground} with {hulls} hulls, and carried {100.0 * carried / n:0}"); Assert.InRange(100.0 * carried / n - said, -20, 20);
        }
    }
}
