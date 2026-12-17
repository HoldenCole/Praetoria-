using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Events;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

public class GreatCrisisTests
{
    private static (ContentDatabase content, World world) Fresh(string scenario = "academy_crucible", ulong seed = 1)
    {
        var root = ContentLocator.FindContentDir();
        var content = ContentLoader.LoadFromDirectory(root);
        return (content, WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, scenario, includeBaseline: false), seed));
    }

    [Fact]
    public void TheArchetype_Loads_WithOrderedStages()
    {
        var (content, _) = Fresh();
        Assert.NotNull(content.GreatCrisis);
        Assert.Equal("war_of_the_reach", content.GreatCrisis!.Id);
        Assert.Equal(5, content.GreatCrisis.Stages.Count);
        Assert.Equal("blocs", content.GreatCrisis.Stages[1].Behavior);
        Assert.Equal(2.0, content.GreatCrisis.IntensityOf("dominant"));
        Assert.Equal(0, content.GreatCrisis.IntensityOf("off"));
    }

    [Fact]
    public void TheClock_WaitsForTheStartTurn_AndIntensityOffFreezesIt()
    {
        var (content, w) = Fresh();
        var sys = new GreatCrisisSystem(content.GreatCrisis, new FleetSystem(content.Fleets));
        w.WorldCounters["coalition_pressure"] = 8;                                   // something is wrong, and it still waits for the start turn
        w.Turn = 5; sys.Tick(w, TestContent.Rng());
        Assert.Equal(0, w.Counter(GreatCrisisSystem.ClockCounter));
        w.Turn = 10; sys.Tick(w, TestContent.Rng());
        Assert.True(w.Counter(GreatCrisisSystem.ClockCounter) >= 8);
        for (int i = 0; i < 6; i++) { w.Turn++; sys.Tick(w, TestContent.Rng()); }
        Assert.True(w.HasFlag(GreatCrisisSystem.StageFlag("rumblings")));
        var (_, w2) = Fresh(); w2.CrisisIntensity = "off"; w2.Turn = 30;
        sys.Tick(w2, TestContent.Rng());
        Assert.Equal(0, w2.Counter(GreatCrisisSystem.ClockCounter));
    }

    [Fact]
    public void Nothing_wrong_and_the_great_war_does_not_come_and_what_was_coming_recedes()
    {
        var (content, w) = Fresh(); var sys = new GreatCrisisSystem(content.GreatCrisis, new FleetSystem(content.Fleets));
        foreach (var x in w.Wars.ToList()) w.Wars.Remove(x); foreach (var f in w.Fleets.Values) f.Strength = 1;   // nobody overshadows anybody
        Assert.Empty(GreatCrisisSystem.Pressure(w));
        for (w.Turn = 10; w.Turn < 70; w.Turn++) sys.Tick(w, TestContent.Rng());
        Assert.Equal(0, w.Counter(GreatCrisisSystem.ClockCounter)); Assert.False(w.HasFlag(GreatCrisisSystem.StageFlag("rumblings"))); Assert.Equal(0, sys.Nearness(w));
        // trouble builds until the houses sort themselves into two camps...
        w.WorldCounters["coalition_pressure"] = 20; w.Turn = 70;
        while (!w.HasFlag(GreatCrisisSystem.StageFlag("alliances")) && w.Turn < 200) { w.Turn++; sys.Tick(w, TestContent.Rng()); }
        Assert.True(w.HasFlag(GreatCrisisSystem.StageFlag("alliances"))); Assert.Contains(w.Houses.Values, h => h.Bloc.Length > 0); Assert.False(GreatCrisisSystem.AtWar(w));
        Assert.Contains(GreatCrisisSystem.Pressure(w), x => x.what.Contains("drawing together")); Assert.InRange(sys.Nearness(w), 40, 99);
        // ...and then whatever was wrong is put right, and they stand down
        w.WorldCounters["coalition_pressure"] = 0; int was = w.Counter(GreatCrisisSystem.ClockCounter);
        for (int i = 0; i < 20; i++) { w.Turn++; sys.Tick(w, TestContent.Rng()); }
        Assert.True(w.Counter(GreatCrisisSystem.ClockCounter) < was); Assert.False(w.HasFlag(GreatCrisisSystem.StageFlag("alliances")));
        Assert.DoesNotContain(w.Houses.Values, h => h.Bloc.Length > 0); Assert.False(w.HasFlag(GreatCrisisSystem.StageFlag("war")));
    }

    [Fact]
    public void Turmoil_HurriesTheClock()
    {
        var (content, w) = Fresh();
        var fleets = new FleetSystem(content.Fleets);
        var sys = new GreatCrisisSystem(content.GreatCrisis, fleets);
        w.Turn = 10; sys.Tick(w, TestContent.Rng()); int calm = w.Counter(GreatCrisisSystem.ClockCounter);
        var (_, w2) = Fresh(); w2.Turn = 10; fleets.DeclareWar(w2, "corwin", "drake"); w2.WorldCounters["coalition_pressure"] = 4;
        sys.Tick(w2, TestContent.Rng());
        Assert.True(w2.Counter(GreatCrisisSystem.ClockCounter) > calm);
    }

    [Fact]
    public void Blocs_SortByDispositionTowardTheHegemon_AndBlocWarFollows()
    {
        var (content, w) = Fresh();                                   // Corwin: 2 hulls → hegemon
        var fleets = new FleetSystem(content.Fleets);
        var sys = new GreatCrisisSystem(content.GreatCrisis, fleets);
        w.Relationship("drake_sela", "corwin_lucan").Disposition = 30;   // Drake likes Lucan → hegemon bloc
        sys.FormBlocs(w);
        Assert.Equal(GreatCrisisSystem.HegemonBloc, w.House("corwin")!.Bloc);
        Assert.Equal(GreatCrisisSystem.HegemonBloc, w.House("drake")!.Bloc);
        Assert.Equal(GreatCrisisSystem.AllianceBloc, w.House("vega")!.Bloc);    // Marcus −5 toward Lucan
        Assert.Equal(GreatCrisisSystem.AllianceBloc, w.House("sato")!.Bloc);
        sys.BlocWar(w);
        Assert.True(w.AtWar("corwin", "vega")); Assert.True(w.AtWar("drake", "sato")); Assert.False(w.AtWar("corwin", "drake"));
    }

    [Fact]
    public void The_great_war_is_said_as_one_war_that_no_house_declared()
    {
        // the persona round 5, the war gamer: "The War of the Reach (year 20) arrived as 22 lines of 'You declared war on House X' that I never declared"
        var (content, w) = Fresh();
        var sys = new GreatCrisisSystem(content.GreatCrisis, new FleetSystem(content.Fleets));
        string mine = w.Protagonist!.HouseId; w.Turn = 5;
        sys.FormBlocs(w); sys.BlocWar(w);
        var great = w.Wars.Where(x => x.Involves(mine)).ToList();
        Assert.NotEmpty(great); Assert.All(great, x => Assert.True(x.Great));
        Assert.Equal(0, w.Counter(FleetSystem.WarsBegunCounter));
        Assert.DoesNotContain(w.History, h => h.Text.Contains(" declared war on "));
        w.Turn++;                                                   // the brief of the year that has ended
        var lines = YearInBrief.For(w, content);
        Assert.DoesNotContain(lines, l => l.Text.StartsWith("You declared war on") || l.Text.Contains("declared war on your house"));
        var one = Assert.Single(lines, l => l.Text.StartsWith("The War of the Reach is one war, and no house declared it: "));
        Assert.EndsWith(great.Count == 1 ? " stands on the other side of it." : " stand on the other side of it.", one.Text);
        var page = ChronicleBook.Year(w, content, w.Turn - 1);
        Assert.Contains($"went to war in the War of the Reach, against {Counted.Of(great.Select(x => x.Other(mine)).Distinct().Count(), "house")}", page.Text);
        Assert.DoesNotContain("declared war on", page.Text);
    }

    [Fact]
    public void Resolution_EndsTheWars_AndTheRepublicStands()
    {
        var (content, w) = Fresh();
        var fleets = new FleetSystem(content.Fleets);
        var sys = new GreatCrisisSystem(content.GreatCrisis, fleets);
        sys.FormBlocs(w); sys.BlocWar(w);
        w.Fleets["fleet_corwin"].Strength = 40;                       // the hegemon bloc wins on hulls, decisively
        w.Fleets["fleet_corwin"].SystemId = "aurelia_prime";          // and holds the capital's orbit: a throne is taken where it stands
        sys.Resolve(w);
        Assert.Empty(w.Wars);
        Assert.True(w.HasFlag(GreatCrisisSystem.ResolvedFlag));
        // the owner's rule (docs/PROCESS.md): the Republic stands unless the player ends it. The war is won; no throne is handed out.
        Assert.NotEqual("imperium", w.Era);
        Assert.NotEqual("emperor", w.House("corwin")!.Title);
        Assert.True(w.HasFlag("great_crisis:victor")); Assert.True(Praetoria.Core.Progression.Title.RankOf(w.House("corwin")!.Title) >= 4);
        Assert.Equal(w.Turn, w.Counter(CaesarSystem.GreatWarEndedKey));    // and the Republic is shaken by it for years
        Assert.Contains(CaesarSystem.Troubles(w), t => t.Contains("War of the Reach"));
        Assert.True(w.HasFlag("great_crisis:player_lost"));
        Assert.All(w.Houses.Values, h => Assert.Equal("", h.Bloc));
    }

    [Fact]
    public void Resolution_WithoutTheCapital_OrADecisiveField_EndsInExhaustion()
    {
        var (content, w) = Fresh();
        var fleets = new FleetSystem(content.Fleets);
        var sys = new GreatCrisisSystem(content.GreatCrisis, fleets);
        sys.FormBlocs(w); sys.BlocWar(w);
        w.Fleets["fleet_corwin"].Strength = 40;                       // decisive, but the fleet sits at home, far from Aurelia Prime
        sys.Resolve(w);
        Assert.Empty(w.Wars);
        Assert.NotEqual("imperium", w.Era);
        Assert.NotEqual("emperor", w.House("corwin")!.Title);
        Assert.True(w.HasFlag("great_crisis:stalemate"));
        Assert.True(Praetoria.Core.Progression.Title.RankOf(w.House("corwin")!.Title) >= 4);     // the field still earns a duke's rank
        Assert.Contains(w.History, h => h.Text.Contains("ended in exhaustion"));
    }

    [Fact]
    public void TheWholeArc_RunsThroughTheTurnLoop_AndResolves()
    {
        var (content, w) = Fresh("the_imperial_court");
        w.CrisisIntensity = "dominant";
        var tc = new TurnController(w, content);
        for (int t = 0; t < 60 && !w.HasFlag(GreatCrisisSystem.ResolvedFlag); t++)
        {
            foreach (var i in tc.BeginTurn()) { var c = tc.Offer(i).FirstOrDefault(x => x.Available); if (c != null) tc.Resolve(i, c.Choice.Id); }
            tc.EndTurn();
        }
        Assert.True(w.HasFlag(GreatCrisisSystem.StageFlag("war")), "the war stage should have been reached");
        Assert.True(w.HasFlag(GreatCrisisSystem.ResolvedFlag), "a dominant-intensity crisis should resolve within 60 turns");
        Assert.Contains(w.History, h => h.Text.Contains("THE WAR OF THE REACH"));
    }

    [Fact]
    public void StageEvents_FireOnTheirFlags_AndTheBlocsScene_LetsThePlayerChooseASide()
    {
        var (content, w) = Fresh();
        var fleets = new FleetSystem(content.Fleets);
        var sys = new GreatCrisisSystem(content.GreatCrisis, fleets);
        sys.FormBlocs(w);
        w.WorldFlags.Add(GreatCrisisSystem.StageFlag("alliances"));
        var engine = new EventEngine(content, WorldBuilder.RngFor(w));
        var ev = engine.GatherEligible(w).First(e => e.def.Id == "the_blocs_form");
        Assert.Equal("corwin_lucan", ev.binding.Resolve("hegemon"));
        Assert.Equal(GreatCrisisSystem.AllianceBloc, w.House("vega")!.Bloc);
        engine.Resolve(new FiredEvent(ev.def, ev.binding), w, "stand_with_the_hegemon");
        Assert.Equal(GreatCrisisSystem.HegemonBloc, w.House("vega")!.Bloc);
    }
}
