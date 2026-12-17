using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The persona loop, round 3, the interface's own bugs (war, paradox and politics reports): each fix has a test here that fails
/// without it. The report and item each answers is in its name.</summary>
public class R3InterfaceTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, Character me, House mine, CommandContext ctx) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!;
        return (w, tc, me, w.House(me.HouseId)!, new CommandContext(w, WorldBuilder.RngFor(w)));
    }

    // ---------------- war 20: the shipyard's count, and the aim's door ----------------

    [Fact]
    public void War20_TheYardCountsTheClassesItBuilds_NotOnlyThoseTheTreasuryMeetsToday()
    {
        var (w, _, _, mine, ctx) = Start("the_risen_officer");
        var yards = Shipyard.Of(w, Content, ctx).Yards; Assert.NotEmpty(yards);
        Assert.Contains(yards, y => y.Builds > 0);
        foreach (var y in yards) Assert.Equal(y.Berths.Count(b => b.Unmet.Length == 0), y.Builds);
        mine.Treasury.Credits = 0;   // an empty treasury lays nothing down, and the yard still builds what it builds
        var poor = Shipyard.Of(w, Content, ctx).Yards;
        Assert.All(poor, y => Assert.Equal(0, y.LaysNow));
        Assert.Equal(yards.Sum(y => y.Builds), poor.Sum(y => y.Builds));
    }

    [Fact]
    public void War20_TheAimPointsAtTheServiceTab_OnlyWhileTheTabStands()
    {
        var (w, _, me, mine, _) = Start("the_risen_officer");
        foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == me.Id)) f.AdmiralId = "";
        w.Service.RemoveAll(s => s.CommanderId == me.Id);
        bool shown = FleetCard.ServiceShown(w, Content, mine, me); var step = Goals.CommandStep(w, Content, me);
        Assert.False(step.Done);
        Assert.Equal(shown, step.Stands.Contains("Military, Service"));
        if (!shown) Assert.NotEqual("military:service", step.Target);
        if (!FleetCard.Commandable(w, mine.Id).Any()) { Assert.Contains("shipyard", step.Stands); Assert.Equal(shown ? "military:service" : "shipyard", step.Target); }
        else Assert.Equal("military:admiral", step.Target);
    }

    // ---------------- war 27: the merge list ----------------

    [Fact]
    public void War27_TheMergeListOffersOnlyFleetsThatCouldBeFoldedIn()
    {
        var (w, _, _, mine, _) = Start();
        var sys = w.Fleets.Values.FirstOrDefault(f => f.OwnerId == mine.Id)?.SystemId ?? w.HoldingsOf(mine.Id).First(h => h.IsPlanet).SystemId;
        Fleet Put(string id, Action<Fleet>? set = null) { var f = new Fleet { Id = id, Name = id, OwnerId = mine.Id, SystemId = sys, Strength = 2, Supply = 100, Readiness = 100, Loyalty = 80 }; set?.Invoke(f); w.Fleets[id] = f; return f; }
        var main = Put("r3_main"); Put("r3_plain"); Put("r3_levy", f => f.LevyOf = "someone"); Put("r3_company", f => f.Company = "grey_wake");
        Put("r3_office", f => f.Office = true); Put("r3_elsewhere", f => f.SystemId = sys + "_far"); Put("r3_coming", f => { f.SystemId = sys + "_far"; f.DestinationId = sys; });
        var offered = FleetCard.MergeCandidates(w, main).Select(f => f.Id).ToHashSet();
        Assert.Contains("r3_plain", offered); Assert.Contains("r3_coming", offered);   // one still under way is offered, with its reason
        Assert.DoesNotContain("r3_levy", offered); Assert.DoesNotContain("r3_company", offered); Assert.DoesNotContain("r3_office", offered); Assert.DoesNotContain("r3_elsewhere", offered);
        Assert.Empty(FleetCard.MergeCandidates(w, w.Fleets["r3_levy"]));
        Assert.Empty(FleetCard.MergeCandidates(w, w.Fleets["r3_company"]));
    }

    // ---------------- war 16 and paradox 31: a campaign on a world taken ----------------

    [Fact]
    public void War16_ACampaignEndsWhenItsObjectIsTaken_AndNamesItNoLonger()
    {
        var (w, _, _, mine, _) = Start();
        var enemy = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && w.HoldingsOf(h.Id).Any(x => x.IsPlanet)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var world = w.HoldingsOf(enemy.Id).Where(x => x.IsPlanet).OrderBy(x => x.Id, StringComparer.Ordinal).First();
        w.Wars.Add(new War { HouseA = mine.Id, HouseB = enemy.Id, Since = w.Turn });
        w.WorldFlags.Add(FleetSystem.CampaignPrefix(mine.Id) + world.SystemId); w.WorldCounters[FleetSystem.CampaignUntilKey(mine.Id)] = w.Turn + 6;
        Assert.Equal(world.SystemId, FleetSystem.CampaignTarget(w, mine.Id));
        world.OwnerId = mine.Id;   // stormed and carried
        Assert.Null(FleetSystem.CampaignTarget(w, mine.Id));   // "The object: Castrum, 6 years more" no longer
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); fs.Tick(w);
        Assert.DoesNotContain(w.WorldFlags, f => f.StartsWith(FleetSystem.CampaignPrefix(mine.Id), StringComparison.Ordinal));
        Assert.False(w.WorldCounters.ContainsKey(FleetSystem.CampaignUntilKey(mine.Id)));
        Assert.Contains(w.News, n => n.Text.Contains("is yours, and the campaign on it is done"));
    }

    // ---------------- war 22: two counts of victories in one panel ----------------

    [Fact]
    public void War22_TheVictoriesTowardATriumph_SayHowTheyStandToTheBattlesWonInCommand()
    {
        var (w, _, me, _, _) = Start();
        w.WorldCounters[CaesarSystem.LaurelKey(me.Id)] = 4; w.WorldCounters[CaesarSystem.VictoryKey(me.Id)] = 4;
        Assert.DoesNotContain("in all", CaesarSystem.LaurelsSay(w, me));   // one count, said once
        w.WorldCounters[CaesarSystem.VictoryKey(me.Id)] = 6;
        string says = CaesarSystem.LaurelsSay(w, me);
        Assert.Contains("6 won in command in all, 2 of them before", says);
        Assert.Contains(CaesarSystem.SwayParts(w, me), x => x.what.StartsWith("6 battles won in command", StringComparison.Ordinal));   // the sway's line and the figure's agree
        w.WorldCounters[CaesarSystem.TriumphKey(me.Id)] = 1;
        Assert.Contains("before the last triumph", CaesarSystem.LaurelsSay(w, me));
    }

    // ---------------- politics 4 and 5: the whip table ----------------

    [Fact]
    public void Politics4_ALeansReasonIsSaidOnce()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (w, tc, _, mine, _) = Start("the_old_lion", seed); w.Turn = 4;
            var other = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
            var m = tc.Senate.Add(w, mine.Id, "levy", "");
            var m2 = tc.Senate.Add(w, other.Id, "censure", mine.Id);
            foreach (var mo in new[] { m, m2 })
                foreach (var h in w.Houses.Values.Where(h => !World.Outsider(h.Id)))
                {
                    var why = tc.Senate.Why(w, mo, h.Id);
                    Assert.Equal(why.Count, why.Select(x => x.why).Distinct(StringComparer.Ordinal).Count());
                }
        }
    }

    [Fact]
    public void Politics5_AWhipSaysItChangesNothing_OnlyWhenItsFigureIsNought()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (w, tc, _, mine, _) = Start("the_old_lion", seed); w.Turn = 4;
            var other = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
            var m = tc.Senate.Add(w, other.Id, "censure", mine.Id);
            foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id)))
                foreach (int side in new[] { 1, -1 })
                {
                    int swing = tc.Senate.WhipSwing(w, m, h.Id, side); string says = tc.Senate.WhipSays(w, m, h.Id, side);
                    if (says.Length == 0) continue;
                    Assert.Equal(swing <= 0, says.StartsWith("A whip would change nothing", StringComparison.Ordinal));
                    if (swing > 0) Assert.Contains($"moves the count {swing}", says);
                }
        }
    }

    // ---------------- politics 14: a suffect count ----------------

    [Fact]
    public void Politics14_ASuffectCountForOneChair_ChoosesOne()
    {
        var (w, _, _, mine, _) = Start(); w.Turn = 7; Assert.NotEqual(0, ElectionSystem.CountIn(w));
        var chairs = ElectionSystem.ConsulOffices(Content.Offices).ToList(); Assert.True(chairs.Count >= 2);
        var empty = chairs[0]; w.Offices.RemoveAll(o => o.OfficeId == empty.Id); w.WorldFlags.Add(OfficeSystem.SuffectPrefix + empty.Id);
        var houses = w.Houses.Values.Where(h => !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).Take(3).ToList();
        var el = new ElectionCard(1, ElectionSystem.Every, houses.Select((h, i) => ("", "#888", h.Id, h.Name, h.AccentColor, 30 - i)).ToList(), false, null, false, false);
        string says = Consulship.Chances(w, Content.Offices, el);
        Assert.Contains("suffect: one is chosen, to the empty chair of " + empty.Name, says);
        Assert.DoesNotContain("2 are chosen", says);
        w.WorldFlags.Remove(OfficeSystem.SuffectPrefix + empty.Id);   // no chair owed: the regular count, two chosen
        Assert.Contains("two are chosen, the most votes first", Consulship.Chances(w, Content.Offices, el));
    }

    // ---------------- politics 16: two commissions for one house ----------------

    [Fact]
    public void Politics16_ACommissionToAnotherOfficeForTheSameHouse_IsAnotherMotion()
    {
        var (w, tc, me, mine, ctx) = Start(); w.Turn = 4; w.PoolsFor(me.Id).Influence = 40;
        var offices = Content.Offices.Defs.Where(o => !o.Elected).OrderBy(o => o.Id, StringComparer.Ordinal).ToList(); Assert.True(offices.Count >= 2);
        var other = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var m = tc.Senate.Add(w, other.Id, "commission", mine.Id, offices[0].Id);
        string? again = new ProposeMotionCommand(me.Id, "commission", mine.Id, tc.Senate, offices[1].Id).Refusal(ctx);
        Assert.NotEqual("already before the Senate", again);
        Assert.Equal("a commission to that office is before the Senate already: vote on it", new ProposeMotionCommand(me.Id, "commission", mine.Id, tc.Senate, offices[0].Id).Refusal(ctx));
    }

    // ---------------- politics 23: the roll call names a house passed out ----------------

    [Fact]
    public void Politics23_TheRollCallNamesAHouseGoneSinceTheCount_NeverByItsId()
    {
        var (w, _, _, mine, _) = Start();
        var m = new Motion { Id = "r3_roll", Kind = "levy", ProposerHouseId = mine.Id, Resolved = true, ResolvedTurn = w.Turn };
        m.Seats[mine.Id] = 9; m.Seats["kessler"] = 5; m.Votes["kessler"] = 1;
        var roll = CourtProjection.RollOf(w, m, mine.Id);
        Assert.Equal("House Kessler", roll.Single(r => r.HouseId == "kessler").HouseName);
    }

    // ---------------- paradox 30: one ambition, one name ----------------

    [Fact]
    public void Paradox30_UnderAThrone_EveryWindowNamesTheAmbitionAlike()
    {
        var (w, tc, me, _, _) = Start("the_imperial_court"); Assert.True(w.IsImperium);
        me.Ambition = "master_the_senate";
        Assert.Equal("Rise at Court", AmbitionSystem.NameOf(w, Content, me.Ambition));
        Assert.Equal("Rise at Court", CourtProjection.Build(tc, Content).Character.AmbitionName);   // the Office
        Assert.Equal("Rise at Court", ProfileProjection.Build(w, Content, me.Id)!.Ambition);          // a person's card
    }

    // ---------------- paradox 40: reports that name their subject ----------------

    [Fact]
    public void Paradox40_TheCededWorld_AndOneOfYourWorlds_AreNamed()
    {
        Assert.Equal("Castrum, a world of House Voss, and it stays in the hands of the Ardent Concord", Said.CededSays(new[] { ("Castrum", "House Voss") }, "the Ardent Concord"));
        Assert.Equal("Castrum and Vell, worlds of the Reach, and they stay in the hands of the Ardent Concord", Said.CededSays(new[] { ("Castrum", "House Voss"), ("Vell", "House Pallas") }, "the Ardent Concord"));
        Assert.Contains("{fact:ceded_world|", Content.Text("ceded_at_the_peace")!.Body);
        var (w, _, _, mine, _) = Start();
        var worlds = w.HoldingsOf(mine.Id).Where(h => h.IsPlanet).Select(h => h.Name).ToList(); Assert.NotEmpty(worlds);
        foreach (var id in new[] { "under_the_terraces", "the_engine_in_the_wall" })
        {
            var ctx = new EvalContext(w, Binding.From(new Dictionary<string, string> { ["self"] = w.ProtagonistId }), WorldBuilder.RngFor(w), Content) { EventId = id };
            string body = TextRenderer.Substitute(Content.Text(id)!.Body, ctx);
            Assert.DoesNotContain("one of your worlds", body);
            Assert.Contains(worlds, x => body.Contains(x));
        }
        // "Your admiral" and "Crew every hull" only for a house with hulls to crew
        var sails = Content.Events.First(e => e.Id == "the_unfamiliar_sails");
        Assert.Contains(sails.Conditions, c => c is FleetStrengthCondition f && f.Role == "self" && f.Op == CompareOp.Gte && f.Value >= 1);
    }

    // ---------------- paradox 32: a part drawn once and never again ----------------

    [Fact]
    public void Paradox32_PartsThatShowTheTreasury_RedrawWhenTheGameChanges()
    {
        string dir = Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components");
        foreach (var name in new[] { "Spends", "LedgerOverTime", "ShipyardBox", "SiegeWays", "VentureBuy", "WouldBorrow", "FleetMove", "FuelPlanner", "FreeCompaniesPanel",
                     "ConsulPanel", "PlanetsScreen", "FillPostsBox", "FinderBox", "BattleWindow", "ThroneWarPanel", "ChairPeaceBox", "ExchangeOverTime", "SchemesPanel" })
        {
            string src = File.ReadAllText(Path.Combine(dir, name + ".razor"));
            Assert.True(src.Contains("G.Changed += Redraw") && src.Contains("G.Changed -= Redraw"), name + " does not redraw when the game changes");
        }
    }
}
