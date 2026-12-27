using System.Text.RegularExpressions;
using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;
using Xunit.Abstractions;

namespace Praetoria.Tests;

/// <summary>Round 2 of the persona loop, brief G (the battle): the ground capped at a quarter so an even fight at home is close, the staff's
/// chance as a read, houses that seek close battles, a battle of the player's that waits a year when left unfought, prose that follows the
/// cards and the round, names kept for life, the read that says "favours" only of a settled habit, the multipliers said as what they do,
/// a one-on-one that costs the beaten side its burning hull, and the beaten side's fall back to a port, or its shelter, or its scattering.</summary>
public class R2BattleGTests
{
    private readonly ITestOutputHelper _out;
    public R2BattleGTests(ITestOutputHelper output) => _out = output;
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static FleetSystem Fleets() => new(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction);

    // ---------------- G-02: the ground capped; the chance as a read; houses that seek a close battle ----------------

    [Fact]
    public void G02_TheGroundIsAQuarterAtMost_SoEqualFleetsAtHomeAreACloseFight()
    {
        var (w, fs, mine, foe, seat) = AtHome(4, 4);
        var h = w.Holdings.Values.First(x => x.OwnerId == mine.Id && x.SystemId == seat && x.IsPlanet);
        var works = Content.Holdings.Buildings.Where(b => b.Defense > 0).OrderByDescending(b => b.Defense).First();
        if (!h.Buildings.Contains(works.Id)) h.Buildings.Add(works.Id);   // works that would have given the line +85% before
        Assert.True(Content.Fleets.DefenderBonus + fs.Defense(w, seat, mine.Id) > 0.25 + 1e-9);
        Assert.Equal(0.25, fs.GroundBonus(w, seat, mine.Id), 6);
        Assert.Equal("its own ground +25%; its works hold the walls, not the line", fs.GroundSays(w, seat, mine.Id));
        var b = fs.Engage(w, seat, mine.Id, foe.Id, 11);
        Assert.Equal(mine.Id, b.Defender.HouseId);
        Assert.Equal(1.25, b.Defender.Weight() / b.Attacker.Weight(), 2);
        Assert.Contains(b.Notes, n => n.Contains("its works hold the walls, not the line"));
        int defender = 100 - b.Chance;
        Assert.InRange(defender, 55, 72);   // round 2: "+85% turned an even 4 against 4 into a 98"
        // and so it plays: fought out many times by the admirals, the holder wins about as often as the staff says
        int held = 0, n = 600;
        for (int i = 0; i < n; i++) { var x = fs.Engage(w, seat, mine.Id, foe.Id, (ulong)(1000 + 7919 * i)); fs.FightOutAlone(x); if (FleetSystem.WinnerOf(x) == mine.Id) held++; }
        _out.WriteLine($"staff {defender}, measured {100.0 * held / n:0}");
        Assert.InRange(held / (double)n, 0.52, 0.75);
    }

