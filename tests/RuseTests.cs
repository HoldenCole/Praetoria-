using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Ruses of war (docs/MILITARY.md, "Ruses of war").</summary>
public class RuseTests
{
    private readonly ITestOutputHelper _out; public RuseTests(ITestOutputHelper o) => _out = o;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, FleetSystem fleets) War()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "academy_crucible"), 1); w.Turn = 5;
        var fleets = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses) { HandBattles = true, Landings = Content.Landings, RuseTexts = Content.Ruses }; fleets.DeclareWar(w, "vega", "corwin");
        foreach (var x in new[] { "vega", "corwin" }) { var f = w.Fleets["fleet_" + x]; f.Strength = 9; f.Ships.Clear(); f.Ships["frigate"] = 9; f.Readiness = 90; f.DestinationId = ""; f.Route.Clear(); w.House(x)!.Treasury.Credits = 100; w.House(x)!.Treasury.Manpower = 50; }
        w.PoolsFor(w.ProtagonistId).Agents = 3; return (w, fleets);
    }
    private static CommandContext Ctx(World w) => new(w, TestContent.Rng());
    /// <summary>One in place, that will go as it is told to.</summary>
    private static Ruse Ready(World w, string kind, string target, bool works, string blame = "", string lead = "") { var r = Ruses.Lay(w, "vega", kind, "corwin", target, blame, lead); r.Ready = w.Turn; r.Works = works ? 400 : -400; for (int k = 0; Ruses.RollWorks(w, r) != works && k < 60; k++) r.Id += "'"; Assert.Equal(works, Ruses.RollWorks(w, r)); return r; }
    private static JoinedBattle Joined(World w, FleetSystem fleets) { var s = w.HoldingsOf("corwin").First().SystemId; w.Fleets["fleet_vega"].SystemId = w.Fleets["fleet_corwin"].SystemId = s; var b = fleets.Engage(w, s, "vega", "corwin", 77); b.HandOf = "vega"; w.Joined.Add(b); return b; }

    [Fact]
    public void ItIsLaidThisYear_AndReadyTheNext_UnlessItIsFound()
    {
        int ready = 0, found = 0;
        for (int t = 5; t < 45; t++)
        {
            var (w, fleets) = War(); w.Turn = t; string lead = Ruses.Leads(w, "vega").FirstOrDefault()?.Id ?? ""; var lay = new LayRuseCommand(w.ProtagonistId, Ruses.Signals, "corwin", "", "", lead); Assert.Null(lay.Refusal(Ctx(w))); lay.Execute(Ctx(w));
            Assert.Equal(100 - Ruses.Cost(Ruses.Signals), w.House("vega")!.Treasury.Credits); var r = Assert.Single(w.Ruses); Assert.NotNull(fleets.RuseRefusal(w, r)); Assert.NotNull(new LayRuseCommand(w.ProtagonistId, Ruses.Signals, "corwin", "", "", "").Refusal(Ctx(w)));
            w.Turn++; Ruses.Tick(w); if (r.Ready > 0) { ready++; Assert.True(w.HasFlag(Ruses.ReadyFlag)); } else { found++; Assert.Equal(Ruses.Found, r.End); Assert.True(w.HasFlag(Ruses.EndFlag)); }
            Assert.Equal(r.Id, w.RuseTold); w.Turn++; Ruses.Tick(w); if (r.Over == 0) Assert.False(w.HasFlag(Ruses.ReadyFlag));
        }
        _out.WriteLine($"ready {ready}, found {found}"); Assert.InRange(ready, 24, 39); Assert.InRange(found, 1, 16);
    }

    [Fact]
    public void AGateIsNotOpened_ForATownThatFallsAnyway()
    {
        var (w, fleets) = War(); var h = w.HoldingsOf("corwin").First(x => x.IsPlanet); var r = Ready(w, Ruses.Gate, h.Id, true);
        w.Sieges[h.Id] = new Siege { HoldingId = h.Id, BesiegerId = "vega", Turns = 6, Required = 6 }; Assert.Contains("falls to the blockade", fleets.RuseRefusal(w, r));
    }

    [Fact]
    public void OneOfOurs_IsHeldWhileTheWarLasts_OrUntilPrisonersAreExchanged()
    {
        var (w, fleets) = War(); var c = new Character { Id = "taken_one", Name = "Vibia Test", HouseId = "vega", Age = 30, Sex = "female", Health = 90 }; w.Characters[c.Id] = c; w.House("vega")!.Members.Add(c.Id); Assert.Contains(c, Ruses.Leads(w, "vega")); FleetSystem.Hold(w, c, "corwin"); int from = w.Turn; Assert.DoesNotContain(c, Ruses.Leads(w, "vega"));
        fleets.Tick(w); Assert.True(FleetSystem.Captive(c)); w.Turn = from + FleetSystem.HeldYears; fleets.Tick(w); Assert.False(FleetSystem.Captive(c)); Assert.Contains(w.News, n => n.Text.Contains(c.Name + " is home"));
        FleetSystem.Hold(w, c, "corwin"); fleets.MakePeace(w, "vega", "corwin"); fleets.Tick(w); Assert.False(FleetSystem.Captive(c)); Assert.DoesNotContain(c.Flags, f => f.StartsWith(FleetSystem.HeldByChar));
    }

    [Fact]
    public void ThePeace_TakesItUpAgain()
    {
        var (w, fleets) = War(); var r = Ruses.Lay(w, "vega", Ruses.Colours, "corwin", "", Ruses.Blamed(w, "corwin")[0].Id, ""); fleets.MakePeace(w, "vega", "corwin"); w.Turn++; Ruses.Tick(w); Assert.Equal(Ruses.Dropped, r.End); Assert.Equal("", w.RuseTold);
    }

    [Fact]
    public void WithTheirSignalBook_YouKnowEveryCard()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var (w, fleets) = War(); var b = Joined(w, fleets); b.Seed = (ulong)seed * 7919; var r = Ready(w, Ruses.Signals, "", true); Assert.Null(fleets.RuseRefusal(w, r)); fleets.Spring(w, r);
            while (w.Joined.Contains(b)) { var read = fleets.ReadOf(w, b, "vega"); Assert.Equal(10, read.InTen); bool att = b.Attacker.HouseId == "vega"; var round = fleets.PlayRound(w, b, "vega", BattleTactics.Press); if (round == null) break; Assert.Equal(read.Tactic, att ? round.DefenderTactic : round.AttackerTactic); }
        }
    }

    [Fact]
    public void AFeignedRetreat_BringsThemOn_ForOneRound()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var (w, fleets) = War(); var b = Joined(w, fleets); b.Seed = (ulong)seed * 104729; fleets.Spring(w, Ready(w, Ruses.Feint, "", true)); Assert.Equal(BattleTactics.Press, fleets.ReadOf(w, b, "vega").Tactic); bool att = b.Attacker.HouseId == "vega";
            var round = fleets.PlayRound(w, b, "vega", BattleTactics.Line)!; Assert.Equal(BattleTactics.Press, att ? round.DefenderTactic : round.AttackerTactic); if (w.Joined.Contains(b)) Assert.NotEqual(b.Rounds.Count + 1, b.Other("vega").Lured);
        }
    }

    [Fact]
    public void AGate_HelpsTheStorm_OrTheLandingThatWaits()
    {
        var (w, fleets) = War(); var h = w.Holding("corwin_forge")!; w.Fleets["fleet_vega"].SystemId = h.SystemId; w.Fleets["fleet_corwin"].SystemId = w.HoldingsOf("corwin").Select(x => x.SystemId).FirstOrDefault(s => s != h.SystemId) ?? w.HoldingsOf("vega").First().SystemId;
        var r = Ready(w, Ruses.Gate, h.Id, true); Assert.NotNull(fleets.RuseRefusal(w, r)); w.Sieges[h.Id] = new Siege { HoldingId = h.Id, BesiegerId = "vega", Turns = 2, Required = 6 }; Assert.Null(fleets.RuseRefusal(w, r));
        int was = FleetSystem.StormOdds(w, h, "vega", 4).chance; fleets.Spring(w, r); Assert.Equal(Math.Min(FleetSystem.StormMax, was + Ruses.GateChance), FleetSystem.StormOdds(w, h, "vega", 4).chance);
        w.Sieges[h.Id].Gate = false; w.Sieges[h.Id].Way = FleetSystem.Storm; fleets.ResolveConquests(w); var l = Assert.Single(w.Landings); int before = FleetSystem.LandingChance(w, l); fleets.Spring(w, Ready(w, Ruses.Gate, h.Id, true)); Assert.True(FleetSystem.LandingChance(w, l) > before); Assert.Contains("gate", l.Edges);
    }

    [Fact]
    public void AFire_AndForgedOrders_AndLamps_MoveTheirFleet()
    {
        var (w, fleets) = War(); var f = w.Fleets["fleet_corwin"]; f.SystemId = w.HoldingsOf("vega").First(x => x.IsPlanet).SystemId; var home = w.HoldingsOf("vega").First(x => x.SystemId == f.SystemId && x.IsPlanet);
        fleets.Spring(w, Ready(w, Ruses.Yard, f.Id, true)); Assert.InRange(f.Strength, 6, 8); Assert.Equal(f.Strength, f.Ships.Values.Sum()); Assert.Equal(90 - Ruses.YardReady, f.Readiness);
        w.Sieges[home.Id] = new Siege { HoldingId = home.Id, BesiegerId = "corwin", Turns = 1, Required = 4 }; var r = Ready(w, Ruses.Orders, f.Id, true); Assert.Null(fleets.RuseRefusal(w, r)); fleets.Spring(w, r); Assert.True(f.Moving); Assert.Empty(w.Sieges); Assert.Contains(r.Told, t => t.Contains("is lifted"));
        var (w2, f2) = War(); var g = w2.Fleets["fleet_corwin"]; g.SystemId = w2.HoldingsOf("vega").First(x => x.IsPlanet).SystemId; f2.Spring(w2, Ready(w2, Ruses.Lanterns, "", true)); Assert.True(g.Moving);
        var (w3, f3) = War(); var still = w3.Fleets["fleet_corwin"]; still.SystemId = w3.HoldingsOf("vega").First(x => x.IsPlanet).SystemId; f3.Spring(w3, Ready(w3, Ruses.Lanterns, "", false)); Assert.False(still.Moving);
    }

    [Fact]
    public void SomebodyElsesFlag_TurnsThemOnTheWrongHouse()
    {
        var (w, fleets) = War(); var blame = Ruses.Blamed(w, "corwin")[0]; int was = Opinion.OfHouse(w, w.House("corwin"), blame), held = w.House("vega")!.Treasury.Credits; fleets.Spring(w, Ready(w, Ruses.Colours, "", true, blame.Id));
        Assert.True(Opinion.OfHouse(w, w.House("corwin"), blame) < was || w.AtWar("corwin", blame.Id)); Assert.Equal(held - Ruses.Cost(Ruses.Colours) + 12, w.House("vega")!.Treasury.Credits);
    }

    [Fact]
    public void AWhiteLampBroken_TakesTheirCommander_AndIsNeverForgiven()
    {
        var (w, fleets) = War(); var f = w.Fleets["fleet_corwin"]; var c = w.LivingCharacters().First(x => x.HouseId == "corwin" && x.Id != w.House("corwin")!.HeadId && x.Age >= 18); f.AdmiralId = c.Id; int leg = w.House("vega")!.Legitimacy; fleets.Spring(w, Ready(w, Ruses.Lamp, f.Id, true));
        Assert.True(FleetSystem.Captive(c)); Assert.Equal("", f.AdmiralId); Assert.Equal(leg - Ruses.LampLegitimacy, w.House("vega")!.Legitimacy); c.Flags.Remove(FleetSystem.PrisonerChar); f.AdmiralId = c.Id; Assert.Contains("lamp", Ruses.LayRefusal(w, "vega", Ruses.Lamp, "corwin", f.Id, "", ""));
    }

    [Fact]
    public void EveryRuse_IsWritten_AndEveryWordIsFilledIn()
    {
        Assert.Equal(Ruses.Kinds.OrderBy(k => k), Content.Ruses.Defs.Select(d => d.Id).OrderBy(k => k)); var (w, fleets) = War(); var f = w.Fleets["fleet_corwin"]; f.AdmiralId = w.LivingCharacters().First(x => x.HouseId == "corwin" && x.Id != w.House("corwin")!.HeadId && x.Age >= 18).Id;
        foreach (var d in Content.Ruses.Defs)
        {
            Assert.True(Praetoria.Core.Presentation.SceneArt.Scenes.Contains(d.Scene), d.Scene); foreach (var lead in new[] { "", w.LivingCharacters().First(c => c.HouseId == "vega").Id })
                foreach (var t in new[] { d.Works, d.Fails, d.Traced }) { var said = RuseProse.Fill(w, new Ruse { Id = "x", Kind = d.Id, FoeId = "corwin", BlameId = "vega", TargetId = d.Id is Ruses.Yard or Ruses.Orders or Ruses.Lamp ? f.Id : "", LeadId = lead }, t); Assert.DoesNotContain("{", said); }
            foreach (var t in new[] { d.Works, d.Fails }) Assert.InRange(t.Split(' ', '\n').Length, 50, 130);
        }
        foreach (var e in Content.Events.Where(e => e.Id.StartsWith("ruse_ready_"))) Assert.Contains(e.Id["ruse_ready_".Length..], Ruses.Kinds); Assert.Equal(Ruses.Kinds.Length, Content.Events.Count(e => e.Id.StartsWith("ruse_ready_")));
    }
}
