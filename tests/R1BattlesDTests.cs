using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 1 of the persona loop, brief D (battles, wars and peace): losses that follow the blows, one count of hulls lost on every
/// screen, the staff's chance with its working, a withdrawal that is not a defeat, prizes said, the battle as a scene, the rounds told from
/// the player's side, the forecast that is the battle's own, wars beyond in the record, one scale for their tally, the victor's terms, the
/// mover's say before the chair buys peace, truces, beaten wars, peace payments that agree with the treasury, sieges that roll the figure
/// shown, the governor of a taken world, squadron names and the intruder's hulls.</summary>
public class R1BattlesDTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Rings() { var m = typeof(RegionSystemTests).GetMethod("Rings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!; return (World)m.Invoke(null, new object[] { 0 })!; }
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses);
    private static Fleet At(World w, string id, string owner, string sys, int hulls) { var f = new Fleet { Id = id, Name = "The " + id, OwnerId = owner, SystemId = sys, Strength = hulls, Readiness = 100, Supply = 100, Loyalty = 80 }; w.Fleets[id] = f; return f; }
    private const string Khans = "nation_vashti";

    // ---------------- D-02: losses follow the blows ----------------

    [Fact]
    public void D02_ABlowSinksWholeHulls_AndWhatIsLeftIsCarriedAsDamage_SoSmallBlowsAddUp()
    {
        var s = new BattleSide { HouseId = "a", Worth = new List<double> { 1, 1, 1, 1 }, Hulls = 4, Left = 4, Command = 1 };
        Assert.Equal(0, FleetSystem.Struck(s, 0.6, out double weight)); Assert.Equal(1, weight); Assert.Equal(0.6, s.Damage, 3);
        Assert.Equal(3.4, s.Power(), 3);                                       // the damage counts against the side's weight
        Assert.Equal(1, FleetSystem.Struck(s, 0.6, out _)); s.Left -= 1; Assert.Equal(0.2, s.Damage, 3);   // the second blow finishes the hull
        Assert.Equal(2, FleetSystem.Struck(s, 2.0, out _)); s.Left -= 2; Assert.Equal(0.2, s.Damage, 3);
        Assert.Equal(1, FleetSystem.Struck(s, 5.0, out _)); s.Left -= 1; Assert.Equal(0, s.Damage);         // past the last hull nothing is carried
        // three rounds of one-sided small blows sink something (the reader of science fiction: "a victory in which nothing died")
        var t = new BattleSide { HouseId = "b", Worth = new List<double> { 1, 1 }, Hulls = 2, Left = 2, Command = 1 };
        int sunk = 0; for (int r = 0; r < 3; r++) { int k = FleetSystem.Struck(t, 0.4, out _); t.Left -= k; sunk += k; }
        Assert.Equal(1, sunk);
        // ten times the blow sinks more than the even trade the war gamer saw
        var big = new BattleSide { Worth = Enumerable.Repeat(1.0, 8).ToList(), Hulls = 8, Left = 8, Command = 1 };
        var small = new BattleSide { Worth = Enumerable.Repeat(1.0, 8).ToList(), Hulls = 8, Left = 8, Command = 1 };
        Assert.True(FleetSystem.Struck(big, 7.2 * 0.5, out _) > FleetSystem.Struck(small, 0.7 * 0.5, out _));
    }

    // ---------------- D-03, D-04, D-09: one count, the staff's chance, the rounds told from the player's side ----------------