    [Fact]
    public void G02_TheChanceIsARead_ByWhatTheOtherAdmiralPlays_TheSameEachTimeItIsAsked()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(hand: true, ourHulls: 5, theirHulls: 5);
        var b = w.Joined.Single();
        var span = tc.Fleets.SpanOf(w, b, mine.Id);
        int staff = b.Attacker.HouseId == mine.Id ? b.Chance : 100 - b.Chance;
        Assert.Equal(staff, span.About);   // before the first shot, the one figure every screen shows
        Assert.NotEmpty(span.ByCard);
        Assert.All(span.ByCard, x => Assert.InRange(x.Chance, 1, 99));
        Assert.True(span.Low.Chance <= span.About + 1 && span.High.Chance >= span.About - 1);
        var again = Fleets().SpanOf(w, b, mine.Id);
        Assert.Equal(span.ByCard.Select(x => (x.Tactic, x.Chance)), again.ByCard.Select(x => (x.Tactic, x.Chance)));   // drawn from the battle, not the clock
        var adm = b.Other(mine.Id).CommanderId is { Length: > 0 } id ? w.Char(id) : null;
        string says = BattleProse.SpanSays(span, adm);
        _out.WriteLine(says);
        Assert.Matches(@"^about \d+ in 100(: \d+ if (he|she|they|their captains) [a-z ]+, \d+ if (he|she|they|their captains) [a-z ]+)?$", says);
        // the words for each card, for a man, a woman and the captains
        var him = new Character { Id = "x", Name = "X", Sex = "male" }; var her = new Character { Id = "y", Name = "Y", Sex = "female" };
        Assert.Equal("he keeps the line", BattleProse.Plays(him, BattleTactics.Line));
        Assert.Equal("she presses", BattleProse.Plays(her, BattleTactics.Press));
        Assert.Equal("their captains board", BattleProse.Plays(null, BattleTactics.Boarding));
        var made = new FleetSystem.ChanceSpan(55, new List<(string, int, double)> { (BattleTactics.Line, 45, 1), (BattleTactics.Press, 65, 1) });
        Assert.Equal("about 55 in 100: 45 if he keeps the line, 65 if he presses", BattleProse.SpanSays(made, him));
        Assert.Equal("about 55 in 100", BattleProse.SpanSays(new FleetSystem.ChanceSpan(55, new List<(string, int, double)> { (BattleTactics.Line, 55, 1), (BattleTactics.Press, 56, 1) }), him));
        // the window says the figure and the span in one line: "The staff gives you about 55 in 100 of holding the field: 45 if he keeps..."
        Assert.Equal("45 if he keeps the line, 65 if he presses", BattleProse.SpanBy(made, him));
        Assert.Equal("", BattleProse.SpanBy(new FleetSystem.ChanceSpan(55, new List<(string, int, double)> { (BattleTactics.Line, 55, 1) }), him));
    }

    [Fact]
    public void G02_AHouseSeeksACloseBattle_GathersForOne_AndHoldsBackFromAHopelessOne_UnlessItsAdmiralMisjudges()
    {
        var (w, fs, mine, foe, seat) = AtHome(4, 1);
        var ai = new NpcAi { ShipClasses = Content.ShipClasses, Staff = fs };
        var head = Economy.HeadOf(w, foe)!; head.NatureTraits.Clear(); head.Skills["tactics"] = 5;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == foe.Id).ToList()) w.Fleets.Remove(f.Id);
        string near = w.Galaxy!.Neighbors(seat).OrderBy(x => x, StringComparer.Ordinal).First();
        var big = Post(w, "g_big", foe.Id, near, 12); var mid = Post(w, "g_mid", foe.Id, near, 6); var small = Post(w, "g_small", foe.Id, near, 3);
        var ready = new List<Fleet> { big, mid, small };
        var (go, gather, _) = ai.Muster(w, foe.Id, head, ready, seat);
        var sent = Assert.Single(go); Assert.Empty(gather);
        int chance = fs.OddsAt(w, foe.Id, new[] { sent }, seat)!.Chance;
        _out.WriteLine($"sent {sent.Id} at {chance}; the largest would have been {fs.OddsAt(w, foe.Id, new[] { big }, seat)!.Chance}");
        Assert.InRange(chance, NpcAi.SeekLow, NpcAi.SeekHigh);   // not the twelve, at 99 in 100
        // too weak apart, enough together: those elsewhere gather where the largest lies
        foreach (var f in ready) w.Fleets.Remove(f.Id);
        string far = w.Galaxy.Neighbors(near).Where(x => x != seat).OrderBy(x => x, StringComparer.Ordinal).First();
        var a = Post(w, "g_a", foe.Id, near, 3); var c = Post(w, "g_c", foe.Id, far, 3);
        var (go2, gather2, at) = ai.Muster(w, foe.Id, head, new List<Fleet> { a, c }, seat);
        Assert.Empty(go2); Assert.Equal(c.Id, Assert.Single(gather2).Id); Assert.Equal(near, at);
        // too weak all told: it holds, and the soak counts it
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.SystemId == seat)) { f.Ships.Clear(); f.Strength = 12; }
        int before = w.Counter(NpcAi.HeldBackCounter);
        var (go3, gather3, _) = ai.Muster(w, foe.Id, head, new List<Fleet> { a, c }, seat);
        Assert.Empty(go3); Assert.Empty(gather3); Assert.Equal(before + 1, w.Counter(NpcAi.HeldBackCounter));
        // a proud head of little tactics misjudges: he reads the odds NpcAi.MisjudgeBy the better (round 3: before, he went as he was, into
        // battles of 1 in 100). Into a battle thrown away he still does not go ...
        head.NatureTraits.Add("Proud"); head.Skills["tactics"] = 2;
        Assert.True(NpcAi.Misjudges(w, head, a));
        int hopeless = fs.OddsAt(w, foe.Id, new List<Fleet> { a, c }, seat, seeAll: true)!.Chance;
        _out.WriteLine($"a and c together against twelve: {hopeless}");
        Assert.True(hopeless + NpcAi.MisjudgeBy < NpcAi.SeekLow);
        var (go4, gather4, _) = ai.Muster(w, foe.Id, head, new List<Fleet> { a, c }, seat);
        Assert.Empty(go4); Assert.Empty(gather4);
        // ... but into one the staff would not send him to, he does: the weaker side still comes, now and then
        int held = 12;
        for (; held > 1; held--)
        {
            foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id && f.SystemId == seat)) f.Strength = held;
            int truth = fs.OddsAt(w, foe.Id, new[] { a }, seat, seeAll: true)!.Chance;
            if (truth < NpcAi.SeekLow && truth + NpcAi.MisjudgeBy >= NpcAi.SeekLow) break;
        }
        var (go5, _, _) = ai.Muster(w, foe.Id, head, new List<Fleet> { a, c }, seat);
        _out.WriteLine($"against {held}: a alone at {fs.OddsAt(w, foe.Id, new[] { a }, seat, seeAll: true)!.Chance}");
        Assert.Equal(a.Id, Assert.Single(go5).Id);
        head.NatureTraits.Remove("Proud"); head.Skills["tactics"] = 5;
        var (go6, _, _) = ai.Muster(w, foe.Id, head, new List<Fleet> { a, c }, seat);
        Assert.Empty(go6);   // the staff's own reading does not send an admiral who does not misjudge (he gathers, or holds)
    }

    // ---------------- G-03: "fight them yourself" is not ignored ----------------

    [Fact]
    public void G03_ABattleLeftUnfought_WithFightThemYourself_WaitsAYear_ThenTheAdmiralFightsIt()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(hand: true);
        var b = w.Joined.Single(); int turn = w.Turn;
        Assert.Contains("waits through the turn of the year", Assert.Single(tc.Questions, q => q.Question!.Kind == Questions.Battle).Question!.Lapse);
        tc.EndTurn();
        Assert.Same(b, Assert.Single(w.Joined)); Assert.True(b.Carried); Assert.Empty(b.Rounds);   // not fought for the player as the year turned
        Assert.DoesNotContain(w.Battles, x => x.Involves(mine.Id) && x.Turn > turn);
        tc.BeginTurn();
        Assert.Same(b, Assert.Single(w.Joined));   // nor as the next opens: it is the player's, to fight now
        Assert.Contains("waited a year already", Assert.Single(tc.Questions, q => q.Question!.Kind == Questions.Battle).Question!.Lapse);
        Assert.Null(tc.Fleets.PlayRefusal(w, b, mine.Id, BattleTactics.Press));
        tc.EndTurn();
        Assert.Empty(w.Joined);   // left a second year, the admiral fights it
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(turn + 1, rec.Year);   // the year it was fought in
        Assert.Contains(rec.Notes, n => n.StartsWith("The battle waited through the turn of the year"));
    }

    [Fact]
    public void G03_ACarriedBattle_CanBeFoughtByHand_InTheYearItWasCarriedInto()
    {
        var (w, tc, mine, _, _, _) = Joined(hand: true);
        var b = w.Joined.Single(); int turn = w.Turn;
        tc.EndTurn(); tc.BeginTurn();
        while (w.Joined.Contains(b)) Assert.NotNull(tc.Fleets.PlayRound(w, b, mine.Id, tc.Fleets.Hand(w, b.Side(mine.Id)).First(t => t != BattleTactics.Withdraw)));
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(turn + 1, rec.Year);
    }

    // ---------------- G-04: the prose follows the cards and the round ----------------

    [Fact]
    public void G04_EveryCardPair_AndEveryResult_IsToldOfTheRightSide()
    {
        var words = Content.ShipClasses.Words;
        var cards = BattleTactics.Cards.Select(c => c.Id).ToList();
        var mineNames = new List<string> { "Mine0", "Mine1", "Mine2" }; var theirNames = new List<string> { "Theirs0", "Theirs1", "Theirs2" };
        int told = 0;
        foreach (var mine in cards)
            foreach (var theirs in cards)
                foreach (int outcome in new[] { 1, 0, -1 })
                    foreach (bool attacks in new[] { true, false })
                    {
                        int edge = BattleTactics.Edge(mine, theirs);
                        int lostMine = outcome < 0 ? 1 : 0, lostTheirs = outcome > 0 ? 1 : 0;
                        var r = new BattleRound
                        {
                            N = 1, AttackerTactic = attacks ? mine : theirs, DefenderTactic = attacks ? theirs : mine, Edge = attacks ? edge : -edge,
                            AttackerLost = attacks ? lostMine : lostTheirs, DefenderLost = attacks ? lostTheirs : lostMine,
                            AttackerStruck = 1, DefenderStruck = 1, AttackerDamage = 0.4, DefenderDamage = 0.4,
                        };
                        Assert.Equal(outcome, BattleProse.Outcome(r, attacks));
                        string text = BattleProse.Round(words, "battle:test:" + told, r, attacks, mineNames, theirNames, 0, 0);
                        told++;
                        string at = $"{mine} against {theirs}, outcome {outcome}: {text}";
                        Assert.DoesNotContain("fell back", text);
                        if (theirs != BattleTactics.Line) Assert.DoesNotContain("their line", text, StringComparison.OrdinalIgnoreCase);
                        if (mine != BattleTactics.Line) Assert.DoesNotContain("your line", text, StringComparison.OrdinalIgnoreCase);
                        Assert.False(text.Contains("{"), at);
                        // the cards' sentence never gives the round to the side that did not have the better of it
                        if (mine != BattleTactics.Withdraw && theirs != BattleTactics.Withdraw)
                        {
                            string key = BattleProse.CardKey(mine, theirs, edge, outcome);
                            var against = outcome < 0 ? new[] { "win", "edge_beaten", $"{mine}>{theirs}" } : outcome > 0 ? new[] { "lose", "edge_lost", $"{mine}<{theirs}" } : Array.Empty<string>();
                            Assert.DoesNotContain(key, against);
                            foreach (var k in against) foreach (var line in words.Rounds.GetValueOrDefault(k) ?? new()) Assert.False(text.Contains(line), $"{at} [{k}]");
                        }
                        // the hulls lost are named on their own side
                        foreach (var sentence in Regex.Split(text, @"(?<=\.)\s+"))
                        {
                            if (sentence.Contains("the Theirs0") || sentence.Contains("The Theirs0")) Assert.True(sentence.Contains("theirs") || sentence.Contains("their"), at);
                            if (sentence.Contains("the Mine0") || sentence.Contains("The Mine0")) Assert.False(sentence.Contains("theirs"), at);
                        }
                    }
        Assert.Equal(cards.Count * cards.Count * 6, told);
        // a hull hit in a round after the one it was first hit in is hit again, not "hit" afresh
        var hitAgain = new BattleRound { N = 2, AttackerTactic = "press", DefenderTactic = "press", AttackerDamage = 0.6, DefenderDamage = 0.6, AttackerStruck = 0.3, DefenderStruck = 0.3 };
        string twice = BattleProse.Round(words, "battle:again", hitAgain, true, mineNames, theirNames, 0, 0, myDamageBefore: 0.3, theirDamageBefore: 0.3);
        Assert.Contains(words.Rounds["yours_hit_again"], l => twice.Contains(l.Replace("{hull}", "The Mine0")));
    }

    // ---------------- G-05: a hull keeps its name ----------------

    [Fact]
    public void G05_TheNames_AreManyAndNoneIsAMan()
    {
        var names = Content.ShipClasses.Words.HullNames.Values.SelectMany(l => l).ToList();
        Assert.True(names.Distinct().Count() >= 200, $"{names.Distinct().Count()} names");
        Assert.Equal(names.Count, names.Distinct().Count());
        string[] men = { "Cato", "Gracchus", "Scipio", "Camillus", "Fabius", "Cincinnatus", "Brutus", "Agrippa", "Marius", "Sulla", "Pompey", "Crassus", "Regulus",
            "Flaminius", "Aemilius", "Drusus", "Germanicus", "Corbulo", "Vespasian", "Trajan", "Severus", "Aurelian", "Stilicho", "Belisarius", "Castor", "Pollux", "Merlin" };
        Assert.Empty(names.Intersect(men));
    }

    [Fact]
    public void G05_NoHullIsNamedLikeAHouse_ASquadron_ANation_AnOfficeOrAPlace()
    {
        var names = Content.ShipClasses.Words.HullNames.Values.SelectMany(l => l).ToHashSet(StringComparer.Ordinal);
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var taken = Praetoria.Core.Commands.FleetNames.Epithets
            .Concat(w.Houses.Values.Select(h => h.Name))
            .Concat(Content.Nations.Defs.Select(n => n.Name))
            .Concat(Content.Offices.Defs.Select(o => o.Name)).Concat(Content.Offices.Rungs.Select(r => r.Name))
            .Concat(w.Galaxy!.Systems.Values.Select(s => s.Name)).Concat(w.Holdings.Values.Select(h => h.Name))
            .SelectMany(s => s.Replace("'s", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(names.Where(n => taken.Contains(n)).OrderBy(n => n, StringComparer.Ordinal));   // "the Ardent was sunk" read as a squadron, "the Consul" as a man
    }

    [Fact]
    public void G05_AHullKeepsItsName_NoTwoAfloatShareOne_AndASunkNameIsNotGivenAgainSoon_NorEverByItsHouse()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        tc.Fleets.NameHulls(w);
        var afloat = w.HullRolls.Values.SelectMany(r => r.Names.Values.SelectMany(l => l)).ToList();
        Assert.Equal(w.Fleets.Values.Sum(f => HullBook.Counts(f, "frigate").Values.Sum()), afloat.Count);
        Assert.Equal(afloat.Count, afloat.Distinct().Count());
        Assert.DoesNotContain("", afloat);
        var f0 = w.Fleets.Values.Where(f => f.Ships.Values.Any(v => v >= 2)).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        var cls = f0.Ships.Where(k => k.Value >= 2).OrderBy(k => k.Key, StringComparer.Ordinal).First().Key;
        string first = HullBook.Name(w, f0.Id, cls, 0);
        tc.EndTurn(); tc.BeginTurn(); tc.Fleets.NameHulls(w);
        if (w.Fleets.ContainsKey(f0.Id) && HullBook.Counts(f0, "frigate").GetValueOrDefault(cls) > 0) Assert.Equal(first, HullBook.Name(w, f0.Id, cls, 0));   // kept for life
        // a hull sunk: its name leaves the roll, and no new hull of its house ever takes it; another house may, twenty years on
        var house = f0.OwnerId; var other = w.Houses.Keys.First(h => h != house);
        string sunk = HullBook.Name(w, f0.Id, cls, HullBook.Counts(f0, "frigate")[cls] - 1);
        HullBook.Retire(w, house, new[] { sunk }, w.Turn);
        f0.Ships[cls] -= 1; if (f0.Ships[cls] == 0) f0.Ships.Remove(cls); f0.Recount();
        tc.Fleets.NameHulls(w);
        Assert.DoesNotContain(sunk, w.HullRolls.Values.SelectMany(r => r.Names.Values.SelectMany(l => l)));
        Assert.Contains(sunk, HullBook.Taken(w, house)); Assert.Contains(sunk, HullBook.Taken(w, other));
        w.Turn += HullBook.RestYears + 1;
        Assert.Contains(sunk, HullBook.Taken(w, house)); Assert.DoesNotContain(sunk, HullBook.Taken(w, other));
        // a whole list given out: the next is joined to a second name, and only past all of those comes round with a number, still unique
        var words = Content.ShipClasses.Words; var taken = new HashSet<string>(words.HullNames["corvette"]);
        Assert.Contains(HullBook.Fresh(house, "corvette", words, taken).Split(' ')[^1], taken);
        foreach (var s in words.HullSeconds["corvette"]) foreach (var n in words.HullNames["corvette"]) taken.Add(s.Replace("{n}", n));
        Assert.EndsWith(" II", HullBook.Fresh(house, "corvette", words, taken));
    }

    [Fact]
    public void G05_InABattle_EachSidesNamesAreItsOwn_AndTheSunkAreRetired()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(hand: false, ourHulls: 8, theirHulls: 8);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        var all = rec.AttackerNames.Concat(rec.DefenderNames).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        var sunk = rec.AttackerNames.Take(rec.AttackerLost).Concat(rec.DefenderNames.Take(rec.DefenderLost)).ToList();
        var afloat = w.HullRolls.Values.SelectMany(r => r.Names.Values.SelectMany(l => l)).ToHashSet();
        Assert.All(sunk, n => { Assert.DoesNotContain(n, afloat); Assert.Contains(w.HullsLost, x => x.Name == n); });
    }

    // ---------------- G-06: "favours" only of a settled habit ----------------

    [Fact]
    public void G06_TheReadSaysFavours_OnlyOfTheLikeliestCard_AtFourInTenOrMore()
    {
        Assert.Equal("Their admiral has no settled habit: boarding at most, about 2 in 10", new FleetSystem.BattleRead("boarding", 2, 0.3, new()).Says);
        Assert.Equal("Their admiral favours boarding (about 5 in 10)", new FleetSystem.BattleRead("boarding", 5, 0.3, new()).Says);
        Assert.Equal("Their captains have no settled habit: perhaps the press, about 4 in 10", new FleetSystem.BattleRead("press", 4, 0.3, new(), Led: false, Likeliest: false).Says);
        var (w, tc, mine, _, _, _) = Joined(hand: true);
        var read = tc.Fleets.ReadOf(w, w.Joined.Single(), mine.Id);
        Assert.Equal(read.Settled, read.Says.Contains("favour"));
        Assert.Matches(@"^Their (admiral|captains) (favours?|has|have|looks?) ", read.Says);
    }

    // ---------------- G-07: the multipliers said as what they do; strength and damage ----------------

    [Fact]
    public void G07_ACardsMultiplier_IsSaidAsWhatItDoes_AndASideBringsStrengthAndTakesDamage()
    {
        string press = BattleProse.Blow(true, 3.2, BattleTactics.Press, 3.84, 0, 1, 2.0, 0.3);
        Assert.Contains("their Press adds a fifth: ×1.2", press); Assert.Contains("3.8 damage", press); Assert.StartsWith("Your fire 3.2", press);
        Assert.Contains("your Skirmish lets 0.7 of it through", BattleProse.Blow(false, 2, BattleTactics.Skirmish, 1.4, 0.5, 0, 2.0, 1.9));
        Assert.Contains("their Line takes it all: ×1", BattleProse.Blow(true, 2, BattleTactics.Line, 2, 0, 1, 2, 0));
        Assert.Contains("lets half of it through: ×0.5", BattleProse.Blow(true, 2, BattleTactics.Withdraw, 1, 0, 0, 2, 1));
        Assert.Contains("strength", BattleProse.Rule); Assert.Contains("damage", BattleProse.Rule);
        Assert.DoesNotContain("weigh", BattleProse.Rule); Assert.DoesNotContain("harm", BattleProse.Rule);
        Assert.Contains("0.5 to 1.5", BattleProse.Rule);
        var (w, tc, mine, _, _, _) = Joined(hand: true);
        var working = FleetSystem.ChanceWorking(w, w.Joined.Single(), mine.Id);
        Assert.StartsWith("Your side brings strength", working[0]);
        Assert.DoesNotContain(working, l => l.Contains("weighs"));
    }

    // ---------------- G-08: a one-on-one that sinks nothing still costs the beaten side ----------------

    [Fact]
    public void G08_TheSideThatGivesWay_LosesTheHullItCarriesDamageOn()
    {
        // the dice run 0.5 to 1.5, so whether a light exchange leaves the beaten hull burning past the line differs by seed: across seeds,
        // every day lost with both lines standing either costs the burning hull, or left it below the line; and some seed shows the loss
        // (the merge of round 2 moved the draws of seed 7 under the line, so the test looks across seeds rather than at one)
        bool seen = false;
        for (int seed = 1; seed <= 24 && !seen; seed++)
        {
            var (w, tc, mine, foe, ours, theirs) = Joined(hand: true, seed: seed, ourHulls: 1, theirHulls: 1);
            var b = w.Joined.Single();
            var us = b.Side(mine.Id); var them = b.Other(mine.Id);
            us.Command = 0.1; them.Command = 0.4;   // blows too light to sink a hull in three rounds: only the damage tells
            foreach (var t in new[] { BattleTactics.Line, BattleTactics.Skirmish, BattleTactics.Press })
                if (w.Joined.Contains(b)) tc.Fleets.PlayRound(w, b, mine.Id, t);
            Assert.Empty(w.Joined);
            var rec = w.Battles.Last(x => x.Involves(mine.Id));
            if (rec.Rounds.Sum(r => r.AttackerLost + r.DefenderLost) != 0 || rec.Withdrew != "" || rec.WinnerId != foe.Id) continue;   // not the case
            if (rec.LeftBehind.Length == 0)
            {
                Assert.True(us.Damage < FleetSystem.BurningAt * us.Worth[0], $"seed {seed}: {us.Damage} carried, and no hull left behind");
                Assert.Equal(0, rec.LostBy(mine.Id));
                continue;
            }
            seen = true;
            Assert.Equal(1, rec.LostBy(mine.Id)); Assert.Equal(0, rec.LostBy(foe.Id));
            Assert.Equal(b.Side(mine.Id).Names[0], rec.LeftBehind);
            Assert.Contains(rec.Notes, n => n.Contains("burning, could not get away"));
            // lost when the rounds were done, and one hull has no line to give way (round 3)
            Assert.Equal($"When the rounds were done, the {rec.LeftBehind}, burning, could not get away, and was lost.", BattleProse.Burning(rec, mine.Id));
            Assert.DoesNotContain(w.Fleets.Values, f => f.Id == ours.Id);   // its one hull lost, the fleet is gone
        }
        Assert.True(seen, "no seed left the beaten hull burning");
    }

    // ---------------- G-10, G-11: where the beaten side goes ----------------

    [Fact]
    public void G10_G11_ABeatenFleet_FallsBackToItsNearestPort_NamedWithTheSeasonItComesThere()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(hand: true, ourHulls: 6, theirHulls: 6);
        var b = w.Joined.Single();
        // a world of ours two lanes or so off, the nearest port
        var port = w.Holdings.Values.Where(h => h.IsPlanet && h.SystemId.Length > 0 && h.SystemId != b.SystemId && h.OwnerId != foe.Id && w.Galaxy!.Hops(b.SystemId, h.SystemId) is >= 1 and <= 3)
            .OrderBy(h => w.Galaxy!.Hops(b.SystemId, h.SystemId)).ThenBy(h => h.Id, StringComparer.Ordinal).First();
        port.OwnerId = mine.Id;
        tc.Fleets.PlayRound(w, b, mine.Id, BattleTactics.Withdraw);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.NotEqual(mine.Id, rec.WinnerId);
        Assert.Equal(0, rec.Scattered);
        Assert.NotEqual("", rec.FellBackTo); Assert.NotEqual(b.SystemId, rec.FellBackTo);
        Assert.True(rec.FellBackJumps >= 1); Assert.Matches(@"^the (spring|summer|autumn|winter) of year \d+$", rec.FellBackWhen);
        var nearest = w.Holdings.Values.Where(h => FleetSystem.FriendlyHouses(w, mine.Id).Contains(h.OwnerId) && h.SystemId.Length > 0 && h.SystemId != b.SystemId).Min(h => w.Galaxy!.Hops(b.SystemId, h.SystemId));
        Assert.Equal(nearest, w.Galaxy!.Hops(b.SystemId, rec.FellBackTo));
        if (w.Fleets.TryGetValue(ours.Id, out var f)) { Assert.True(f.Moving); Assert.Equal(rec.FellBackTo, f.DestinationId); }   // the map and the card show it under way
        string said = BattleProse.FallBack(rec, mine.Id);
        _out.WriteLine(said);
        Assert.StartsWith("Withdrew", said); Assert.Contains(rec.FellBackPlace, said); Assert.Contains("; there in the ", said);
        Assert.DoesNotContain("no port", said);
        Assert.Contains(BattleProse.Jumps(rec.FellBackJumps), said);
    }

    [Fact]
    public void G10_ABeatenFleetOverAWorldOfItsOwn_WithNoOtherPortInReach_SheltersThere_AndOnlyOneWithNeitherScatters()
    {
        var (w, tc, mine, foe, ours, theirs) = Joined(hand: true, ourHulls: 6, theirHulls: 6);
        var b = w.Joined.Single();
        var here = w.Holdings.Values.FirstOrDefault(h => h.SystemId == b.SystemId && h.IsPlanet) ?? w.Holdings.Values.First(h => h.SystemId == b.SystemId);
        foreach (var h in w.Holdings.Values.Where(h => FleetSystem.FriendlyHouses(w, mine.Id).Contains(h.OwnerId)).ToList()) h.OwnerId = "nobody";
        here.OwnerId = mine.Id;   // our seat, and no other port of ours or our friends' anywhere
        tc.Fleets.PlayRound(w, b, mine.Id, BattleTactics.Withdraw);
        var rec = w.Battles.Last(x => x.Involves(mine.Id));
        Assert.Equal(0, rec.Scattered); Assert.Equal("", rec.FellBackTo); Assert.Equal(here.Name, rec.Sheltered);
        string said = BattleProse.FallBack(rec, mine.Id);
        Assert.Contains("sheltered under the guns of " + here.Name, said); Assert.Contains("no other port", said);
        if (w.Fleets.TryGetValue(ours.Id, out var f)) { Assert.False(f.Moving); Assert.Equal(b.SystemId, f.SystemId); }
        // with not even that, the line scatters
        var (w2, tc2, mine2, _, ours2, _) = Joined(hand: true, ourHulls: 6, theirHulls: 6);
        var b2 = w2.Joined.Single();
        foreach (var h in w2.Holdings.Values.Where(h => FleetSystem.FriendlyHouses(w2, mine2.Id).Contains(h.OwnerId)).ToList()) h.OwnerId = "nobody";
        tc2.Fleets.PlayRound(w2, b2, mine2.Id, BattleTactics.Withdraw);
        var rec2 = w2.Battles.Last(x => x.Involves(mine2.Id));
        Assert.True(rec2.Scattered > 0); Assert.Equal("", rec2.Sheltered); Assert.Equal("", rec2.FellBackTo);
        Assert.Contains("scattered", BattleProse.FallBack(rec2, mine2.Id));
        Assert.DoesNotContain(w2.Fleets.Values, x => x.Id == ours2.Id);
    }

    // ---------------- G-01: the result in one line under the final strip, and the prizes crossing ----------------

    [Fact]
    public void G01_TheResultInOneLine_AddsUpToTheHullsLost_SunkTakenAndScattered()
    {
        // "You hold the field: 3 of theirs sunk, 1 taken; none of yours lost" (the brief's own line)
        var won = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "a", AttackerHulls = 6, DefenderHulls = 6, DefenderLost = 4, AttackerPrizes = 1 };
        Assert.Equal("You hold the field: 3 of theirs sunk, 1 taken; none of yours lost", BattleProse.Summary(won, "a"));
        Assert.Equal("The day is theirs: 3 of yours sunk, 1 taken; none of theirs lost", BattleProse.Summary(won, "d"));   // the viewer's own losses first when beaten
        Assert.Equal("4 hulls (3 sunk, 1 taken as a prize)", won.LostSays("d"));   // 3 sunk and 1 taken are the 4 every other screen gives, the parts named (H-03)
        // beaten, with what was left scattered: the figures add up to LostSays's
        var lost = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "d", AttackerHulls = 6, DefenderHulls = 4, AttackerLost = 3, DefenderLost = 1, Scattered = 3 };
        Assert.Equal("The day is theirs: 3 of yours sunk, 3 scattered; 1 of theirs sunk", BattleProse.Summary(lost, "a"));
        Assert.Equal("6 hulls (3 sunk, 3 scattered)", lost.LostSays("a"));
        // drew off with nothing lost
        var drew = new BattleRecord { AttackerId = "a", DefenderId = "d", WinnerId = "d", AttackerHulls = 3, DefenderHulls = 5, Withdrew = "attacker" };
        Assert.Equal("You withdrew: none of yours lost; none of theirs lost", BattleProse.Summary(drew, "a"));
        foreach (var s in new[] { BattleProse.Summary(won, "a"), BattleProse.Summary(lost, "a"), BattleProse.Summary(drew, "a") }) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); }

        // the hulls taken are the last each round lost, as many as the other's crews took, and no more than the taker kept
        var rounds = new List<BattleRound>
        {
            new() { N = 1, AttackerLost = 1, DefenderLost = 2, AttackerPrizes = 1 },
            new() { N = 2, AttackerLost = 2, DefenderLost = 0, DefenderPrizes = 1 },
            new() { N = 3, AttackerLost = 0, DefenderLost = 3, AttackerPrizes = 2 },
        };
        Assert.Equal(new[] { 1, 3, 4 }, BattleProse.TakenFrom(rounds, attacker: false));
        Assert.Equal(new[] { 2 }, BattleProse.TakenFrom(rounds, attacker: true));
        Assert.Equal(new[] { 1, 3 }, BattleProse.TakenFrom(rounds, attacker: false, cap: 2));
    }

    [Fact]
    public void G01_AFoughtBattlesSummary_AgreesWithTheRecordsCounts()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var (w, tc, mine, foe, _, _) = Joined(hand: true, seed: seed, ourHulls: 6, theirHulls: 5);
            var b = w.Joined.Single();
            tc.Fleets.LeaveToAdmiral(w, b);
            var rec = w.Battles.Last(x => x.Involves(mine.Id));
            string line = BattleProse.Summary(rec, mine.Id);
            _out.WriteLine(line);
            int Sum(string part) => Regex.Matches(part, @"(\d+)").Sum(m => int.Parse(m.Value));
            var halves = BattleProse.Tally(rec, mine.Id).Split("; ");
            string yours = halves.Single(h => h.Contains("yours")), theirs = halves.Single(h => h.Contains("theirs"));
            Assert.Equal(rec.LostBy(mine.Id), Sum(yours)); Assert.Equal(rec.LostBy(foe.Id), Sum(theirs));
            Assert.StartsWith(rec.WinnerId == mine.Id ? "You hold the field: " : rec.Withdrew.Length > 0 && (rec.Withdrew == "attacker") == (rec.AttackerId == mine.Id) ? "You withdrew: " : "The day is theirs: ", line);
        }
    }

    // ---------------- a world lost in battle: the men hired out are still paid ----------------

    [Fact]
    public void AHouseThatLostItsLastWorld_IsPaidForTheMenItHiredOut_AsTheYearAheadForetold()
    {
        // with the ground capped (G-02) a seat can fall to a stronger fleet; the_fallen_house, seed 5, lost Greywater in year 10 and its
        // ledger foretold the hire of a man raised past the muster cap that the year never booked, the house having nothing else to book
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 5UL);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var house = w.House(w.Protagonist!.HouseId)!;
        foreach (var h in w.HoldingsOf(house.Id).ToList()) h.OwnerId = "nobody";
        foreach (var b in w.Businesses.Values.Where(b => b.OwnerId == house.Id).ToList()) w.Businesses.Remove(b.Id);
        house.Debt = 0; house.LenderId = "";
        w.WorldCounters[Economy.HiredKey(house.Id)] = 3; w.WorldCounters[Economy.HiredFetchKey(house.Id)] = 1500;
        var foretold = tc.Economy!.Compute(w, house.Id).Lines.Where(l => l.Kind == Economy.HireKind).Sum(l => l.Delta.Credits);
        Assert.Equal(1500, foretold);
        var ledger = tc.Economy.Compute(w, house.Id); long before = house.Treasury.Credits;
        tc.Economy.Accrue(w);
        Assert.Equal(ledger.Net.Credits, house.Treasury.Credits - before);   // booked as foretold, the hire with the rest
        Assert.Equal(0, w.Counter(Economy.HiredKey(house.Id)));   // paid once, and cleared
    }

    // ---------------- helpers ----------------

    private static Fleet Post(World w, string id, string houseId, string systemId, int hulls)
    { var f = new Fleet { Id = id, Name = "the " + id, OwnerId = houseId, SystemId = systemId, Strength = hulls, Supply = 100, Readiness = 100, Loyalty = 80, Stance = "line" }; w.Fleets[id] = f; return f; }

    /// <summary>The player's house at war with another; at the player's seat, a fleet of each of so many frigates, alike in all else, with no
    /// admiral or captain on either side and no commander at the flag. Nothing joined yet.</summary>
    private static (World w, FleetSystem fs, House mine, House foe, string seat) AtHome(int ourHulls, int theirHulls)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var fs = Fleets(); fs.Bind(w);
        var mine = w.House(w.Protagonist!.HouseId)!;
        var seat = w.Holdings.Values.Where(h => h.OwnerId == mine.Id && h.IsPlanet && h.SystemId.Length > 0).OrderBy(h => h.Id, StringComparer.Ordinal).First().SystemId;
        var foe = w.Houses.Values.Where(h => h.Id != mine.Id && w.OfTheReach(h.Id) && w.Fleets.Values.Any(f => f.OwnerId == h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        string away = w.Galaxy!.Neighbors(seat).OrderBy(x => x, StringComparer.Ordinal).First();
        foreach (var f in w.Fleets.Values.Where(f => f.SystemId == seat).ToList()) f.SystemId = away;
        foreach (var c in w.Characters.Values) { c.Flags.Remove(FleetSystem.FlagFlag); c.Flags.Remove(FleetSystem.FrontFlag); }
        Post(w, "g_ours", mine.Id, seat, ourHulls).Ships["frigate"] = ourHulls;
        Post(w, "g_theirs", foe.Id, seat, theirHulls).Ships["frigate"] = theirHulls;
        w.Wars.Clear(); fs.DeclareWar(w, mine.Id, foe.Id);
        return (w, fs, mine, foe, seat);
    }

    /// <summary>The player's house at war with another, a fleet of each in the same system, the battle joined (or fought, with
    /// <paramref name="hand"/> off), as R1BattlesDTests sets it.</summary>
    private static (World w, TurnController tc, House mine, House foe, Fleet ours, Fleet theirs) Joined(bool hand = true, int seed = 7, int ourHulls = 0, int theirHulls = 0)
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
