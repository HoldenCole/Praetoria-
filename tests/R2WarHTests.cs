using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 2 of the persona loop, brief H (war: its records, sieges, peace, the war beyond the Reach and the civil war): one honest
/// ledger a war, storms and prizes counted in it, the siege's one clock, the storm rolled at the figure shown and never dropped, the pace of a
/// house war, the tally point by point, the war beyond fought, the chair's peace against the one promised, a campaign that ends with its war,
/// the terms table on the tally's scale, the civil war's words and the Senate's muster, the last world said only when it is, the levies'
/// strip, a war that comes to a rich and unguarded house, and a white peace refused by the stronger.</summary>
public class R2WarHTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Rings() { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; return (World)m.Invoke(null, new object[] { 0 })!; }
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls) { var f = new Fleet { Id = id, Name = "The " + id, OwnerId = owner, SystemId = sys, Strength = hulls, Readiness = 100, Supply = 100, Loyalty = 80 }; w.Fleets[id] = f; return f; }
    private static string Razor(string name) => File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "Components", name));

    /// <summary>House Vega's fleet over Corwin's forge world at Anvil, the siege laid (as R1BattlesDTests lays it).</summary>
    private static (World w, FleetSystem fleets, Holding h, Siege s) Besieging(int hulls = 6, int turns = 1, int required = 5)
    {
        var root = ContentLocator.FindContentDir();
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1); var fleets = new FleetSystem(Content.Fleets, Content.Holdings);
        fleets.DeclareWar(w, "vega", "corwin"); w.Fleets.Remove("fleet_corwin");
        var f = w.Fleets["fleet_vega"]; f.SystemId = "anvil"; f.Strength = hulls; f.Ships.Clear(); f.Readiness = 100; f.DestinationId = "";
        var h = w.Holding("corwin_forge")!; var s = new Siege { HoldingId = h.Id, BesiegerId = "vega", Turns = turns, Required = required }; w.Sieges[h.Id] = s;
        w.House("vega")!.Treasury.Manpower = 50; w.House("vega")!.Treasury.Credits = 100;
        return (w, fleets, h, s);
    }

    private static (World w, NationSystem ns, FleetSystem fs, Character me, House mine) NationsStart(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations); w.Turn = 3;
        foreach (var x in w.Nations) { x.Disposition = 50; if (x.Ruler != null) { x.Ruler.Nature = "mild"; x.Ruler.Age = 30; } }
        return (w, ns, fs, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }

    // ---------------- H-01: one honest ledger ----------------

    [Fact]
    public void H01_EveryTotal_ReadsTheOneLedger_AndTheWarsPageListsItsEventsWithTheScoreAfterEach()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 4; fs.DeclareWar(w, "vega", "corwin"); var war = w.Wars.Single();
        var rec = new BattleRecord { Turn = w.Turn, Place = "Midway", AttackerId = "vega", DefenderId = "corwin", WinnerId = "vega", AttackerHulls = 6, DefenderHulls = 5, AttackerLost = 1, DefenderLost = 4, AttackerPrizes = 1,
            AttackerNames = new() { "Dauntless" }, DefenderNames = new() { "Relentless", "Watchful", "Firefly", "Ember" } };
        WarLedger.Prizes(w, "vega", "corwin", 1);
        var e = WarLedger.Battle(w, war, "vega", 1, 4, rec, points: 2)!;
        Assert.Equal((2, 0), (e.ScoreA, e.ScoreB));                                   // the score after it, on the event
        WarLedger.Storm(w, w.Holding("corwin_world")!, "vega", carried: false, chance: 40, new List<string> { "Valiant", "Swift" }, lost: 2, manpower: 4);
        var t = WarLedger.Totals(w, "vega"); var page = WarLedger.Of(w, war, "vega");
        Assert.Equal(t, page);                                                          // one war: the house's totals and its page agree
        Assert.Equal(3, t.Lost); Assert.Equal(2, t.LostUnderWalls); Assert.Equal(3, t.Sank); Assert.Equal(1, t.Took); Assert.Equal((1, 1), (t.Battles, t.BattlesWon)); Assert.Equal((1, 0), (t.Storms, t.StormsCarried));
        Assert.Equal(WarLedger.Whole(war).AllLostA, t.Lost);
        // the year's account says the same count, its parts beside it
        string says = WarLedger.Say(w, war, WarLedger.Year(w, war), "vega");
        Assert.Contains("You lost 3 hulls (2 under the walls).", says); Assert.Contains("Of theirs you sank 3 and took 1 hull as a prize.", says);
        // the page: each event, by kind, in words, with the hulls by name and the prize apart
        var y = WarLedger.Year(w, war); Assert.Equal(new[] { "battle", "storm" }, y.Events.Select(x => x.Kind));
        Assert.Equal("Battle", WarLedger.KindSays(y.Events[0])); Assert.Equal("Storm", WarLedger.KindSays(y.Events[1]));
        string battle = WarLedger.EventSays(w, war, y.Events[0], "vega");
        Assert.Contains("Battle at Midway, you attacking", battle); Assert.Contains("3 sunk: the Relentless, the Watchful and the Firefly", battle); Assert.Contains("1 taken as a prize: the Ember", battle);
        Assert.Contains("2 hulls lost under the walls: the Valiant and the Swift", WarLedger.EventSays(w, war, y.Events[1], "vega"));
        // the Wars tab opens the page from the row
        string mil = Razor("MilitaryScreen.razor"); Assert.Contains("<WarPage War=\"paged\"", mil); Assert.Contains("data-war-open", mil);
        Assert.Contains("WarLedger.Of(w, war, a)", Razor("WarPage.razor"));
    }

    // ---------------- H-02: storm losses in the war's losses ----------------

    [Fact]
    public void H02_AStormThrownBack_IsInTheWarsLosses_AndTheVictoryCardSaysIt()
    {
        bool seen = false;
        for (int turn = 1; turn <= 40 && !seen; turn++)
        {
            var (w, fleets, h, s) = Besieging(); w.Turn = turn; var ctx = new CommandContext(w, TestContent.Rng());
            Assert.True(new CommandExecutor().TryExecute(new SiegeOrderCommand(w.ProtagonistId, h.Id, FleetSystem.Storm, fleets), ctx));
            int before = w.Fleets["fleet_vega"].Strength;
            fleets.ResolveConquests(w);
            if (w.Counter(FleetSystem.StormsFailedCounter) != 1) continue;
            int lost = before - w.Fleets["fleet_vega"].Strength; if (lost == 0) continue;
            seen = true;
            var war = w.Wars.Single(x => x.Between("vega", "corwin")); var whole = WarLedger.Whole(war);
            bool a = war.HouseA == "vega";
            Assert.Equal(lost, a ? whole.StormLostA : whole.StormLostB); Assert.Equal(1, a ? whole.StormsA : whole.StormsB);
            Assert.Equal(lost, WarLedger.Totals(w, "vega").Lost);
            var ev = whole.Events.Single(x => x.Kind == "storm"); Assert.False(ev.Carried); Assert.Equal(s.LastStormChance, ev.Chance);
            Assert.Equal(lost, a ? ev.LostA : ev.LostB); Assert.True((a ? ev.NamesA : ev.NamesB).Count <= lost);   // (a fleet with no ship list has no hull names)
            // the war ends: the card under the arch reads the same ledger
            fleets.MakePeace(w, "vega", "corwin", terms: false);
            Assert.Contains($"You lost {Counted.Hulls(lost)} ({lost} under the walls)", WarLedger.Over(w, war, "vega"));
            Assert.DoesNotContain("You lost no hull", WarLedger.Over(w, war, "vega"));
        }
        Assert.True(seen);
    }

    // ---------------- H-03: prizes apart from the sunk ----------------

    [Fact]
    public void H03_SunkAndTakenAddUpToTheLoss_AndThePrizeIsNamedApart()
    {
        var r = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a", AttackerLost = 0, DefenderLost = 4, AttackerPrizes = 1, Scattered = 1,
            DefenderNames = new() { "Relentless", "Watchful", "Firefly", "Ember" } };
        Assert.Equal(5, r.LostBy("d")); Assert.Equal(3, r.SunkBy("d")); Assert.Equal(1, r.TakenFrom("d")); Assert.Equal(1, r.ScatteredBy("d"));
        Assert.Equal(r.LostBy("d"), r.SunkBy("d") + r.TakenFrom("d") + r.ScatteredBy("d"));
        Assert.Equal(new[] { "Relentless", "Watchful", "Firefly" }, r.SunkNames("d")); Assert.Equal(new[] { "Ember" }, r.TakenNames("d"));
        Assert.Equal("5 hulls (3 sunk, 1 taken as a prize, 1 scattered)", r.LostSays("d"));
        Assert.Contains("data-prize-names", Razor("MilitaryScreen.razor"));
    }

    // ---------------- H-04: never "4 of 3" ----------------

    [Fact]
    public void H04_TheLaurels_AreNeverSaidAsMoreOfThanTheTriumphAsks()
    {
        // the words moved to Core's CaesarSystem.LaurelsSay (the persona loop, round 3, war 22), which the panel draws
        string panel = Razor("CaesarPanel.razor");
        Assert.Contains("CaesarSystem.LaurelsSay(w, general)", panel);
        Assert.DoesNotContain("<small>of @CaesarSystem.TriumphLaurels victories toward a triumph</small>", panel);
        var w = Rings(); var c = w.Characters.Values.OrderBy(x => x.Id, StringComparer.Ordinal).First();
        w.WorldCounters[CaesarSystem.LaurelKey(c.Id)] = CaesarSystem.TriumphLaurels + 1; w.WorldCounters[CaesarSystem.VictoryKey(c.Id)] = CaesarSystem.TriumphLaurels + 1;
        string says = CaesarSystem.LaurelsSay(w, c);
        Assert.Contains("needed for a triumph", says); Assert.DoesNotContain($"of {CaesarSystem.TriumphLaurels} victories", says);
    }

    // ---------------- H-05: the enemy's count, the same as the war row's ----------------

    [Fact]
    public void H05_TheThreatsCount_IsNeverOverTheNavyInCommission_AndSaysAboutOnlyWhenTheSightingIsOld()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 6; fs.DeclareWar(w, "corwin", "vega");
        At(w, "corwin_fleet", "corwin", "mid1", 3);
        w.Intel["corwin_fleet"] = new FleetIntel { FleetId = "corwin_fleet", SystemId = "mid1", Strength = 9, Confidence = 60, TurnObserved = 4 };
        var old = Threat.Largest(w, "vega")!;
        Assert.Equal(3, old.Hulls); Assert.False(old.Fresh); Assert.Contains("of about 3 hulls", old.Says);
        w.Intel["corwin_fleet"] = new FleetIntel { FleetId = "corwin_fleet", SystemId = "mid1", Strength = 3, Confidence = 90, TurnObserved = w.Turn };
        var now = Threat.Largest(w, "vega")!;
        Assert.True(now.Fresh); Assert.Contains("of 3 hulls (seen this year)", now.Says); Assert.DoesNotContain("about", now.Short);
    }

    // ---------------- H-06 and H-08: the siege's one clock ----------------

    [Fact]
    public void H06_TheClock_IsOneSentence_WithTheStormThatCouldCutItShort_HelpOnItsWay_AndARestartSaid()
    {
        var (w, fleets, h, s) = Besieging(hulls: 9, turns: 1, required: 4); w.Turn = 5;
        Assert.Equal(7, FleetSystem.FallsAtEndOf(w, s)); Assert.Equal("1 of 4 years spent, falls at the end of year 7", FleetSystem.ClockShort(w, s));
        string holder = FleetSystem.ClockSays(w, h, s, "corwin");
        Assert.StartsWith($"{h.Name} falls for certain at the end of year 7 (1 of 4 years spent), unless the sky is taken back.", holder);
        Assert.Contains("Sooner if it is stormed: House Vega has 9 hulls against walls of 2, about", holder);
        Assert.Contains("Sooner if you storm it", FleetSystem.ClockSays(w, h, s, "vega"));
        // help on its way, set against the fall
        var help = At(w, "relief", "corwin", "prime", 4); help.DestinationId = h.SystemId; help.Eta = 4;
        Assert.Contains("The relief comes in year 8: after it falls.", FleetSystem.ClockSays(w, h, s, "corwin"));
        // a siege broken and laid again says that its clock began again
        w.WorldCounters[FleetSystem.BrokenKey(h.Id)] = w.Turn - 1;
        Assert.StartsWith($"The siege was broken in year {w.Turn - 2} and begun again: its clock started over.", FleetSystem.ClockSays(w, h, s, "corwin"));
    }

    [Fact]
    public void H08_TheStarveRow_GivesOneCount_TheYearsLeftAndTheYearItFalls()
    {
        var (w, fleets, h, s) = Besieging(turns: 1, required: 4); w.Turn = 5;
        var starve = fleets.SiegeChoices(w, h, "vega").Single(c => c.Way == FleetSystem.Starve);
        Assert.Contains("1 of 4 years spent; this year's turn is counted, and 2 years more after it: it falls for certain at the end of year 7.", starve.Sums);
        Assert.Contains($"falls for certain {FleetSystem.FallsWhen(w, s)}", FleetSystem.ClockSays(w, h, s, "vega"));
    }

    // ---------------- H-07: the storm rolled at the figure shown ----------------

    [Fact]
    public void H07_TheStormsFigure_StandsAsOrdered_WhileTheSameHullsMakeIt_AndThePanelSaysWhatMoved()
    {
        var (w, fleets, h, s) = Besieging(); var ctx = new CommandContext(w, TestContent.Rng());
        int shown = fleets.SiegeChoices(w, h, "vega").Single(c => c.Way == FleetSystem.Storm).Chance;
        Assert.True(new CommandExecutor().TryExecute(new SiegeOrderCommand(w.ProtagonistId, h.Id, FleetSystem.Storm, fleets), ctx));
        w.Fleets["fleet_vega"].Readiness = 40;
        var storm = fleets.SiegeChoices(w, h, "vega").Single(c => c.Way == FleetSystem.Storm);
        Assert.Equal(shown, storm.Chance); Assert.Equal(shown, s.OrderedChance);
        Assert.Contains($"The order was given at {shown} in 100, and that is the figure rolled", storm.Sums);
    }

    // ---------------- H-09: a storm order never vanishes ----------------

    [Fact]
    public void H09_AStormOrdered_WhereABattleIsJoined_IsSaidToWait_AndIsTriedWhenTheBattleIsFought()
    {
        var (w, fleets, h, s) = Besieging(); var ctx = new CommandContext(w, TestContent.Rng()); w.Turn = 4;
        Assert.True(new CommandExecutor().TryExecute(new SiegeOrderCommand(w.ProtagonistId, h.Id, FleetSystem.Storm, fleets), ctx));
        w.Joined.Add(new JoinedBattle { Id = $"battle:{w.Turn}:{h.SystemId}", Turn = w.Turn, SystemId = h.SystemId });
        int news = w.News.Count; fleets.ResolveConquests(w);
        Assert.Equal(1, s.Turns);   // the year waits on the battle
        Assert.Contains(w.News.Skip(news), x => x.Text == $"The siege of {h.Name} waits on the battle joined over it: its year is counted, and the storm you ordered tried, once the battle is fought.");
        w.Joined.Clear(); news = w.News.Count;
        fleets.SiegesAfterBattle(w, h.SystemId);
        Assert.Contains(w.News.Skip(news), x => x.Text.Contains(h.Name) && x.Text.Contains("storm"));   // the order carried out, and said
        Assert.True(w.Counter(FleetSystem.StormsFailedCounter) + (h.OwnerId == "vega" ? 1 : 0) >= 1);
    }

    // ---------------- H-10: the pace of a house war ----------------

    [Fact]
    public void H10_ASiegeOfABareWorld_TakesThreeYearsAtMost_TwoWithTwiceTheHulls_AndTheLosingSideSuesSooner()
    {
        var w = Rings(); var fs = Fleets(); var world = w.Holding("corwin_world")!;
        int bare = fs.SiegeRequired(w, world);
        Assert.True(bare <= Math.Max(Content.Fleets.SiegeTurns, FleetSystem.SiegeBareCap));
        At(w, "c", "corwin", "prime", 2); At(w, "v", "vega", "mid1", 4);
        Assert.Equal(Math.Max(Math.Min(bare, FleetSystem.SiegeFloor), bare - 1), fs.SiegeRequired(w, world, "vega"));
        Assert.Equal(bare, fs.SiegeRequired(w, world, "aurelian"));   // no hulls of its own: no year less
        // two houses neither of them the player's: the side four behind in the war's second year, with no more hulls, sues
        w.Turn = 5; fs.DeclareWar(w, "aurelian", "corwin"); var war = w.Wars.Single(x => x.Between("aurelian", "corwin"));
        At(w, "a", "aurelian", "prime", 3); war.AddScore("aurelian", 4);
        Assert.False(FleetSystem.Losing(w, war, "corwin"));   // the first year: not yet
        w.Turn = 6; Assert.True(FleetSystem.Losing(w, war, "corwin")); Assert.False(FleetSystem.Losing(w, war, "aurelian"));
        Assert.Equal(1, fs.EndLostWars(w));
        Assert.DoesNotContain(w.Wars, x => x.Between("aurelian", "corwin"));
        Assert.Contains(w.History, x => x.Text.StartsWith("House Corwin sued House Aurelian for peace in the war's second year, 4 behind in its score"));
    }

    // ---------------- H-11: the tally point by point ----------------

    [Fact]
    public void H11_EveryPointOfAWarBeyond_IsANamedEvent_AndTheYearsChangeIsTheirSum()
    {
        var (w, ns, fs, me, mine) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); n.ScoreReach = 0; n.ScoreNation = 0;
        NationSystem.Tally(w, n, 0, 1, "raid", "Cinderfall");
        NationSystem.Tally(w, n, 2, 0, "battle", "The Veil", mine.Id);
        NationSystem.Tally(w, n, 0, 3, "world", "Drydock Nine");
        var evs = NationSystem.TallyIn(w, "vashti", w.YearOfRecord);
        Assert.Equal(3, evs.Count);
        Assert.Equal((n.ScoreReach, n.ScoreNation), (evs.Sum(e => e.Reach), evs.Sum(e => e.Nation)));
        Assert.Equal("Raid on Cinderfall: 1 to them, 0 to 1.", NationSystem.TallySays(w, evs[0], mine.Id));
        Assert.Equal("Battle at The Veil, won by your fleets: 2 to the Reach, 2 to 1.", NationSystem.TallySays(w, evs[1], mine.Id));
        Assert.Equal("Drydock Nine taken by them: 3 to them, 2 to 4.", NationSystem.TallySays(w, evs[2], mine.Id));
        // the brief of the year: one line, the sum, and each change named
        w.Turn++;
        var line = YearInBrief.For(w, Content).Single(l => l.Text.StartsWith($"The tally with {Counted.Mid(d.Name)} in the year:"));
        Assert.Contains("2 to the Reach and 4 to them, 2 to 4 at its end", line.Text); Assert.Contains("Raid on Cinderfall", line.Text); Assert.Contains("Battle at The Veil", line.Text);
        Assert.Contains("data-tally-events", Razor("MilitaryScreen.razor"));
    }

    // ---------------- H-12: the war beyond, fought ----------------

    [Fact]
    public void H12_AFleetAtTheDoor_StrikesAcrossTheMarch_AtAHostOrAWorldOfTheirs()
    {
        var (w, ns, fs, me, mine) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        Assert.True(n.OnMap);
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id);
        var targets = NationSystem.StrikeTargets(w, n, d); Assert.NotEmpty(targets);
        Assert.All(targets, t => Assert.True(t.Hops <= NationSystem.StrikeReach));
        var march = NationSystem.Marches(w, d)[0];
        var far = w.Galaxy!.Systems.Keys.OrderBy(k => k, StringComparer.Ordinal).First(k => NationSystem.Marches(w, d).All(m => m != k && w.Galaxy.Hops(k, m) > 1));
        var away = At(w, "away", mine.Id, far, 5);
        var ctx = new CommandContext(w, TestContent.Rng()); w.Pools[me.Id].Treasury = 5;
        var refused = new StrikeAcrossCommand(me.Id, away.Id, "vashti", targets[0].SystemId, Content.Fleets, Content.Nations).Refusal(ctx);
        Assert.StartsWith("the fleet is not at the door", refused);
        var door = At(w, "door", mine.Id, march, 6);
        Assert.Same(door, NationSystem.AtTheDoor(w, d, mine.Id));
        var strike = new StrikeAcrossCommand(me.Id, door.Id, "vashti", targets[0].SystemId, Content.Fleets, Content.Nations);
        Assert.Null(strike.Refusal(ctx));
        Assert.True(new CommandExecutor().TryExecute(strike, ctx));
        Assert.True(door.Moving); Assert.Equal(targets[0].SystemId, door.DestinationId); Assert.StartsWith("to strike across the march at", door.Errand);
        Assert.Equal(1, w.Counter(NationSystem.StrikesCounter));
        Assert.Contains("data-strike-across", Razor("MilitaryScreen.razor"));
    }

    // ---------------- H-13: the chair's peace, the one promised ----------------

    [Fact]
    public void H13_TheChairsPeace_IsTheOnePromised_AndAHouseThatFoughtIsAskedToAcceptItOrSpeakAgainstIt()
    {
        var (w, ns, fs, me, mine) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == "nation_vashti")) { f.SystemId = "khal_orda"; f.DestinationId = ""; f.Eta = 0; }
        n.ScoreNation = d.Threshold;
        Assert.True(NationSystem.HasPart(w, n, mine.Id));
        w.Turn++; ns.Tick(w);
        Assert.Contains(w.News, x => x.Text.Contains("Accept it and the peace is made now, or speak against it in the Senate"));
        var promised = NationSystem.LossTerms(w, n, d);
        NationSystem.ChairSay(w, Content.Nations, "vashti", mine.Id, "peace");
        Assert.False(n.AtWar);
        var line = w.History.Last(h => h.Text.StartsWith($"The war with {Counted.Mid(d.Name)} was lost:")).Text;
        string paid = promised.Says.Replace("the Reach pays it tribute", "the Reach paid it tribute").Replace(" buys peace for ", " bought peace for ").Replace("and they keep what they hold", "and they kept what they held");
        Assert.Contains(char.ToUpperInvariant(paid[0]) + paid[1..], line);   // what is paid is what was promised
        Assert.Equal(1, NationSystem.YearMoreCost);
        string box = Razor("ChairPeaceBox.razor"); Assert.Contains("The chair would buy peace.", box); Assert.Contains("Speak against it", box); Assert.Contains("Accept it", box);
        Assert.Contains("NationSystem.LossTerms", box);
    }

    // ---------------- H-14: a campaign ends with its war ----------------

    [Fact]
    public void H14_ACampaign_EndsWithTheWarItWasFor_ThoughTheHouseFightsAnother_AndSaysSo()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 4;
        fs.DeclareWar(w, "vega", "corwin"); fs.DeclareWar(w, "vega", "aurelian");
        DeclareCampaignCommand.Begin(w, "vega", "mid1", Content.Fleets);
        Assert.Equal("mid1", FleetSystem.CampaignTarget(w, "vega"));
        fs.MakePeace(w, "vega", "corwin", terms: false);
        Assert.True(w.AtWar("vega", "aurelian"));
        w.Turn++; fs.Tick(w);
        Assert.Null(FleetSystem.CampaignTarget(w, "vega"));
        Assert.Contains(w.News, x => x.Text.StartsWith("The war with House Corwin is over, and with it your campaign on Midway"));
    }

    // ---------------- H-15: the terms table on the tally's scale ----------------

    [Fact]
    public void H15_EachTermsRow_IsReadAgainstTheSameTallyAsTheHeader()
    {
        var (w, _, _, _, mine) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); n.ScoreReach = 0; n.ScoreNation = 3; int lead = -3;
        foreach (var row in NationSystem.TermsTable(n, d))
        {
            Assert.Equal(lead >= row.Lead, row.Now);
            Assert.Equal(row.Now ? "they would take it" : $"not yet: the tally is 3 behind, {row.Lead - lead} short", NationSystem.NowSays(row, lead));
        }
        Assert.Equal("2 behind or better", NationSystem.OrBetter(-2)); Assert.Equal("level or better", NationSystem.OrBetter(0)); Assert.Equal("3 ahead or better", NationSystem.OrBetter(3));
    }

    // ---------------- H-16: the civil war's card, and words by what happened ----------------

    [Fact]
    public void H16_TermsAreSaidOnlyWhereTheyWereSet_CostlyOnlyWhenItWas_AndTheMarchOnTheCapitalHasItsOwnWords()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 4; fs.DeclareWar(w, "vega", "corwin"); var war = w.Wars.Single();
        war.AddScore("vega", 2); WarLedger.Cost(w, "vega", 6, 0);
        w.House("vega")!.Treasury.Credits = 500;
        Assert.NotEqual(1, WarLedger.Toll(w, war, "vega"));   // 2 to 0, 600 credits of 50,000: not costly
        w.Turn++; fs.MakePeace(w, "vega", "corwin", terms: false);
        var vega = w.House("vega")!; var corwin = w.House("corwin")!;
        string why = MomentWords.PeaceWhy(w, war, vega, corwin, null, YearMoments.WarWon);
        Assert.DoesNotContain("terms were yours to set", why);
        war.Terms = "tribute"; war.TermsBy = "vega";
        Assert.Contains("the terms were yours to set", MomentWords.PeaceWhy(w, war, vega, corwin, null, YearMoments.WarWon));
        // a war that cost a third of the hulls it began with is costly
        var w2 = Rings(); w2.Turn = 4; fs.DeclareWar(w2, "vega", "corwin"); var war2 = w2.Wars.Single(); war2.DeclaredHullsA = 6;
        WarLedger.Battle(w2, war2, "vega", 2, 1); Assert.Equal(1, WarLedger.Toll(w2, war2, war2.HouseA));
        // the march on the capital
        war.Civil = true; war.Ending = "the march on the capital was broken";
        Assert.Equal("The march on the capital was broken, and your house stood with the Senate. The Republic stands.", MomentWords.PeaceWhy(w, war, vega, corwin, null, YearMoments.WarWon));
        war.Ending = "the general took the capital";
        Assert.Equal("The general took the capital, and your house stood with the general. The Republic is ended.", MomentWords.PeaceWhy(w, war, vega, corwin, null, YearMoments.WarWon));
    }

    // ---------------- H-17: the Senate's side musters on the capital ----------------

    [Fact]
    public void H17_TheSenatesSide_SendsItsFleetsToHoldTheCapital_AndThePanelSaysTheGathering()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 6; var cz = new CaesarSystem(fs, Content.Offices);
        var cw = new CivilWar { GeneralId = "corwin_head", HouseId = "corwin", Since = 5, Against = new() { "aurelian", "vega" } };
        w.CivilWar = cw;
        var guard = At(w, "aurelian_line", "aurelian", "tessaly", 5); At(w, "aurelian_small", "aurelian", "empty", 1);
        var player = At(w, "vega_line", "vega", "tessaly", 4);
        Assert.Equal(5, cz.Muster(w, cw));
        Assert.True(guard.Moving); Assert.Equal("prime", guard.DestinationId); Assert.Equal("hold", guard.Orders); Assert.Equal(CaesarSystem.MusterErrand, guard.Errand);
        Assert.False(player.Moving);   // the player gives their own orders
        Assert.Equal(0, cz.Muster(w, cw));   // one fleet a house at a time
        var g = CaesarSystem.Gathering(w, cw); Assert.Equal(5, g.bound); Assert.NotEqual("", g.last); Assert.Equal("", g.why);
        // there, it holds: the general's orbit is not held while it lies there, and no lesser errand calls it off
        guard.SystemId = "prime"; guard.DestinationId = ""; guard.Route.Clear(); guard.Eta = 0;
        Assert.True(NpcAi.Pinned(w, guard)); Assert.Equal(5, CaesarSystem.Gathering(w, cw).at);
        At(w, "general", "corwin", "prime", 8);
        Assert.False(CaesarSystem.HoldsCapital(w, cw));
        // the panel: the sides as shields, the names on hover, and the gathering said
        string panel = Razor("CaesarPanel.razor"); Assert.Contains("data-senate-gathers", panel); Assert.Contains("mc-shield", panel); Assert.Contains("The Senate gathers", panel);
    }

    // ---------------- H-18: the last world, said only when it is ----------------

    [Fact]
    public void H18_ASeatIsSaidAsTheSeat_AndTheLastWorldOnlyWhenNoneIsLeft()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 4; fs.DeclareWar(w, "vega", "corwin"); var war = w.Wars.Single();
        w.Holdings["corwin_two"] = new Holding { Id = "corwin_two", OwnerId = "corwin", Name = "Lesser Midway", Specialization = "agri", SystemId = "empty", Population = 4 };
        var seat = w.Holding("corwin_world")!;
        WarLedger.Changed(w, seat, "corwin", "vega", "taken", seat: true, points: 3); seat.OwnerId = "vega";
        string says = WarLedger.Say(w, war, WarLedger.Year(w, war), "vega");
        Assert.Contains("Midway was taken. It was House Corwin's seat.", says);
        Assert.DoesNotContain("last", says);   // House Corwin still holds Lesser Midway
    }

    // ---------------- H-19: the levies' strip at war ----------------

    [Fact]
    public void H19_LeviesStoodDown_IsOldNewsOnceANewWarStands_AndNamesTheWarThatEnded()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 6; w.WorldCounters[ProvinceSystem.LevyHomeKey] = w.Turn;
        string over = "Your levy is stood down and gone home, 2 hulls that sailed under your flag: your war with House Corwin is over.";
        Assert.True(ProvinceSystem.StoodDownNews(w, "vega", over));
        fs.DeclareWar(w, "aurelian", "vega");
        Assert.False(ProvinceSystem.StoodDownNews(w, "vega", over));   // a new war: the strip is old news
        Assert.True(ProvinceSystem.StoodDownNews(w, "vega", "Your levy is stood down and gone home, 2 hulls that sailed under your flag: their province is no more."));
        w.Turn += 2; Assert.False(ProvinceSystem.StoodDownNews(w, "vega", "Your levy is stood down and gone home: their province is no more."));
        Assert.Contains("ProvinceSystem.StoodDownNews(w, house.Id, stoodDown.Text)", Razor("MilitaryScreen.razor"));
    }

    // ---------------- H-20: a war comes to a rich, unguarded house ----------------

    [Fact]
    public void H20_OnHard_ARichHouseWithNoNavy_DrawsAWar_AndIsToldWhy()
    {
        var root = ContentLocator.FindContentDir();
        World Start(double difficulty)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible", includeBaseline: false), 1); w.Difficulty = difficulty; w.Turn = 8;
            var vega = w.House("vega")!; vega.Treasury.Credits = 210;
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == "vega")) { f.Ships.Clear(); f.Strength = 1; }
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId != "vega" && w.OfTheReach(f.OwnerId))) { f.Ships.Clear(); f.Strength = 4; }
            foreach (var r in w.Relationships) r.Disposition = 0;
            return w;
        }
        var hard = Start(1.5);
        Assert.True(FleetSystem.Coveted(hard, "corwin", "vega"));
        new NpcAi().Act(new CommandExecutor(), new CommandContext(hard, TestContent.Rng()), null, null, Content.Fleets);
        var war = Assert.Single(hard.Wars, x => x.HouseB == "vega");
        Assert.StartsWith("your treasury is rich and your navy small", war.Why);
        Assert.Equal(hard.Turn, hard.Counter(FleetSystem.CovetedKey));
        Assert.Contains(hard.News, x => x.Text.Contains("Why: your treasury is rich and your navy small"));
        var standard = Start(1.0);
        Assert.False(FleetSystem.Coveted(standard, "corwin", "vega"));
        new NpcAi().Act(new CommandExecutor(), new CommandContext(standard, TestContent.Rng()), null, null, Content.Fleets);
        Assert.DoesNotContain(standard.Wars, x => x.HouseB == "vega");
    }

    // ---------------- H-21: a white peace refused by the stronger ----------------

    [Fact]
    public void H21_AHouseWithTwiceYourHulls_DoesNotTakeAWhitePeaceAtOnce_AndSaysWhy()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 3; fs.DeclareWar(w, "corwin", "vega");
        At(w, "c", "corwin", "mid1", 4); var v = At(w, "v", "vega", "tessaly", 2);
        Assert.False(fs.WouldAcceptPeace(w, "corwin", "vega"));
        Assert.Equal("4 hulls to your 2, twice yours or more", fs.DeafWhy(w, "corwin", "vega"));
        var white = HousePeace.Terms(w, fs, Content.Fleets, "vega", "corwin").First(t => t.Kind == HousePeace.White);
        Assert.False(white.Accepted); Assert.Contains("smells victory (4 hulls to your 2, twice yours or more)", white.Why);
        v.Strength = 3;
        Assert.True(fs.WouldAcceptPeace(w, "corwin", "vega")); Assert.Equal("", fs.DeafWhy(w, "corwin", "vega"));
    }

    // ---------------- H-22: the Beyond tab inside its gutters ----------------

    [Fact]
    public void H22_TheTermsBlocks_SitInsideTheGutters()
    {
        string css = File.ReadAllText(Path.Combine(ContentLocator.FindContentDir(), "..", "src", "Web", "wwwroot", "css", "win", "military.css"));
        Assert.Contains(".mil-abroad .pt-terms { width: calc(100% - var(--g-l) - var(--g-r)); margin-left: var(--g-l); margin-right: var(--g-r); }", css);
        Assert.Contains(".mil-abroad .mt-terms { display: grid; gap: .4rem; min-width: 0; margin: .6667rem var(--g-r) .4rem var(--g-l); }", css);
    }
}