    [Fact]
    public void D03_ARecord_KeepsSunkAndScattered_AsOneFigureWithItsParts()
    {
        var r = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a", AttackerLost = 1, DefenderLost = 3, Scattered = 2, AttackerHulls = 6, DefenderHulls = 5 };
        Assert.Equal(5, r.LostBy("d")); Assert.Equal(3, r.SunkBy("d")); Assert.Equal(2, r.ScatteredBy("d")); Assert.Equal(0, r.ScatteredBy("a"));
        Assert.Equal("5 hulls (3 sunk, 2 scattered)", r.LostSays("d")); Assert.Equal("1 hull", r.LostSays("a"));
        Assert.Equal("won", r.ResultFor("a")); Assert.Equal("lost", r.ResultFor("d"));
        Assert.Equal("no hull", new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a" }.LostSays("a"));
    }

    [Fact]
    public void D03_OneBattle_ReadsTheSame_InTheRecord_TheChronicle_TheWarsAccount_TheReport_AndTheYearInBrief()
    {
        var (w, tc, mine, foe, _, _) = JoinedAtSea(hand: false, ourHulls: 8, theirHulls: 4);
        var rec = w.Battles.Last(x => x.Involves(mine.Id)); string foeId = rec.AttackerId == mine.Id ? rec.DefenderId : rec.AttackerId;
        Assert.Equal(rec.SunkBy(mine.Id) + rec.ScatteredBy(mine.Id), rec.LostBy(mine.Id));
        Assert.Equal(rec.Rounds.Sum(r => rec.AttackerId == foeId ? r.AttackerLost : r.DefenderLost), rec.RoundsLostBy(foeId));
        // the chronicle
        var line = w.History.Last(h => h.Text.StartsWith($"Battle of {rec.Place}:")).Text;
        if (rec.LostBy(rec.WinnerId) > 0) Assert.Contains(rec.LostSays(rec.WinnerId), line);
        // what each side lost, in a sentence, the loser first (the Fallen House playthrough: "Hulls lost: House Harrow no hull, House Voss 1 hull")
        string loserId = rec.WinnerId == rec.AttackerId ? rec.DefenderId : rec.AttackerId;
        if (!rec.DrewOff(mine.Id) && !rec.DrewOff(foeId))
        {
            Assert.EndsWith(FleetSystem.LossesSaid(rec, w.House(loserId)!.Name, loserId, w.House(rec.WinnerId)!.Name, rec.WinnerId), line);
            Assert.Contains($"{w.House(loserId)!.Name} lost {rec.LostSays(loserId)}", line); Assert.DoesNotContain("Hulls lost", line);
        }
        // the war's account for the year
        var war = w.Wars.Concat(w.PastWars).Last(x => x.Between(mine.Id, foe.Id)); var y = war.Years.Last();
        Assert.Equal(rec.LostBy(mine.Id), war.HouseA == mine.Id ? y.LostA : y.LostB);
        Assert.Equal(rec.LostBy(foeId), war.HouseA == mine.Id ? y.LostB : y.LostA);
        // the year in brief and the battle's report
        Assert.Equal(w.Turn, rec.Turn);
        var brief = YearInBrief.For(w, Content).Select(l => l.Text).ToList();
        string mineSays = rec.DrewOff(mine.Id) ? "nothing was lost" : $"You lost {rec.LostSays(mine.Id)}, they lost {rec.LostSays(foeId)}";
        Assert.Contains(brief, l => l.StartsWith($"The battle of {rec.Place}:") && l.Contains(mineSays));
        w.WorldFlags.Add(rec.WinnerId == mine.Id ? "battle_won" : "battle_lost");
        var report = Content.Events.FirstOrDefault(e => e.Id == "the_butchers_bill");
        if (report != null) { string facts = ReportFacts.For(w, report, Content); if (facts.Contains("The battle of")) Assert.Contains(mineSays, facts); }
        Assert.DoesNotContain("—", line + string.Join(" ", brief));
    }

    [Fact]
    public void D04_TheStaffsChance_IsTheOneTheBattleIsReckonedAt_ItsWorkingIsKept_AndTheForecastIsTheSame()
    {
        var w = Rings(); var fs = Fleets(); At(w, "v", "vega", "mid1", 6); At(w, "c", "corwin", "mid1", 4); fs.DeclareWar(w, "vega", "corwin");
        int forecast = fs.ForecastChance(w, "mid1", "vega", "corwin");
        var b = fs.Engage(w, "mid1", "vega", "corwin", 11);
        int mineAt = b.Attacker.HouseId == "vega" ? b.Chance : 100 - b.Chance;
        Assert.Equal(forecast, mineAt);   // round 1, D-10: the forecast's figure is the battle's
        Assert.Equal(b.Chance, FleetSystem.ChanceWith(b.Attacker.Weight(), b.Attacker.Tactics, b.Defender.Weight(), b.Defender.Tactics));
        var working = FleetSystem.ChanceWorking(w, b, "vega");
        Assert.StartsWith("Your side brings strength", working[0]); Assert.Contains(working, l => l.StartsWith("Admirals: "));   // "strength" for what a side brings (round 2, G-07)
        Assert.Contains(working, l => l.EndsWith($"you hold the field in {mineAt} of 100"));
        Assert.Contains(working, l => l.Contains("readiness") || l.Contains("by class"));
        // an admiral's tactics over the other's are counted in the chance, as the rounds count them in every blow
        Assert.True(FleetSystem.ChanceWith(10, 6, 10, 0) > 50); Assert.Equal(50, FleetSystem.ChanceWith(10, 3, 10, 3));
        Assert.Equal(1.0 + 3 * FleetSystem.SkillPerPoint, FleetSystem.TacticsEdge(5, 2), 6); Assert.Equal(1.0, FleetSystem.TacticsEdge(2, 5));
    }

    [Fact]
    public void D04_D09_AFoughtBattle_RepeatsTheStaffsFigure_AndTheChronicleTellsTheRoundsFromThePlayersSide()
    {
        var (w, _, mine, _, _, _) = JoinedAtSea(hand: false);
        var rec = w.Battles.Last(x => x.Involves(mine.Id)); int mineAt = rec.AttackerId == mine.Id ? rec.Chance : 100 - rec.Chance;
        Assert.Contains($"you hold the field in {mineAt} of 100", rec.ChanceWhy);
        var rounds = w.History.Last(h => h.Text.StartsWith("The rounds at " + rec.Place)).Text;
        // the chronicle is third person: the rounds name both houses (round 3); the player's side is told on the battle's own report
        string att = w.House(rec.AttackerId)!.Name, def = w.House(rec.DefenderId)!.Name;
        Assert.StartsWith($"The rounds at {rec.Place}. 1: {Counted.Whose(att)} ", rounds); Assert.Contains($"against {Counted.Whose(def)} ", rounds); Assert.Contains(", and ", rounds); Assert.DoesNotContain("your", rounds);
        Assert.DoesNotContain("hulls lost", rounds);   // the losses in words, not a table (the Academy playthrough of 2026-12-17)
        // told by hand: "your skirmish against their line", with who withdrew
        var r1 = new BattleRound { N = 1, AttackerTactic = BattleTactics.Line, DefenderTactic = BattleTactics.Skirmish, AttackerLost = 1, DefenderLost = 0 };
        Assert.Equal("The rounds at Ember Shoal. 1: your skirmish against their line, and they lost 1 hull. You withdrew.", FleetSystem.RoundsSaidFrom("Ember Shoal", viewerAttacks: false, new[] { r1 }, "defender"));
        Assert.Equal("The rounds at Ember Shoal. 1: your line against their skirmish, and you lost 1 hull. They withdrew.", FleetSystem.RoundsSaidFrom("Ember Shoal", viewerAttacks: true, new[] { r1 }, "defender"));
        Assert.Equal("and no hull lost", FleetSystem.RoundLost("House Corwin", 0, "House Vega", 0));
        Assert.Equal("and House Vega lost 1 hull", FleetSystem.RoundLost("House Corwin", 0, "House Vega", 1));
        Assert.Equal("and you lost 2 hulls and they 3", FleetSystem.RoundLost("you", 2, "they", 3));
    }

    [Fact]
    public void An_act_against_nature_is_said_in_a_sentence_not_by_its_id()
    {
        var w = TestContent.ThreeCadetWorld(); var c = w.Protagonist!; c.NatureTraits.Clear(); c.NatureTraits.Add("Proud"); c.Stress = 0;
        var table = new FrictionTable(new() { ["battle_lost"] = new() { ["Proud"] = 8 } });
        int got = table.Apply(w, c, "battle_lost");
        Assert.True(got > 0);
        // was "bears the weight of it (battle lost: +8 strain)" (the Academy playthrough of 2026-12-17)
        Assert.Contains(w.History, h => h.Text == $"The battle lost weighed on {c.Name}: +{got} strain.");
        Assert.DoesNotContain(w.History, h => h.Text.Contains("_") || h.Text.Contains("(battle"));
        Assert.Equal($"{c.Name} declared the war against {Pronoun.His(c)} own nature, and felt it: +3 strain.", FrictionTable.Says(c, "declare_war", 3));
    }

    // ---------------- D-05: a withdrawal with nothing lost ----------------

    [Fact]
    public void D05_AWithdrawalWithNothingLost_IsWithdrawn_NotADefeat()
    {
        var (w, tc, mine, foe, ours, _) = JoinedAtSea(hand: true, ourHulls: 8, theirHulls: 1);
        var b = w.Joined.Single(); int lostBefore = w.Counter(FleetSystem.BattlesLostCounter);
        Assert.NotNull(tc.Fleets.PlayRound(w, b, mine.Id, BattleTactics.Withdraw));
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(foe.Id, rec.WinnerId); Assert.Equal(0, rec.LostBy(mine.Id));
        Assert.True(rec.DrewOff(mine.Id)); Assert.Equal("withdrew", rec.ResultFor(mine.Id));
        Assert.True(w.HasFlag(FleetSystem.WithdrawnFlag)); Assert.False(w.HasFlag("battle_lost"));
        Assert.Equal(lostBefore, w.Counter(FleetSystem.BattlesLostCounter));   // not counted a defeat
        Assert.Contains(w.History, h => h.Text.StartsWith($"Battle of {rec.Place}: {mine.Name} drew off from {foe.Name} in round 1, having ") && h.Text.Contains(", with nothing lost."));   // who attacked said once (round 3)
        // the side that held the field: what it lost said in words, and no "victory" taught by a battle drawn off from (the Academy playthrough)
        Assert.Contains(w.History, h => h.Text.StartsWith($"Battle of {rec.Place}: {mine.Name} drew off") && (h.Text.EndsWith("Neither side lost a hull.") || h.Text.Contains($". {foe.Name} lost ")));
        Assert.DoesNotContain(w.History, h => h.Text.Contains("from the victory") || h.Text.Contains("no hull."));
        w.Turn = rec.Turn;   // the year it is written under opens: the brief says it as it was
        var line = YearInBrief.For(w, Content).Single(l => l.Text.StartsWith($"The battle of {rec.Place}:"));
        Assert.Equal("info", line.Tone); Assert.Contains("you drew off from", line.Text); Assert.Equal(0, line.Grave);
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Battle);   // quiet: no defeat card
    }

