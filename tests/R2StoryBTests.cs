using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Creation;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The year's story, its moments and the ambitions (the persona loop, round 2, area B; docs/EVENTS.md, "Deaths that change your
/// world", "Told once, in its year", "The reasons between people", "The Reach's past on its clock", "Your story so far", "Ambitions won and
/// what comes next", "A Saga's Turning"): a death that changes your world is a card and a line under The people; a death as the year turns is
/// told once, in its year; the cards keep the order of their deeds; every report names its subject and says what lies between you; no report
/// is read twice in a life in the same words; the Reach's past comes on a clock; your whole story is kept; an ambition is won once and what
/// comes next is yours to choose; the saga's last page counts as the Wars tab counts.</summary>
public class R2StoryBTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static void NextYear(World w) { w.Turn++; YearInBrief.Mark(w); }
    private static House Foe(World w, House mine, int nth = 0) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).Skip(nth).First();
    private static void Plain(string s) { Assert.DoesNotContain("—", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotMatch(@"\(-\d", s); Assert.DoesNotContain("  ", s); Assert.DoesNotContain(" their ", " " + s + " "); }

    // ---------------- B-01: a death that changes your world ----------------

    [Fact]
    public void B01_a_sitting_consul_dying_is_a_card_in_its_year_and_a_line_under_the_people()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var dead = Economy.HeadOf(w, foe)!;
        var chair = ElectionSystem.ConsulOffices(Content.Offices).First();
        // a consul who has sat a year: one elected this year and not yet sworn is a consul-elect (round 3, R3TruthWordsTests)
        w.Offices.Add(new OfficeHolding { OfficeId = chair.Id, HouseId = foe.Id, CharacterId = dead.Id, SinceTurn = w.Turn - 1 });
        DynastySystem.Die(w, dead.Id, "of a fever");
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.Fallen);
        Assert.Equal($"Consul {dead.Name} is dead", card.Title); Assert.True(card.Weight >= YearMoments.CardAt);
        Assert.Equal(dead.Id, card.Lead[0].Id); Assert.Contains($"died at {dead.Age}", card.Text);
        Assert.NotEmpty(card.Why); Plain(card.Why); Plain(card.Text);
        Assert.Contains(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Fallen);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Kind == YearInBrief.People && l.Text.Contains(dead.Name));
        Assert.Equal("person:" + dead.Id, line.Target);
        NextYear(w);   // and not again a year later
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Fallen);
    }

    [Fact]
    public void B01_the_fallen_line_says_what_the_dead_knew_of_you_and_what_the_heir_does_not()
    {
        var (w, _, house, _) = Start();
        var foe = Foe(w, house); var dead = Economy.HeadOf(w, foe)!; var heir = w.LivingCharacters().First(c => c.HouseId == foe.Id && c.Id != dead.Id);
        string said = YearMoments.FallenWhy(w, dead, heir, 30, 0, YearMoments.AsEmperor);
        Assert.Contains("heard your name from the throne", said); Assert.Contains("never has", said);
        // no house after them: what they thought of you, said by what it was (the Old Lion playthrough of 2026-12-17)
        Assert.EndsWith("hardly knew your name, and left no house behind " + Pronoun.Him(dead) + ".", YearMoments.FallenWhy(w, dead, null, 0, 0, YearMoments.AsConsul));
        Assert.EndsWith("thought well of you from the ivory chair, and left no house to carry it on.", YearMoments.FallenWhy(w, dead, null, 20, 0, YearMoments.AsConsul));
        Assert.EndsWith("never forgave you anything from the ivory chair, and left no house to carry the grudge.", YearMoments.FallenWhy(w, dead, null, -20, 0, YearMoments.AsConsul));
    }

    // ---------------- B-02: a death as the year turns is told once, in its year ----------------

    [Fact]
    public void B02_an_enemys_death_as_the_year_turned_is_one_card_and_one_line_in_the_year_that_ended()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var enemy = Economy.HeadOf(w, foe)!;
        RegardBook.Move(w, enemy.Id, me.Id, -60, RegardBook.Slight);
        foreach (var r in w.Relationships.Where(r => r.ToId == me.Id && r.FromId != enemy.Id && r.Disposition < -60)) r.Disposition = 0;
        NextYear(w); w.Turning = true;   // the turn of the year: the death is the year that ended's
        DynastySystem.Die(w, enemy.Id, "of a fever");
        w.Turning = false;
        Assert.Equal(w.Turn - 1, w.Counter(YearMoments.ChiefFoeDiedPrefix + enemy.Id));
        Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Enemy);
        var told = YearInBrief.For(w, Content).Where(l => l.Text.Contains(enemy.Name) && (l.Text.Contains(" dead") || l.Text.Contains("died at"))).ToList();
        Assert.True(told.Count == 1, string.Join(" | ", told.Select(l => l.Kind + ": " + l.Text)));
        NextYear(w);   // not told again in the year that follows
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Enemy);
        Assert.DoesNotContain(YearInBrief.For(w, Content), l => l.Text.Contains(enemy.Name) && (l.Text.Contains(" dead") || l.Text.Contains("died at")));
    }

    // ---------------- B-03: the cards in the order their deeds happened ----------------

    [Fact]
    public void B03_cards_dated_by_the_chronicle_take_their_places_in_its_order()
    {
        Moment M(string key, int weight, int seq) => new(YearMoments.Death, key, weight, "", key, "", "", "", Array.Empty<MomentFace>(), Array.Empty<MomentFace>(), "", "", "", "", "", "") { Seq = seq };
        var cards = new List<Moment> { M("vengeance", 96, 9), M("war", 90, 0), M("murder", 88, 4) };
        var ordered = YearMoments.InDeedOrder(cards).Select(m => m.Key).ToList();
        Assert.Equal(new[] { "murder", "war", "vengeance" }, ordered);
    }

    // ---------------- B-04: your own election outweighs a birth; births and battles have words and figures ----------------

    [Fact]
    public void B04_your_election_weighs_more_than_a_birth_and_a_birth_says_whose_child_and_its_name()
    {
        // the consulship weighs more than a birth; a rung of the ladder below it no longer does, since your own child's birth is a card (the persona round)
        Assert.True(YearMoments.ConsulElected > YearMoments.ChildBorn);
        var (w, _, house, me) = Start();
        var child = w.LivingCharacters().Where(c => c.HouseId == house.Id && (c.FatherId == me.Id || c.MotherId == me.Id)).OrderBy(c => c.Age).FirstOrDefault();
        if (child == null) return;
        var parents = new[] { w.Char(child.FatherId), w.Char(child.MotherId) }.Where(c => c != null).Select(c => c!).ToList();
        string why = YearMoments.BirthWhy(w, me, house, child, parents, own: true, place: 1);
        Assert.StartsWith("Your first child", why); Assert.Contains("your heir", why); Plain(why);
    }

    // ---------------- B-05: the banner says how a war stands now ----------------

    [Fact]
    public void B05_the_banner_of_a_war_since_ended_says_it_ended()
    {
        var (w, tc, house, _) = Start();
        var foe = Foe(w, house);
        tc.Fleets.DeclareWar(w, foe.Id, house.Id);
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.War);
        Assert.Equal("", YearInBrief.StandsNow(w, card));
        NextYear(w);
        tc.Fleets.MakePeace(w, foe.Id, house.Id, terms: false);
        Assert.Equal($"The war with {foe.Name} · ended in year {w.PastWars.Single(x => x.Between(house.Id, foe.Id)).EndedYear}", YearInBrief.StandsNow(w, card).Replace(" by a peace", ""));
    }

    // ---------------- B-06: your own motion told once ----------------

    [Fact]
    public void B06_your_own_motion_is_one_line_of_the_brief()
    {
        var (w, _, house, _) = Start();
        var mine = new Motion { Id = "m_b6", Kind = "relief", ProposerHouseId = house.Id, TargetId = w.Galaxy!.Regions.OrderBy(r => r.Id, StringComparer.Ordinal).First().Id, ProposedTurn = w.Turn,
            Resolved = true, Passed = true, ForWeight = 95, AgainstWeight = 79, ResolvedTurn = w.Turn };
        w.Motions.Add(mine);
        NextYear(w);
        Assert.Single(YearInBrief.For(w, Content), l => l.Text.Contains("carried 95 to 79"));
    }

    // ---------------- B-07: closing lines by the motion's kind and by the dowry ----------------

    [Fact]
    public void B07_a_censure_is_not_a_law_and_a_wedding_without_a_dowry_is_not_a_rich_one()
    {
        Assert.Equal(MomentWords.ActCensure, MomentWords.ActPool("censure"));
        Assert.Equal(MomentWords.ActPeace, MomentWords.ActPool("foreign_peace"));
        Assert.Equal("", MomentWords.ActPool("law"));
        Assert.Equal(MomentWords.WeddingNoDowry, MomentWords.WeddingPool(new Marriage { DowryLevel = "none" }));
        Assert.Equal(MomentWords.WeddingLavishDowry, MomentWords.WeddingPool(new Marriage { DowryLevel = "rich", Dowry = 30 }));
        Assert.Equal(MomentWords.WeddingSmallDowry, MomentWords.WeddingPool(new Marriage { DowryLevel = "customary", Dowry = 5 }));
        foreach (var pool in new[] { MomentWords.ActCensure, MomentWords.ActPeace, MomentWords.WeddingNoDowry, MomentWords.WeddingLavishDowry })
            Assert.NotEqual(MomentWords.Close(pool, 0, 1), MomentWords.Close(pool, 1, 1));
    }

    // ---------------- B-08: the reason between people, in words ----------------

    [Fact]
    public void B08_the_reason_is_a_deed_in_words_and_never_a_figure()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var them = Economy.HeadOf(w, foe)!;
        Assert.Equal($"{them.Name} thinks ill of you", Reasons.IllOfYou(w, them, me));
        RegardBook.Move(w, them.Id, me.Id, -30, RegardBook.Slight, me.Id, $"{them.Name} called you a clerk's child in the hearing of the Senate's ushers.");
        string ill = Reasons.IllOfYou(w, them, me);
        Assert.StartsWith($"{them.Name} called you a clerk's child", ill); Assert.DoesNotMatch(@"\d\d\)", ill);
        Assert.Equal($"{them.Name} called you a clerk's child in the hearing of the Senate's ushers, in year {w.Turn}.", Reasons.Sentence(w, them, me));
        var kin = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && Kinship.Of(w, me, c).StartsWith("your ", StringComparison.Ordinal));
        Assert.Equal($"{kin.Name.Split(' ')[0]} is {Kinship.Of(w, me, kin)}.", Reasons.Sentence(w, kin, me));
    }

    // ---------------- B-09: no report twice in a life in the same words ----------------

    private static EventText Versioned(string id) => new()
    {
        Id = id, Title = "One", Body = "First words.", Choices = new Dictionary<string, string> { ["a"] = "A", ["b"] = "B" },
        Versions = new[] { new TextVersion { Body = "Second words." }, new TextVersion { Body = "Third words." } }
    };

    [Fact]
    public void B09_a_report_is_read_in_every_one_of_its_versions_before_any_comes_again()
    {
        var def = new EventDef { Id = "v", Repeatable = true, Cooldown = 0, Choices = new[] { new Choice { Id = "a" }, new Choice { Id = "b" } } };
        var db = TestContent.Db(new[] { def }, new[] { Versioned("v") });
        var w = TestContent.ThreeCadetWorld(); w.Pools["self"] = ActionPools.ForPlayer(); var engine = TestContent.Engine(w, db);
        var first = new List<int>();
        for (int y = 0; y < 3; y++) { w.Turn = y; var f = engine.SelectBriefing(w, 1).Single(); first.Add(f.Version); engine.Resolve(f, w, "a"); }
        Assert.Equal(3, first.Distinct().Count());
    }

    [Fact]
    public void B09_the_chronicle_never_writes_the_same_paragraph_twice()
    {
        var w = TestContent.ThreeCadetWorld();
        w.History.Add(new HistoryEntry { Turn = 3, Text = "The host is through the march. Eight hulls burn the lanes." });
        int from = w.History.Count;
        w.History.Add(new HistoryEntry { Turn = 13, Text = "The host is through the march. Eight hulls burn the lanes." });
        EventEngine.Again(w, from);
        Assert.Equal("The host is through the march. It was answered as it had been in year 3.", w.History[^1].Text);
    }

    [Fact]
    public void B09_a_second_host_is_told_as_a_second_host()
    {
        var (w, _, _, _) = Start();
        var n = w.Nations.FirstOrDefault(x => x.Id != "concord" && Content.Nations.Def(x.Id) != null);
        if (n == null) return;
        var def = Content.Events.Single(e => e.Id == "the_host_is_through_the_march");
        w.WorldFlags.Add("nation_host_sails"); w.WorldFlags.Add("nation_host_sails:" + n.Id);
        w.WorldCounters[NationSystem.HostTimesKey(n.Id)] = 2; w.WorldCounters[NationSystem.HostFirstKey(n.Id)] = 3;
        w.WorldCounters[NationSystem.HostPrevKey(n.Id)] = 3; w.WorldCounters[NationSystem.HostLastKey(n.Id)] = 13;
        Assert.StartsWith($"Another host of {Counted.Mid(Content.Nations.Def(n.Id)!.Name)} is through the march, the second in 10 years.", ReportFacts.For(w, def, Content));
        // and with its course, in the same sentence, not the march said twice (the Imperial Court playthrough of 2026-12-17)
        var host = new Fleet { Id = "host_t", Name = "The Host of Test", OwnerId = n.HouseId, Strength = 8 }; w.Fleets[host.Id] = host;
        w.Log("The Host of Test is through the march and bound for the Anvil: 8 hulls.");
        Assert.Equal($"Another host of {Counted.Mid(Content.Nations.Def(n.Id)!.Name)} is through the march, the second in 10 years, and bound for the Anvil: 8 hulls.", ReportFacts.For(w, def, Content));
    }

    // ---------------- B-10, B-11, B-12: every subject named, and only what is true of the house ----------------

    [Fact]
    public void B10_the_charge_the_tie_and_the_steward_are_named()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var accused = Economy.HeadOf(w, foe)!;
        var ctx = new EvalContext(w, Binding.From(new Dictionary<string, string> { [Binding.Self] = me.Id, ["defendant"] = accused.Id }), TestContent.Rng(), Content);
        string charge = Said.Of(ctx, Said.ChargeSmall, "defendant");
        Assert.StartsWith("with ", charge); Assert.Equal(charge, Said.Of(ctx, Said.ChargeSmall, "defendant"));   // the same person, the same charge
        Assert.Contains(charge, Said.SmallCharges);
        Assert.Equal("", Said.Of(ctx, Said.ChargeSmall, "nobody"));
        w.Relationship(accused.Id, me.Id).Bond = BondType.Sworn;
        Assert.Equal($"{accused.Name.Split(' ')[0]} is sworn to you.", Said.Of(ctx, Said.Tie, "defendant"));
        // every fact a text names is one the game can say
        foreach (var key in new[] { Said.Tie, Said.ChargeSmall, Said.ChargeGrave, Said.Besieged, Said.Steward, Said.FallenHouse, Said.ActFell, Said.EnemyDead, Said.VentureHow, Said.CrashOurs, Said.WhipMotion })
            Assert.Contains(key, Said.Keys);
    }

    [Fact]
    public void B12_the_crash_puts_the_house_among_the_poorer_only_when_it_holds_the_good()
    {
        var (w, _, house, me) = Start();
        var ctx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var fell = w.Market!.Goods.Values.Where(g => g.History.Count > 0 && g.History.Max() > 0).OrderBy(g => g.Price / g.History.Max()).ThenBy(g => g.Id, StringComparer.Ordinal).First();
        house.Treasury.Set(fell.Id, 5);
        Assert.Contains("yours among them", Said.Of(ctx, Said.CrashOurs));
        house.Treasury.Set(fell.Id, 0);
        bool bringsItUp = w.Galaxy != null && w.HoldingsOf(house.Id).Any(h => w.Galaxy.System(h.SystemId)?.Deposit(fell.Id) > 0);
        if (!bringsItUp) Assert.Equal("", Said.Of(ctx, Said.CrashOurs));   // nothing held, nothing brought up: the report watches others lose
        bool Says(EventDef e) => Content.Text(e.Id) is { } t && Enumerable.Range(0, t.VersionCount).Any(v => t.BodyOf(v).Contains("{fact:crash_ours|"));
        Assert.Contains(Content.Events, Says);   // the line that puts the house among the poorer is the fact's, and the fact is empty here
    }

    // ---------------- B-13: the Reach's past on its clock ----------------

    [Fact]
    public void B13_a_report_of_the_past_comes_every_five_to_seven_years_and_the_clause_is_owed_after_the_first()
    {
        var (w, _, _, me) = Start();
        w.Turn = 1; int due = 0;
        for (; w.Turn <= 8; w.Turn++) { Lore.Tick(w); if (w.WorldFlags.Contains(Lore.DueFlag)) { due = w.Turn; break; } }
        Assert.InRange(due, 3, 5);
        var lore = Content.Events.First(e => e.Id == Lore.Reports[0]); var other = Content.Events.First(e => Array.IndexOf(Lore.Reports, e.Id) < 0);
        Assert.Equal(Lore.DueBias, Lore.Bias(lore, w)); Assert.Equal(1, Lore.Bias(other, w));
        // a report of the past read: the clock starts again, and the Clause is owed
        w.WorldCounters[Lore.SeenKey] = 1; Lore.Tick(w);
        Assert.DoesNotContain(Lore.DueFlag, w.WorldFlags); Assert.Equal(Lore.NotDueFactor, Lore.Bias(lore, w));
        int read = w.Turn, next = 0;
        for (w.Turn = read + 1; w.Turn <= read + 8; w.Turn++) { Lore.Tick(w); if (w.WorldFlags.Contains(Lore.DueFlag)) { next = w.Turn; break; } }
        Assert.InRange(next - read, 5, 7);
        Assert.Contains(Lore.ClauseDueFlag, w.WorldFlags);
        var clause = Content.Events.First(e => e.Id == Lore.ReadIn["clause_of_the_answer"][0]);
        Assert.Equal(Lore.DueBias * Lore.ClauseBias, Lore.Bias(clause, w));
    }

    [Fact]
    public void B13_a_standing_law_says_when_the_courts_last_read_it()
    {
        var (w, _, _, me) = Start();
        var hand = Lore.Standing.Single(s => s.Id == "signed_hand");
        Assert.Equal("Not read in your lifetime.", Lore.LastRead(w, Content, hand));
        w.Cards[CardSeen.Key("the_unsigned_ledger", me.Id)] = new CardSeen { Turn = 12, Times = 1 };
        string title = Content.Text("the_unsigned_ledger")!.Title, matter = title.StartsWith("The ", StringComparison.Ordinal) ? "the " + title[4..] : title;
        Assert.Equal($"The courts last read it in year 12, in the matter of {matter}.", Lore.LastRead(w, Content, hand));
        Assert.DoesNotContain("turns on it", hand.InPlay);
    }

    // ---------------- B-14: your story so far ----------------

    [Fact]
    public void B14_your_story_keeps_every_year_and_marks_the_turning_points()
    {
        var (w, _, _, me) = Start();
        var setpiece = Content.Events.First(e => e.Tier == EventTier.Setpiece); var small = Content.Events.First(e => e.Tier != EventTier.Setpiece);
        w.History.Add(new HistoryEntry { Turn = 1, Text = $"{me.Name} faces the first case.", EventId = setpiece.Id });
        w.History.Add(new HistoryEntry { Turn = 1, Text = $"{me.Name} faces the first case.", EventId = setpiece.Id });   // said once
        w.History.Add(new HistoryEntry { Turn = 9, Text = $"{me.Name} buys grain.", EventId = small.Id });
        var story = YourStory.For(w, Content, me);
        Assert.Equal(story.Select(y => y.Number).OrderByDescending(n => n), story.Select(y => y.Number));
        Assert.Single(story.Single(y => y.Number == 1).Lines, l => l.Text.Contains("first case") && l.Turning);
        Assert.Contains(story.Single(y => y.Number == 9).Lines, l => !l.Turning);
        var turning = YourStory.For(w, Content, me, turningOnly: true);
        Assert.DoesNotContain(turning.SelectMany(y => y.Lines), l => l.Text.Contains("grain"));
        Assert.True(YourStory.Count(turning) < YourStory.Count(story));
    }

    // ---------------- B-15: Notable by whole words ----------------

    [Fact]
    public void B15_notable_is_what_changed_the_reach_and_never_a_fleets_stance()
    {
        Assert.False(ChronicleNotable.Is("Bulwark Squadron will fight in skirmish order."));
        Assert.False(ChronicleNotable.Is("Bulwark Squadron takes on a corvette."));
        Assert.False(ChronicleNotable.Is("The Bulwark is refitted at Anvil's Rest."));
        Assert.True(ChronicleNotable.Is("House Vey declares war on House Harrow."));
        Assert.True(ChronicleNotable.Is("Octavian Aurelian dies at 64."));
        Assert.True(ChronicleNotable.Is("War comes to the Reach."));
    }

    [Fact]
    public void B15_a_stance_order_that_changes_nothing_writes_nothing()
    {
        var (w, tc, house, me) = Start();
        var f = w.Fleets.Values.First(x => x.OwnerId == house.Id);
        var order = new SetStanceCommand(me.Id, f.Id, f.Stance == "skirmish" ? "line" : "skirmish");
        var ctx = new CommandContext(w, TestContent.Rng());
        int before = w.History.Count;
        order.Execute(ctx); order.Execute(ctx);
        Assert.Equal(before + 1, w.History.Count);
    }

    // ---------------- B-16: the slights of the year ----------------

    [Fact]
    public void B16_a_slight_of_the_year_is_a_line_under_the_people_with_the_person()
    {
        var (w, _, house, me) = Start();
        var foe = Foe(w, house); var them = Economy.HeadOf(w, foe)!;
        string deed = $"{them.Name} called you a clerk's child in the hearing of the Senate's ushers.";
        RegardBook.Move(w, them.Id, me.Id, -10, RegardBook.Slight, them.Id, deed);
        NextYear(w);
        var line = Assert.Single(YearInBrief.For(w, Content), l => l.Text == deed);
        Assert.Equal(YearInBrief.People, line.Kind); Assert.Equal(them.Id, line.PersonId); Assert.Equal("warn", line.Tone);
    }

    // ---------------- B-17: the leadership of a bench won ----------------

    [Fact]
    public void B17_your_house_chosen_to_lead_its_bench_is_a_card_in_the_benchs_colours()
    {
        var (w, _, house, me) = Start();
        var bench = FactionSystem.Of(w, house.Id);
        if (bench == null) return;
        string was = bench.LeaderHouseId.Length > 0 && bench.LeaderHouseId != house.Id ? bench.LeaderHouseId : bench.Members.First(id => id != house.Id);
        bench.LeaderHouseId = house.Id;
        YearMoments.NoteBenchWon(w, bench, was, 3, 1);
        NextYear(w);
        var card = Assert.Single(YearMoments.For(w, Content), m => m.Kind == YearMoments.BenchLed);
        Assert.Equal($"You lead {Counted.Mid(bench.Name)}", card.Title); Assert.Equal(bench.Accent, card.Accent); Assert.Equal(YearMoments.BenchWon, card.Weight);
        Assert.Contains(card.Figures, f => f.Label == "for you" && f.Value == "3");
    }

    // ---------------- B-18: the ambition said to you ----------------

    [Fact]
    public void B18_every_ambition_has_a_you_form_and_the_ladder_is_said_once_in_plain_words()
    {
        var (w, _, _, me) = Start();
        foreach (var a in Content.Traits.Ambitions.Concat(Content.Traits.Later))
        {
            string wants = OwnAim.Wants(w, a.Id);
            Assert.StartsWith("to ", wants); Assert.DoesNotContain("their", wants); Assert.NotEqual("to follow a road of your own", wants);
            me.Ambition = a.Id; var aim = OwnAim.For(w, me)!;
            Assert.NotNull(aim); Plain(aim.Stands); Assert.InRange(aim.Progress, 0, 100);
            if (!aim.Had) Assert.True(aim.Next.Length > 10, a.Id);
        }
        Assert.Equal($"to rise in the {(w.IsImperium ? "Imperium" : "Republic")}'s service and be heard", OwnAim.Wants(w, "master_the_senate"));
        Assert.Equal("Quaestor counts 15, aedile 30, praetor 50, consul 75, Speaker or First Citizen 90; leading your bench once you have been consul or Speaker, 100, wins it.", OwnAim.Ladder());
        me.Ambition = "master_the_senate";
        var senate = OwnAim.For(w, me)!;
        Assert.Equal(senate.Had ? 0 : 1, System.Text.RegularExpressions.Regex.Matches(senate.Stands, "Quaestor counts").Count);   // said once, and not once climbed
        Assert.DoesNotContain("which is the ambition had", senate.Stands);
    }

    [Fact]
    public void B18_the_consuls_line_counts_the_years_sat()
    {
        var (w, _, _, me) = Start();
        Assert.Equal("", YearMoments.SatSays(w, me));
        w.WorldCounters[LadderSystem.SatKey(me.Id)] = 16;
        Assert.Equal("Sixteen years in the Senate come to this: ", YearMoments.SatSays(w, me));
        w.WorldCounters[LadderSystem.SatKey(me.Id)] = 1;
        Assert.Equal("One year in the Senate comes to this: ", YearMoments.SatSays(w, me));
    }

    // ---------------- B-19: an ambition won is told once, and stays won ----------------

    [Fact]
    public void B19_an_ambition_won_is_told_once_and_stays_won_though_the_house_grows_poor_again()
    {
        var (w, _, house, me) = Start();
        me.Ambition = "amass_a_fortune"; me.Purse = 0; YearInBrief.Mark(w);
        me.Purse = AmbitionSystem.FortuneAt + 1;
        NextYear(w);
        var card = Assert.Single(YearMoments.Cards(w, Content), m => m.Kind == YearMoments.Ambition);
        Assert.Equal("You set out to make a fortune of your own, and you have. What you want next is yours to choose, in the You window.", card.Why);
        Assert.Equal("Your own ambition is won: to make a fortune of your own.", card.Line);
        int won = w.Turn - 1; Assert.Equal(won, OwnAim.WonIn(w, me, me.Ambition));
        me.Purse = 0; NextYear(w);   // poor again
        var aim = OwnAim.For(w, me)!; Assert.True(aim.Had); Assert.StartsWith($"You had it in year {won}.", aim.Stands);
        me.Purse = AmbitionSystem.FortuneAt + 1; NextYear(w);   // rich again: not announced again
        Assert.DoesNotContain(YearMoments.For(w, Content), m => m.Kind == YearMoments.Ambition);
        Assert.Equal(won, OwnAim.WonIn(w, me, me.Ambition));
    }

    // ---------------- B-20: a command is a real command; a start sets its own ambition ----------------

    [Fact]
    public void B20_command_a_fleet_asks_a_squadron_a_command_in_the_reachs_service_or_a_battle_won()
    {
        var (w, _, house, me) = Start();
        me.Ambition = "command_a_fleet";
        foreach (var f in w.Fleets.Values) if (f.AdmiralId == me.Id) f.AdmiralId = "";
        var frigate = w.Fleets.Values.First(f => f.OwnerId == house.Id); frigate.AdmiralId = me.Id; frigate.Ships.Clear(); frigate.Strength = 1;
        foreach (var f in w.Fleets.Values.Where(f => f != frigate && f.AdmiralId == me.Id)) f.AdmiralId = "";
        var one = OwnAim.For(w, me)!;
        Assert.False(one.Had); Assert.Contains("not yet a squadron", one.Stands); Assert.Contains("a squadron of at least four hulls", one.Stands);
        frigate.Strength = OwnAim.SquadronAt;
        // the world changed (the price trend, 2026-12-24): four hulls are a command after two years under the flag, not the day it is hoisted
        var hoisted = OwnAim.For(w, me)!; Assert.False(hoisted.Had); Assert.Contains("since this year", hoisted.Stands); Assert.Contains("2 more years", hoisted.Next);
        LadderSystem.CommandYear(w, null); Assert.False(OwnAim.For(w, me)!.Had); LadderSystem.CommandYear(w, null);
        var four = OwnAim.For(w, me)!; Assert.True(four.Had); Assert.Equal($"You command {frigate.Name}, a squadron of 4 hulls, and have done for 2 years.", four.Stands);
        frigate.Strength = 1; frigate.AdmiralId = "";
        me.Life ??= new Life();
        LifeSystem.Note(w, me, "victory", $"Won a battle in command of {frigate.Name}.");
        Assert.Equal("You have won a battle in command.", OwnAim.For(w, me)!.Stands);
        Assert.Equal("You set out to win a command of your own", "You set out " + OwnAim.Wants(w, "command_a_fleet"));
    }

    [Fact]
    public void B20_a_start_keeps_its_own_ambition_unless_another_is_chosen()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 1);
        string own = w.Protagonist!.Ambition; Assert.Equal("restore_house_fortunes", own);
        var leaning = Content.Backgrounds.Defs.First(b => b.AmbitionHint != null && b.AmbitionHint != own);
        Assert.Equal(own, CreationPreview.Of(w.Protagonist, new CreationOptions { BackgroundId = leaning.Id }, Content).Ambition);
        CharacterCreation.Apply(w, Content, new CreationOptions { BackgroundId = leaning.Id });
        Assert.Equal(own, w.Protagonist.Ambition);
        var chosen = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 1);
        CharacterCreation.Apply(chosen, Content, new CreationOptions { BackgroundId = leaning.Id, Ambition = "command_a_fleet" });
        Assert.Equal("command_a_fleet", chosen.Protagonist!.Ambition);
    }

    // ---------------- B-21: what you want next ----------------

    [Fact]
    public void B21_once_the_senate_is_mastered_three_ambitions_suited_to_it_are_offered_and_one_is_chosen()
    {
        var (w, _, house, me) = Start();
        me.Ambition = "master_the_senate"; w.WorldCounters.Remove(OwnAim.WonKey(me, me.Ambition));
        Assert.Empty(OwnAim.Offered(w, me)); Assert.False(OwnAim.Choosing(w));
        w.WorldCounters[OwnAim.WonKey(me, me.Ambition)] = w.Turn - 1;   // won in the year that ended
        var offer = OwnAim.Offered(w, me);
        Assert.Equal(OwnAim.OfferCount, offer.Count); Assert.True(OwnAim.Choosing(w));
        if (!w.IsImperium) Assert.Contains(OwnAim.HoldConsulship, offer);
        Assert.Contains(OwnAim.MakeHouseFirst, offer);
        Assert.All(offer, id => { Assert.NotNull(Content.Traits.AmbitionOf(id)); Assert.False(OwnAim.For(w, me, id)!.Had); });
        Assert.DoesNotContain(Content.Traits.Later, a => Content.Traits.Ambitions.Any(b => b.Id == a.Id));   // never drawn at creation
        var ctx = new CommandContext(w, TestContent.Rng());
        Assert.False(new NextAmbitionCommand(me.Id, "win_a_great_love_twice").CanExecute(ctx));
        var choose = new NextAmbitionCommand(me.Id, offer[0]);
        Assert.True(choose.CanExecute(ctx)); choose.Execute(ctx);
        Assert.Equal(offer[0], me.Ambition); Assert.False(OwnAim.Choosing(w));
        Assert.Contains(w.History, h => h.Text.Contains("set out to"));
    }

    [Fact]
    public void B21_the_ladder_of_the_new_ambition_starts_from_what_is_held()
    {
        var (w, _, house, me) = Start();
        int rank = Praetoria.Core.Progression.Title.RankOf(house.Title);
        var first = OwnAim.For(w, me, OwnAim.MakeHouseFirst)!;
        Assert.Equal(Math.Clamp(rank * 100 / AmbitionSystem.FirstCitizenRank, 0, 100), first.Had ? 100 : first.Progress);
        int worlds = Goals.WorldsHeld(w, house.Id);
        var three = OwnAim.For(w, me, OwnAim.HoldWorlds)!;
        Assert.Equal(worlds >= OwnAim.WorldsAt ? 100 : worlds * 100 / OwnAim.WorldsAt, three.Progress);
    }

    // ---------------- B-22: A Saga's Turning counts as the Wars tab counts ----------------

    [Fact]
    public void B22_the_sagas_turning_counts_the_houses_own_wars_and_battles_as_the_ledger_does()
    {
        var (w, tc, house, me) = Start();
        var foe = Foe(w, house); var other = Foe(w, house, 1);
        tc.Fleets.DeclareWar(w, house.Id, foe.Id);
        tc.Fleets.DeclareWar(w, other.Id, house.Id);
        var war = w.Wars.Single(x => x.Between(house.Id, foe.Id));
        WarLedger.Battle(w, war, house.Id, 0, 2); WarLedger.Battle(w, war, house.Id, 1, 3);
        tc.Fleets.DeclareWar(w, foe.Id, other.Id);   // a war of others: not the house's
        var t = WarLedger.Totals(w, house.Id);
        Assert.Equal(2, t.Battles); Assert.Equal(2, t.BattlesWon);
        Assert.Equal($"{house.Name} fought 2 battles and won both; it declared one war and was made war on once.", Epilogue.Wars(w, house));
        string text = Epilogue.Generate(w, Content);
        Assert.Contains(Epilogue.Wars(w, house), text);
        Assert.DoesNotContain("wars were declared in its time", text);
        // knives only if the house bought them
        w.WorldCounters["assassinations_attempted"] = 3;
        Assert.DoesNotContain("knives", Epilogue.Generate(w, Content));
        w.WorldCounters[Epilogue.KnivesKey] = 1;
        Assert.Contains("bought knives", Epilogue.Generate(w, Content));
    }

    [Fact]
    public void B22_one_life_began_at_its_first_rank_and_ended_at_the_highest_seat_held()
    {
        var (w, _, house, me) = Start();
        Assert.Equal(me.CareerRank, w.Counter(Epilogue.FirstRankKey));
        string first = Content.Careers.RankName(me.CareerTrack, me.CareerRank, w.Era)!;
        Assert.Contains($"who began as {first}", Epilogue.Generate(w, Content));
        house.Title = Praetoria.Core.Progression.Title.Emperor;
        Assert.Contains($"ended as {Content.Titles.NameOf(Praetoria.Core.Progression.Title.Emperor, World.EraImperium)}", Epilogue.Generate(w, Content));
    }
}