    // ---------------- D-06: prizes and plunder ----------------

    [Fact]
    public void D06_PrizesAndPlunder_AreKeptOnTheRecord_AndSaidWithTheResult()
    {
        var r = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a", AttackerPrizes = 2, Plunder = 400 };
        Assert.Equal(2, r.PrizesBy("a")); Assert.Equal(0, r.PrizesBy("d"));
        string said = ReportFacts.Spoils(r, "a");
        Assert.Contains("Prize crews took 2 hulls of theirs.", said); Assert.Contains($"Plunder from the wreck: {Money.Credits(400)}.", said);
        Assert.Equal("", ReportFacts.Spoils(r, "d"));   // the beaten took no plunder
        Assert.Equal("fleets", TurnStages.PartOf("end:battles"));   // the books of the battles are the fleets' part of the turn, not "the turn besides"
    }

    // The price trend, 2026-12-24: "a war that pays". The wrecks of a beaten house are sold by whoever holds the field.
    [Fact]
    public void TheWinnerOfABattleBetweenHouses_SellsTheWrecks()
    {
        var (w, tc, mine, foe, _, _) = JoinedAtSea(hand: true, ourHulls: 8, theirHulls: 4); int before = mine.Treasury.Credits;
        tc.Fleets.LeaveToAdmiral(w, w.Joined.Single()); var rec = w.Battles.Last(x => x.Involves(mine.Id)); Assert.Equal(mine.Id, rec.WinnerId);
        int wrecks = rec.LostBy(foe.Id) - rec.TakenFrom(foe.Id); Assert.True(wrecks > 0);
        Assert.Equal(wrecks * FleetSystem.SalvagePerHull, rec.Plunder); Assert.Equal(before + rec.Plunder, mine.Treasury.Credits);
        Assert.Contains("Plunder from the wreck", ReportFacts.Spoils(rec, mine.Id));
    }

    // ---------------- D-07, D-08: the battle as a scene ----------------

    [Fact]
    public void D07_HullsAreNamed_TheSameEveryTime_AndEachSidesLineIsNamedAndClassed()
    {
        // since round 2 (G-05) a hull's name is kept for life in its fleet's roll (HullBook), not drawn afresh by the fleet each battle, so the
        // names are asked of the book: a house's new hulls take the next free names of the list, all distinct, and past it joined to a second name
        var words = Content.ShipClasses.Words;
        Assert.NotEmpty(words.HullNames);
        string cls = words.HullNames.Keys.OrderBy(k => k, StringComparer.Ordinal).First(); int n = words.HullNames[cls].Count;
        var taken = new HashSet<string>();
        var first = Enumerable.Range(0, n).Select(_ => { var x = HullBook.Fresh("house_x", cls, words, taken); taken.Add(x); return x; }).ToList();
        Assert.Equal(n, first.Distinct().Count()); Assert.All(first, x => Assert.False(string.IsNullOrEmpty(x)));
        Assert.Equal(first[0], HullBook.Fresh("house_x", cls, words, new HashSet<string>()));   // the same order each time it is asked
        var next = HullBook.Fresh("house_x", cls, words, taken); Assert.DoesNotContain(next, taken); Assert.Contains(first, n => next.Contains(n, StringComparison.Ordinal));   // past the list, a name is joined to a second one
        var (w, tc, mine, _, _, _) = JoinedAtSea(hand: true);
        var b = w.Joined.Single();
        foreach (var s in new[] { b.Attacker, b.Defender })
        { Assert.Equal(s.Hulls, s.Names.Count); Assert.Equal(s.Hulls, s.Classes.Count); Assert.All(s.Names, x => Assert.False(string.IsNullOrEmpty(x))); }
        // the field is named before the first round, and the record keeps each line for the window to draw
        Assert.False(string.IsNullOrWhiteSpace(BattleProse.Field(w, Content.ShipClasses.Words, b.SystemId, b.Id)));
        tc.Fleets.LeaveToAdmiral(w, b);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(rec.AttackerHulls, rec.AttackerNames.Count); Assert.Equal(rec.DefenderHulls, rec.DefenderClasses.Count);
        Assert.Equal(rec.SunkBy(rec.AttackerId), rec.SunkNames(rec.AttackerId).Count);
    }

    [Fact]
    public void D08_ASideWithNoAdmiral_IsReadAsItsCaptains_AndNobodyFightsOnWithNoHullLeft()
    {
        Assert.StartsWith("Their captains favour", new FleetSystem.BattleRead(BattleTactics.Torpedoes, 6, 0.6, new List<string>(), Led: false).Says);
        Assert.StartsWith("Their admiral favours", new FleetSystem.BattleRead(BattleTactics.Torpedoes, 6, 0.6, new List<string>()).Says);
        var (w, tc, mine, _, _, _) = JoinedAtSea(hand: true);
        var b = w.Joined.Single(); b.Other(mine.Id).Unled = true;
        Assert.StartsWith("Their captains ", tc.Fleets.ReadOf(w, b, mine.Id).Says);   // "favour", or "have no settled habit" (round 2, G-06)
        // a commander who falls as the last hull of the line is lost: no "the captains fight on"
        var fall = typeof(FleetSystem).GetMethod("Fall", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var side = b.Side(mine.Id); var c = w.Char(side.CommanderId) ?? w.Protagonist!; side.CommanderId = c.Id; side.Style = ""; side.FallenId = ""; side.Left = 0;
        var said = new List<string>();
        fall.Invoke(tc.Fleets, new object[] { w, b, side, side.Hulls, side.Hulls, 0.0, 0.0, said, false, false });
        var only = Assert.Single(said);
        Assert.Equal($"{c.Name} is killed as the last of the line is lost.", only); Assert.DoesNotContain("fight on", only);
    }

    // ---------------- D-10: the forecast, and the fleets held to fight ----------------

    [Fact]
    public void D10_AFleetStandingWithAnEnemy_HoldsToFight_AndAHostileHouseDoesNotSailItAway()
    {
        var w = Rings(); var fs = Fleets(); var v = At(w, "v", "vega", "mid1", 3); var c = At(w, "c", "corwin", "mid1", 2);
        Assert.False(FleetSystem.HoldsToFight(w, c));   // no war: nothing to hold for
        fs.DeclareWar(w, "corwin", "vega");
        Assert.True(FleetSystem.HoldsToFight(w, c)); Assert.True(FleetSystem.HoldsToFight(w, v));
        var p = At(w, "p", "pirates", "mid1", 2); Assert.False(FleetSystem.HoldsToFight(w, p));   // the lawless roam
        v.SystemId = "prime"; Assert.False(FleetSystem.HoldsToFight(w, c));

        // a hostile house at war: with the player's fleet in its system, its own fleet stays to fight there
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w2 = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1); var fs2 = new FleetSystem(content.Fleets, content.Holdings);
        fs2.DeclareWar(w2, "corwin", "vega"); w2.Relationship("corwin_lucan", "vega_marcus").Disposition = -60;
        var corwin = w2.Fleets["fleet_corwin"]; w2.Fleets["fleet_vega"].SystemId = corwin.SystemId; w2.Fleets["fleet_vega"].DestinationId = "";
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w2, TestContent.Rng()), null, null, content.Fleets);
        Assert.False(corwin.Moving);
        Assert.Equal(corwin.SystemId, w2.Fleets["fleet_vega"].SystemId);
        // with no enemy beside it, the same house at war sails on the player's seat
        var w3 = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1);
        new FleetSystem(content.Fleets, content.Holdings).DeclareWar(w3, "corwin", "vega"); w3.Relationship("corwin_lucan", "vega_marcus").Disposition = -60;
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w3, TestContent.Rng()), null, null, content.Fleets);
        Assert.True(w3.Fleets["fleet_corwin"].Moving);
    }

    [Fact]
    public void A_house_at_war_with_two_fleets_keeps_the_lesser_at_its_seat()
    {
        // docs/ALIVE_PLAN.md, item 3 (the persona playtest, round 5: "every enemy capital lay open, its fleets all out at once")
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1);
        new FleetSystem(content.Fleets, content.Holdings).DeclareWar(w, "corwin", "vega"); w.Relationship("corwin_lucan", "vega_marcus").Disposition = -60;
        var main = w.Fleets["fleet_corwin"]; main.Strength = Math.Max(4, main.Strength); main.Readiness = 100;
        var second = new Fleet { Id = "corwin_second", Name = "Corwin Second", OwnerId = "corwin", Strength = 2, SystemId = main.SystemId, Readiness = 100 };
        w.Fleets[second.Id] = second;
        Assert.Same(second, NpcAi.SeatGuard(w, "corwin"));
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.False(second.Moving); Assert.True(main.Moving);
        // at peace there is no guard to keep
        var calm = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1); calm.Fleets["corwin_second"] = new Fleet { Id = "corwin_second", OwnerId = "corwin", Strength = 2, SystemId = calm.Fleets["fleet_corwin"].SystemId };
        Assert.Null(NpcAi.SeatGuard(calm, "corwin"));
    }

    // ---------------- D-11: the count of a war declared ----------------

    [Fact]
    public void D11_TheHullsOfAWarDeclared_AreSaidAsTheyWere_AndNow_EachLabelled()
    {
        var w = Rings(); var fs = Fleets(); foreach (var id in w.Fleets.Keys.ToList()) w.Fleets.Remove(id);
        At(w, "v", "vega", "tessaly", 2); At(w, "c", "corwin", "mid1", 6);
        fs.DeclareWar(w, "corwin", "vega"); var war = w.Wars.Single();
        Assert.Equal(6, war.DeclaredHullsA); Assert.Equal(2, war.DeclaredHullsB);
        Assert.Equal("6 hulls to your 2 when it was declared", FleetSystem.DeclaredSays(w, war, "vega"));
        At(w, "v2", "vega", "tessaly", 3);
        Assert.Equal("6 hulls to your 2 when it was declared; 6 to your 5 now, with what has been built, hired or called out since", FleetSystem.DeclaredSays(w, war, "vega"));
        Assert.Contains(w.News, x => x.Text.Contains("6 hulls to your 2 as it declares"));
    }

    // ---------------- D-12: wars beyond in the record ----------------

    [Fact]
    public void D12_AWarBeyond_IsWrittenDownEachYear_AndKeptOnceItEnds_WithHowItEnded()
    {
        var (w, ns, _, _, _, other) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", other.Id); HomeFleets(w, Khans, "khal_orda");
        // a war whose first year has not turned is read from the nation as it stands, and not kept
        Assert.Empty(w.BeyondWars);
        var live = Assert.Single(NationSystem.RecordOf(w, other.Id, id => Content.Nations.Def(id)?.Name ?? id));
        Assert.True(live.Standing); Assert.Equal(d.Name, live.Name); Assert.Equal(other.Id, live.MovedBy);
        Year(w, ns);
        var r = Assert.Single(w.BeyondWars); Assert.Single(r.Years); Assert.True(r.Of(other.Id)); Assert.Equal(d.Name, r.Name);
        Assert.StartsWith($"At war with {Counted.Mid(d.Name)} since year {n.WarSince}", NationSystem.RecordSays(w, r, other.Id));
        Assert.Contains("The tally", NationSystem.YearSays(w, r, r.Years[0], other.Id));
        // the Senate's peace at a good tally ends it: the record is closed with the peace and the chronicle's line, at the year's turn
        n.ScoreReach = NationSystem.SuesAt(n, d) - 1; NationSystem.VotePeace(w, Content.Nations, "vashti", other.Id); Year(w, ns);
        Assert.False(n.AtWar);
        Assert.Equal(w.Turn, r.Ended); Assert.True(r.EndedAtTurn); Assert.Equal(w.Turn - 1, r.EndedYear); Assert.Equal("tribute", r.Peace);
        Assert.Contains(Counted.Bare(d.Name), r.Ending); Assert.Equal(2, r.Years.Count);
        Assert.StartsWith($"The war with {Counted.Mid(d.Name)} is over", NationSystem.RecordSays(w, r, other.Id));
        Assert.Contains(r, NationSystem.RecordOf(w, other.Id));
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)).BeyondWars.Single();
        Assert.Equal((r.Years.Count, r.Ended, r.EndedAtTurn, r.Ending), (back.Years.Count, back.Ended, back.EndedAtTurn, back.Ending));
        // another house's own war is not the player's
        Assert.False(new BeyondWar { WarOf = "someone" }.Of("me"));
    }

    // ---------------- D-13: the hulls counted, labelled; the worlds counted once ----------------

    [Fact]
    public void D13_AHousesHulls_AreSaidWithWhatTheCountHolds_AndWhyNoWorldAgreesWithTheCount()
    {
        var w = Rings(); foreach (var id in w.Fleets.Keys.ToList()) w.Fleets.Remove(id);
        At(w, "own", "vega", "tessaly", 4); var office = At(w, "office", "vega", "tessaly", 2); office.Office = true;
        var levy = At(w, "levy", "vega", "tessaly", 3); levy.LevyOf = "corwin"; var laid = At(w, "laid", "vega", "tessaly", 1); laid.LaidUp = true;
        Assert.Equal(9, FleetSystem.StrengthOf(w, "vega"));
        Assert.Equal("9 hulls in commission: 4 of the house's own, 2 held by office, 3 hired or levied. 1 more is laid up and not counted.", FleetSystem.HullsSays(w, "vega"));
        At(w, "c", "corwin", "mid1", 2); Assert.Equal("2 hulls in commission.", FleetSystem.HullsSays(w, "corwin"));
        // the reason a house has no world to give says the count the Houses table shows
        Assert.Equal(1, w.HoldingsOf("corwin").Count(h => h.IsPlanet)); Assert.Contains("has only its last world", HousePeace.WhyNoWorld(w, "corwin"));
        w.Holding("corwin_world")!.OwnerId = "aurelian";
        Assert.Equal(0, w.HoldingsOf("corwin").Count(h => h.IsPlanet)); Assert.Contains("holds no world", HousePeace.WhyNoWorld(w, "corwin"));
    }

    // ---------------- D-15: the refusal says why ----------------

    [Fact]
    public void D15_DeclareWar_IsRefusedWithItsOwnReason()
    {
        var (w, tc, house, me, ctx) = Start();
        var foe = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != house.Id && !w.AtWar(h.Id, house.Id) && PolitySystem.TreatyBetween(w, h.Id, house.Id) == null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        string? No(string target) => new DeclareWarCommand(me.Id, target, Content.Fleets).Refusal(ctx);
        Assert.Equal("it is your own house", No(house.Id));
        Assert.Contains("not a house of the Reach", No(Khans));
        w.Pools[me.Id].Influence = 0;
        int cost = DeclareWarCommand.Cost(Content.Fleets, false);
        Assert.Equal($"it costs {cost} influence, and you have 0 left this year", No(foe.Id));
        w.Pools[me.Id].Influence = cost; Assert.Null(No(foe.Id));
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        Assert.Equal($"you are at war with {foe.Name} already", No(foe.Id));
        Assert.False(new DeclareWarCommand(me.Id, foe.Id, Content.Fleets).CanExecute(ctx));
    }

    // ---------------- D-16: one scale ----------------

    [Fact]
    public void D16_TheWarScore_IsSaidOnTheTally_AndTheTermsAreATable()
    {
        var (w, _, _, _, mine, other) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", other.Id);
        Assert.Equal("3 ahead", NationSystem.Ahead(3)); Assert.Equal("2 behind", NationSystem.Ahead(-2)); Assert.Equal("level", NationSystem.Ahead(0));
        int sues = NationSystem.SuesAt(n, d);
        Assert.True(NationSystem.LeadFor(n, d, "white") <= NationSystem.LeadFor(n, d, "territory"));
        Assert.True(NationSystem.LeadFor(n, d, "territory") <= NationSystem.LeadFor(n, d, "tribute"));
        Assert.True(NationSystem.LeadFor(n, d, "tribute") <= sues); Assert.True(NationSystem.LeadFor(n, d, "paid") < 0);
        var table = NationSystem.TermsTable(n, d);
        Assert.Contains(table, r => r.Kind == "white"); Assert.Contains(table, r => r.Kind == "tribute");
        Assert.All(table, r => Assert.Equal(r.Lead <= n.ScoreReach - n.ScoreNation, r.Now));
        string peace = NationSystem.PeaceNow(w, n, d, mine.Id);
        Assert.Contains("War score: the tally is 0 to 0, level", peace); Assert.Contains($"{d.Threshold} behind loses it", peace);
        Assert.DoesNotContain("+100", peace); Assert.DoesNotContain("−100", peace);
    }

    // ---------------- D-17: what is written below ----------------

    [Fact]
    public void D17_TheReportOfAWarDeclared_SaysItsCountAndWhy_AndAWarAlreadyEndedSaysHow()
    {
        var (w, tc, house, _, _) = Start();
        var foe = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != house.Id && !w.AtWar(h.Id, house.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        var report = Content.Events.First(e => e.Id == "war_is_declared_on_you");
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        string now = ReportFacts.For(w, report, Content);
        Assert.Contains($"{foe.Name} declared war on your house in year {w.Turn}", now); Assert.Contains("when it was declared", now); Assert.Contains("Why: ", now);
        tc.Fleets.MakePeace(w, foe.Id, house.Id);
        string after = ReportFacts.For(w, report, Content);
        Assert.Contains("It is over already", after); Assert.Contains($"Truce until year {w.Turn + FleetSystem.TruceYears}", after);
        Assert.Contains("Military, Wars", after);
    }

    // ---------------- D-19: the victor's terms ----------------

    [Fact]
    public void D19_TheVictorSetsTheTerms_TributeOrAClient_AndIsToldWhatTheyGive()
    {
        var (w, ns, _, me, mine, _) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!; var ctx = new CommandContext(w, TestContent.Rng());
        Post(w, "mine", mine.Id, "anvil", 4); new RaidNationCommand(me.Id, "vashti", Content.Nations).Execute(ctx); HomeFleets(w, Khans, "khal_orda");
        Assert.Equal(mine.Id, n.WarOf);
        var terms = NationSystem.WinTerms(w, n, d, mine.Id);
        Assert.Equal(new[] { "tribute", "client" }, terms.Select(t => t.Kind));
        Assert.True(terms[0].Chosen); Assert.False(terms[1].Chosen);
        Assert.Contains($"{Money.Credits(d.Tribute)} a year to your house for {NationSystem.SubduedTurns} years", terms[0].Gives);
        Assert.Equal(n.OnMap ? null : "only a nation on the map can be made a client", terms[1].Refusal);
        Assert.True(new CommandExecutor().TryExecute(new PeacePostureCommand(me.Id, true), ctx));
        Assert.True(NationSystem.WinTerms(w, n, d, mine.Id)[1].Chosen);
        Assert.True(new CommandExecutor().TryExecute(new PeacePostureCommand(me.Id, false), ctx));
        // won: the house is told the terms it set
        n.ScoreReach = NationSystem.SuesAt(n, d) + 1; Year(w, ns);
        Assert.False(n.AtWar);
        Assert.Contains(w.News, x => x.Text.StartsWith($"{d.Name} sues, and takes the terms you set: tribute of {Money.Credits(d.Tribute)} a year for {NationSystem.SubduedTurns} years to your house"));
    }

    // ---------------- D-20: every payment of a peace ----------------

    [Fact]
    public void D20_ThePaymentsThePeaceBoxShows_AreWhatTheTreasuryMoves()
    {
        var w = Rings(); var fs = Fleets(); fs.DeclareWar(w, "vega", "corwin"); var war = w.Wars.Single();
        war.AddScore("vega", 3);
        w.House("corwin")!.Treasury.Credits = 900; w.House("vega")!.Treasury.Credits = 200;
        w.WorldCounters[VentureSystem.ClaimKey("vega", "corwin")] = 40;   // vega's ventures sacked by corwin
        w.WorldCounters[VentureSystem.ClaimKey("corwin", "vega")] = 25;   // and corwin's by vega
        var pays = HousePeace.Payments(w, Content.Fleets, "vega", "corwin", HousePeace.Tribute);
        Assert.Equal(3, pays.Count); Assert.Equal("tribute", pays[0].For);
        int net = pays.Sum(p => p.To == "vega" ? p.Credits : p.From == "vega" ? -p.Credits : 0);
        var (lines, netSays) = HousePeace.PaymentsSay(w, "vega", pays);
        Assert.Equal(3, lines.Count); Assert.StartsWith("Net to your treasury: " + (net > 0 ? "+" : net < 0 ? "−" : "") + Money.Credits(Math.Abs(net)), netSays);
        var goods = pays.SelectMany(p => p.Goods.Select(g => (p, g))).ToList();
        var before = w.House("vega")!.Treasury.Credits; var goodsBefore = goods.Select(x => x.g.good).Distinct().ToDictionary(g => g, g => w.House("vega")!.Treasury.Get(g));
        HousePeace.Conclude(w, fs, Content.Fleets, "vega", "corwin", HousePeace.Tribute, "");
        Assert.Equal(net, w.House("vega")!.Treasury.Credits - before);
        foreach (var (g, was) in goodsBefore) Assert.Equal(goods.Where(x => x.g.good == g).Sum(x => x.p.To == "vega" ? x.g.n : -x.g.n), w.House("vega")!.Treasury.Get(g) - was);
        Assert.Contains(w.History, h => h.Text.StartsWith("House Corwin took the peace for tribute. A truce bound both houses until year"));
    }

    // ---------------- D-21: the mover's say before the chair buys peace ----------------

    [Fact]
    public void D21_BeforeTheChairBuysPeace_TheMoverIsHeard_AndMaySpeakForItOrAskAYearMore()
    {
        // let go: told, then the chair buys at the year's end, and the line says who paid and why it counted as lost
        var (w, ns, _, me, mine, _) = NationsStart(); var n = w.Nation("vashti")!; var d = Content.Nations.Def("vashti")!; var chair = RegionSystem.CapitalHolder(w)!;
        NationSystem.DeclareWar(w, Content.Nations, "vashti", mine.Id); HomeFleets(w, Khans, "khal_orda"); n.ScoreNation = d.Threshold;
        Year(w, ns);
        Assert.True(n.AtWar); Assert.True(NationSystem.ChairAsked(w, "vashti") > 0);
        Assert.Contains(w.News, x => x.Text.StartsWith($"You moved the war with {Counted.Mid(d.Name)}, and it is going to be lost"));
        Assert.Null(NationSystem.ChairSayRefusal(w, n, mine, "year"));
        Year(w, ns);
        Assert.False(n.AtWar);
        Assert.Contains(w.History, h => h.Text.StartsWith($"The war with {Counted.Mid(d.Name)} was lost: they stood ") && h.Text.Contains($"and {d.Threshold} ahead lost it for the Reach.") && h.Text.Contains("who moved the war, said nothing"));

        // a year more: two influence, and the chair waits out that year too
        var (w2, ns2, _, me2, mine2, _) = NationsStart(); var n2 = w2.Nation("vashti")!; var ctx2 = new CommandContext(w2, TestContent.Rng()); w2.Pools[me2.Id].Influence = 5;
        NationSystem.DeclareWar(w2, Content.Nations, "vashti", mine2.Id); HomeFleets(w2, Khans, "khal_orda"); n2.ScoreNation = d.Threshold;
        Year(w2, ns2);
        Assert.True(new CommandExecutor().TryExecute(new ChairPeaceSayCommand(me2.Id, "vashti", "year", Content.Nations), new CommandContext(w2, TestContent.Rng())));
        Assert.Equal(5 - NationSystem.YearMoreCost, w2.Pools[me2.Id].Influence); Assert.True(NationSystem.YearMoreAsked(w2, "vashti"));
        Assert.Equal("you have asked a year more already", NationSystem.ChairSayRefusal(w2, n2, mine2, "year"));
        Assert.True(NationSystem.BuysNextYear(w2, "vashti"));   // the screen says "at the end of next year"
        Year(w2, ns2); Assert.True(n2.AtWar); Assert.False(NationSystem.BuysNextYear(w2, "vashti"));   // the year asked for: "at this year's end"
        Assert.Contains(w2.News, x => x.Text.StartsWith("The chair waits the year you asked for"));
        Year(w2, ns2); Assert.False(n2.AtWar);
        Assert.Contains(w2.History, h => h.Text.Contains("asked a year more, and the year did not turn it"));

        // speak for the peace: it is bought at once
        var (w3, ns3, _, me3, mine3, _) = NationsStart(); var n3 = w3.Nation("vashti")!;
        NationSystem.DeclareWar(w3, Content.Nations, "vashti", mine3.Id); HomeFleets(w3, Khans, "khal_orda"); n3.ScoreNation = d.Threshold;
        Year(w3, ns3);
        NationSystem.ChairSay(w3, Content.Nations, "vashti", mine3.Id, "peace");
        Assert.False(n3.AtWar); Assert.Contains(w3.History, h => h.Text.Contains("who moved the war, accepted the peace"));   // "Accept it", in the chair's box (round 2, H-13)

        // a war moved by another house is lost at once: there is no say of the player's to wait on
        var (w4, ns4, _, _, _, other4) = NationsStart(); var n4 = w4.Nation("vashti")!;
        NationSystem.DeclareWar(w4, Content.Nations, "vashti", other4.Id); HomeFleets(w4, Khans, "khal_orda"); n4.ScoreNation = d.Threshold;
        Year(w4, ns4); Assert.False(n4.AtWar);
        _ = chair; _ = me;
    }

    // ---------------- D-22, D-23: beaten wars and truces ----------------

    [Fact]
    public void D22_AHouseWithNoWorldAndNoHull_SuesAtOnce_OrItsWarEndsWithALine()
    {
        var w = Rings(); var fs = Fleets(); foreach (var id in w.Fleets.Keys.ToList()) w.Fleets.Remove(id);
        At(w, "a", "aurelian", "prime", 3); fs.DeclareWar(w, "aurelian", "corwin");
        w.Holding("corwin_world")!.OwnerId = "aurelian";
        Assert.True(FleetSystem.Beaten(w, "corwin")); Assert.False(FleetSystem.Beaten(w, "aurelian"));
        fs.EndBeatenWars(w);
        Assert.False(w.AtWar("aurelian", "corwin"));
        Assert.Contains(w.History, h => h.Text == "The war between House Aurelian and House Corwin was over: House Corwin had no world and no hull left, and sued for peace.");
        // against the player's house its envoy waits on the player's answer
        var w2 = Rings(); var fs2 = Fleets(); foreach (var id in w2.Fleets.Keys.ToList()) w2.Fleets.Remove(id);
        At(w2, "v", "vega", "tessaly", 3); fs2.DeclareWar(w2, "vega", "corwin"); w2.Holding("corwin_world")!.OwnerId = "vega";
        fs2.EndBeatenWars(w2);
        Assert.True(w2.AtWar("vega", "corwin")); Assert.Contains(FleetSystem.SuingForPeaceFlag, w2.Char("corwin_head")!.Flags);
        Assert.Contains(w2.News, x => x.Text.StartsWith("House Corwin has no world and no hull left to fight with, and sues for peace"));
    }

    [Fact]
    public void D23_APeaceMakesATruce_ShownOnTheHouse_AndBreakingItCostsAndIsWrittenOnTheWar()
    {
        var w = Rings(); var fs = Fleets(); w.Turn = 6;
        fs.DeclareWar(w, "corwin", "vega"); fs.MakePeace(w, "corwin", "vega");
        var t = FleetSystem.Truce(w, "vega", "corwin"); Assert.NotNull(t);
        Assert.Equal(6 + FleetSystem.TruceYears, t!.TruceUntil);
        Assert.Equal($"Truce until year {t.TruceUntil}, by the peace of year {t.EndedYear}", FleetSystem.TruceSays(w, "corwin", "vega"));
        Assert.Contains($"{FleetSystem.TruceLegitimacy} legitimacy", FleetSystem.TruceCostSays(w, "vega", "corwin"));
        Assert.Null(FleetSystem.Truce(w, "vega", "aurelian")); Assert.Equal("", FleetSystem.TruceSays(w, "vega", "aurelian"));
        // broken: the war carries it, the house pays in legitimacy and in every other head's regard
        w.Turn = 7; int legit = w.House("corwin")!.Legitimacy;
        int regard = w.GetRelationship("aurelian_head", "corwin_head")?.Disposition ?? 0;
        fs.DeclareWar(w, "corwin", "vega"); var war = w.Wars.Single();
        Assert.Equal(t.TruceUntil, war.BrokeTruce);
        Assert.Equal(legit - FleetSystem.TruceLegitimacy, w.House("corwin")!.Legitimacy);
        Assert.Equal(regard - FleetSystem.TruceRegard, w.GetRelationship("aurelian_head", "corwin_head")!.Disposition);
        Assert.Contains(w.History, h => h.Text.StartsWith("House Corwin broke the truce with House Vega"));
        Assert.Equal($" It breaks the peace made in year {t.EndedYear}. That peace bound both houses to a truce until year {t.TruceUntil}, and House Corwin pays for breaking it: {FleetSystem.TruceLegitimacy} legitimacy, and every house's head thinks {FleetSystem.TruceRegard} the less of its head.", FleetSystem.PeaceBrokenSays(w, war));   // round 3: the cost is said with the breach
        Assert.Equal(war.Why, war.BrokeTruceWhy);   // the reason is stated
        // a truce ends
        w.Turn = t.TruceUntil + 1; Assert.Null(FleetSystem.Truce(w, "vega", "corwin"));
    }

    [Fact]
    /// <remarks>Round 4, politician W12 ("no peace ever holds"): a house that hated the player past bearing used to break the truce at once,
    /// for 3 legitimacy. A truce now binds however its head thinks; only blood shed since the peace frees the house that is owed it.</remarks>
    public void D23_AHostileHouse_KeepsATruce_HoweverItHates_UnlessBloodWasShedSinceThePeace()
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1); var fs = new FleetSystem(content.Fleets, content.Holdings); w.Turn = 3;
        fs.DeclareWar(w, "corwin", "vega"); fs.MakePeace(w, "corwin", "vega"); Assert.NotNull(FleetSystem.Truce(w, "corwin", "vega"));
        int appetite = (int)Math.Round(-60 / Math.Max(0.25, w.Difficulty));
        w.Relationship("corwin_lucan", "vega_marcus").Disposition = appetite - 10;   // would make war, but for the truce
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.False(w.AtWar("corwin", "vega"));
        w.Relationship("corwin_lucan", "vega_marcus").Disposition = -100;             // past bearing: the truce still binds
        foreach (var pools in w.Pools.Values) pools.Regenerate();
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.False(w.AtWar("corwin", "vega"));
        // blood shed since the peace, owed to Corwin: it breaks the truce, says why, and pays
        w.Feuds.Add(new BloodFeud { Id = "feud_t", WrongedId = "corwin", OwingId = "vega", VictimId = "x", VictimName = "Iona Corwin", How = "knife", Since = w.Turn });
        int legit = w.House("corwin")!.Legitimacy;
        foreach (var pools in w.Pools.Values) pools.Regenerate();
        new NpcAi().Act(new CommandExecutor(), new CommandContext(w, TestContent.Rng()), null, null, content.Fleets);
        Assert.True(w.AtWar("corwin", "vega")); var war = w.Wars.Single(x => x.Between("corwin", "vega"));
        Assert.True(war.BrokeTruce > 0); Assert.Equal($"for the blood of Iona Corwin, killed in year {w.Turn}, since the peace", war.BrokeTruceWhy);
        Assert.True(w.House("corwin")!.Legitimacy <= legit - FleetSystem.TruceLegitimacy);
    }

    // ---------------- D-24 to D-26: sieges ----------------

    private static (World w, FleetSystem fleets, Holding h, Siege s) Besieging(int hulls = 6, int turns = 1, int required = 5)
    {
        var root = ContentLocator.FindContentDir(); var content = ContentLoader.LoadFromDirectory(root);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(root, "academy_crucible"), 1); var fleets = new FleetSystem(content.Fleets, content.Holdings);
        fleets.DeclareWar(w, "vega", "corwin"); w.Fleets.Remove("fleet_corwin");
        var f = w.Fleets["fleet_vega"]; f.SystemId = "anvil"; f.Strength = hulls; f.Ships.Clear(); f.Readiness = 100; f.DestinationId = "";
        var h = w.Holding("corwin_forge")!; var s = new Siege { HoldingId = h.Id, BesiegerId = "vega", Turns = turns, Required = required }; w.Sieges[h.Id] = s;
        w.House("vega")!.Treasury.Manpower = 50; w.House("vega")!.Treasury.Credits = 100;
        return (w, fleets, h, s);
    }

    [Fact]
    public void D24_D26_TheStormOrdered_IsRolledAtTheFigureShown_AndItsReportSaysWhatTheBlockadeDidAfter()
    {
        bool sawThrown = false;
        for (int turn = 1; turn <= 40; turn++)
        {
            var (w, fleets, h, s) = Besieging();
            w.Turn = turn; var ctx = new CommandContext(w, TestContent.Rng());
            int shown = fleets.SiegeChoices(w, h, "vega").Single(c => c.Way == FleetSystem.Storm).Chance;
            Assert.True(new CommandExecutor().TryExecute(new SiegeOrderCommand(w.ProtagonistId, h.Id, FleetSystem.Storm, fleets), ctx));
            Assert.Equal(shown, s.OrderedChance); Assert.Equal(6, s.OrderedHulls);
            w.Fleets["fleet_vega"].Readiness = 60;   // the crews tire before the turn: the same hulls, so the figure given stands
            int newsBefore = w.News.Count;
            fleets.ResolveConquests(w);
            var told = w.News.Skip(newsBefore).Where(x => x.Text.Contains(h.Name) && x.Text.Contains("storm")).ToList();
            var one = Assert.Single(told);   // one report: the storm's result, with what came after it
            Assert.Contains($"at {shown} in 100", one.Text); Assert.DoesNotContain("when the order was given", one.Text);
            if (w.Counter(FleetSystem.StormsFailedCounter) == 1)
            {
                Assert.Contains(one.Text.Contains("But the blockade held") ? "But the blockade held" : $"The blockade goes on: the siege stands at 2 of 5 years spent, falls {FleetSystem.FallsWhen(w, s)}.", one.Text);
                if (h.OwnerId == "corwin")
                {
                    sawThrown = true;
                    // D-25: the sums after the storm are of the fleets as they stand, with the storm that was thrown back
                    var sums = fleets.SiegeChoices(w, h, "vega").Single(c => c.Way == FleetSystem.Storm).Sums;
                    Assert.StartsWith($"The last storm, in year {Math.Max(1, turn - 1)}, was thrown back at {shown} in 100", sums);
                    Assert.Contains($"{Counted.Hulls(w.Fleets["fleet_vega"].Strength)} at readiness {w.Fleets["fleet_vega"].Readiness}", sums);
                }
            }
        }
        Assert.True(sawThrown);
        // hulls lost or come since the order: the figure is reckoned again, and the report says why it changed
        var (w2, fleets2, h2, s2) = Besieging(); w2.Turn = 3;
        new CommandExecutor().TryExecute(new SiegeOrderCommand(w2.ProtagonistId, h2.Id, FleetSystem.Storm, fleets2), new CommandContext(w2, TestContent.Rng()));
        int was = s2.OrderedChance; w2.Fleets["fleet_vega"].Strength = 9;
        int news = w2.News.Count; fleets2.ResolveConquests(w2);
        var said = w2.News.Skip(news).Single(x => x.Text.Contains(h2.Name) && x.Text.Contains("storm")).Text;
        Assert.Contains($"(it was {was} in 100 when the order was given, with 6 hulls over it; 9 made it)", said);
    }

    // ---------------- D-27: the governor of a taken world ----------------

    [Fact]
    public void D27_AWorldTaken_IsGovernedNoMoreByTheHouseItWasTakenFrom()
    {
        var (w, fleets, h, s) = Besieging(turns: 4, required: 5);
        var gov = w.House("corwin")!.Members.Select(w.Char).First(c => c is { Alive: true })!; h.GovernorId = gov.Id;
        int news = w.News.Count; fleets.ResolveConquests(w);
        Assert.Equal("vega", h.OwnerId);
        Assert.Equal("", h.GovernorId);   // the player's house names its own
        Assert.Contains(w.News.Skip(news), x => x.Text.Contains($"{gov.Name} governs it no more: name a governor of your house."));
        // another house names its ablest at once
        var w2 = Rings(); var keep = w2.Holding("corwin_world")!; keep.OwnerId = "aurelian";
        w2.Characters["aurelian_kin"] = new Character { Id = "aurelian_kin", Name = "Livia", HouseId = "aurelian", Age = 30, Alive = true }; w2.House("aurelian")!.Members.Add("aurelian_kin");
        Vacancies.Taken(w2, keep, "corwin_head");
        Assert.NotEqual("corwin_head", keep.GovernorId); Assert.Equal("aurelian", w2.Char(keep.GovernorId)?.HouseId);
    }

    // ---------------- D-07 (squadrons), D-28 (the intruder's hulls) ----------------

    [Fact]
    public void D07_ANewSquadron_IsNamedWithoutTheHouse_AndNeverTwiceAlike()
    {
        var w = Rings(); var house = w.House("corwin")!; var names = new List<string>();
        for (int i = 0; i < FleetNames.Epithets.Length + 1; i++)
        {
            string name = FleetNames.Squadron(w, house); names.Add(name);
            Assert.DoesNotContain(house.Name, name); Assert.DoesNotContain("Corwin", name); Assert.Contains("Squadron", name);
            At(w, "sq" + i, house.Id, "mid1", 1).Name = name;
        }
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.EndsWith(" Squadron II", names[^1]);
        Assert.Equal(FleetNames.Squadron(Rings(), house), names[0]);   // the same house starts at the same place
    }

    [Fact]
    public void D28_TheUnfamiliarSails_NeedTheIntrudersHouseToHaveHulls()
    {
        var ev = Content.Events.First(e => e.Id == "the_unfamiliar_sails");
        var role = ev.Roles.Single(r => r.Name == "intruder");
        Assert.Contains(role.Constraints, c => c is FleetStrengthCondition f && f.Role == "intruder" && f.Op == CompareOp.Gte && f.Value >= 1);
    }

    // ---------------- helpers ----------------

    private static (World w, TurnController tc, House house, Character me, CommandContext ctx) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); var me = w.Protagonist!;
        return (w, tc, w.House(me.HouseId)!, me, new CommandContext(w, TestContent.Rng()));
    }

    private static (World w, NationSystem ns, FleetSystem fs, Character me, House mine, House other) NationsStart(int seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations); w.Turn = 3;
        foreach (var x in w.Nations) { x.Disposition = 50; if (x.Ruler != null) { x.Ruler.Nature = "mild"; x.Ruler.Age = 30; } }
        var mine = w.House(w.Protagonist!.HouseId)!; var other = w.Houses.Values.Where(h => w.OfTheReach(h.Id) && h.Id != mine.Id).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        return (w, ns, fs, w.Protagonist!, mine, other);
    }
    private static Fleet Post(World w, string id, string houseId, string systemId, int hulls)
    { var f = new Fleet { Id = id, Name = "the " + id, OwnerId = houseId, SystemId = systemId, Strength = hulls, Supply = 100, Readiness = 100, Loyalty = 80 }; w.Fleets[id] = f; return f; }
    private static void Year(World w, NationSystem ns) { w.Turn++; ns.Tick(w); }
    private static void HomeFleets(World w, string house, string systemId) { foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == house)) { f.SystemId = systemId; f.DestinationId = ""; f.Eta = 0; } }

    /// <summary>The player's house at war with another, a fleet of each in the same system, the battle joined (or fought, with
    /// <paramref name="hand"/> off), as WishBattleATests sets it.</summary>
    private static (World w, TurnController tc, House mine, House foe, Fleet ours, Fleet theirs) JoinedAtSea(bool hand = true, int seed = 7, int ourHulls = 0, int theirHulls = 0)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), (ulong)seed);
        var tc = new TurnController(w, Content); tc.BeginTurn(); tc.Fleets.HandBattles = hand;
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        w.Joined.Clear();
        var ours = w.Fleets.Values.Where(f => f.OwnerId == mine.Id && !f.Moving && !f.IsAway).OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var theirs = w.Fleets.Values.Where(f => f.OwnerId != mine.Id && !World.Outsider(f.OwnerId) && !w.Foreign(f.OwnerId) && w.House(f.OwnerId) != null && !f.IsAway && f.SystemId != ours.SystemId)
            .OrderByDescending(f => f.Strength).ThenBy(f => f.Id, StringComparer.Ordinal).First();
        var foe = w.House(theirs.OwnerId)!;
        if (ourHulls > 0) { ours.Ships.Clear(); ours.Strength = ourHulls; }
        if (theirHulls > 0) { theirs.Ships.Clear(); theirs.Strength = theirHulls; }
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.Id != ours.Id && f.SystemId == ours.SystemId)) f.SystemId = w.Galaxy!.Neighbors(ours.SystemId).First();
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == foe.Id && f.Id != theirs.Id && f.SystemId == ours.SystemId)) f.SystemId = w.Galaxy!.Neighbors(ours.SystemId).First();
        theirs.SystemId = ours.SystemId; theirs.DestinationId = ""; theirs.Eta = 0; theirs.Voyage = 0;
        var adm = w.Char(ours.AdmiralId) ?? me; ours.AdmiralId = adm.Id;
        adm.Flags.Remove(FleetSystem.FrontFlag); adm.Flags.Remove(FleetSystem.FlagFlag);
        tc.Fleets.DeclareWar(w, mine.Id, foe.Id);
        foreach (var war in w.Wars.Where(x => !x.Between(mine.Id, foe.Id)).ToList()) w.Wars.Remove(war);
        tc.Fleets.ResolveBattles(w, WorldBuilder.RngFor(w));
        return (w, tc, mine, foe, ours, theirs);
    }
}
