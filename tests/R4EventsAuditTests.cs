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

/// <summary>Round 4 of the playtests, the events audit (src/Tools/EventsAudit.cs): a report raised by a happening names what happened; a card
/// does not speak of the house's fleet or worlds to a house with none; a card that is meant to come is not held back for want of a second
/// answer; no start opens with its ambition already won; and a level of a skill is said in the chronicle once.</summary>
public class R4EventsAuditTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World New(string scenario = "the_old_lion", int seed = 7) =>
        WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), (ulong)seed);
    private static (TurnController tc, World w, Character me, House mine) Start(string scenario = "the_old_lion", int seed = 7)
    {
        var w = New(scenario, seed); var tc = new TurnController(w, Content); tc.BeginTurn(); w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45);
        return (tc, w, w.Protagonist!, w.House(w.Protagonist!.HouseId)!);
    }
    private static bool Do(World w, ICommand cmd) => new CommandExecutor().TryExecute(cmd, new CommandContext(w, TestContent.Rng()));
    private static string Render(World w, string template) => TextRenderer.Substitute(template, new EvalContext(w, new Binding(w.ProtagonistId), new SplitMix64Rng(0), Content));
    private static EventDef Def(string id) => Content.Events.First(e => e.Id == id);
    private static IEnumerable<string> Words(string id)
    {
        var t = Content.Texts[id]; yield return t.Title ?? ""; yield return t.Body;
        foreach (var v in t.Versions) yield return v.Body;
        foreach (var c in t.Choices.Values) yield return c;
    }
    private static void Plain(string s) { Assert.DoesNotContain("{", s); Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("  ", s); Assert.DoesNotContain("The the", s); }

    // ---------------- 1: a report raised by a happening names it ----------------

    [Fact]
    public void The_hull_the_hollow_crown_strikes_is_named_and_so_is_what_it_has_left()
    {
        var w = New(); w.BeyondVaries = false;
        var fs = new FleetSystem(Content.Fleets, Content.Holdings, Content.ShipClasses, Content.Friction); var ns = new NationSystem(Content.Nations, fs);
        NationSystem.Seed(w, Content.Nations);
        foreach (var x in w.Nations) { x.Disposition = 50; if (x.Ruler != null) { x.Ruler.Nature = "mild"; x.Ruler.Age = 30; } }
        string bare = Render(w, Content.Texts["another_hull_from_the_lists"].Body);
        Assert.Contains("another ship is struck from its lists", bare); Assert.Contains("The Crown has fewer hulls than it had, by the count", bare);   // an old save: the words after the bar
        w.Turn = 8; for (int y = 0; y < 2; y++) { w.Turn++; ns.Tick(w); }                                                                     // year 10: the first hull goes
        Assert.True(w.HasFlag("nation_decays:hollow_crown"));
        string struck = w.Facts[Said.HullStruck], left = w.Facts[Said.HullsLeft];
        Assert.Matches(@"^an? [a-z][a-z -]* of the [A-Z][A-Za-z ]+$", struck);   // "a frigate of the Palace Guard of Porphyra": the class, and the fleet it was struck from
        int hulls = w.Fleets.Values.Where(f => f.OwnerId == "nation_hollow_crown").Sum(f => f.Strength);
        Assert.Equal($"The Hollow Crown has {Counted.Hulls(hulls)} left", left);
        string said = Render(w, Content.Texts["another_hull_from_the_lists"].Body);
        Assert.Contains($"under three seals: {struck} is struck from its lists", said); Assert.Contains($"{left}, by the count the clerk keeps", said); Plain(said);
        foreach (var v in Content.Texts["another_hull_from_the_lists"].Versions) { string s = Render(w, v.Body); Assert.Contains(struck, s); Plain(s); }
    }

    [Fact]
    public void The_appeal_won_names_the_justice_the_ruling_and_the_house_and_says_what_came_back()
    {
        var (_, w, me, mine) = Start();
        var houses = w.Houses.Values.Where(x => x.Id != mine.Id && x.Id != PirateSystem.HouseId && Economy.HeadOf(w, x) != null).OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
        var winner = houses[1]; var praetor = w.Characters.Values.First(c => c.Alive && c.HouseId == houses[2].Id);
        var justice = w.Characters.Values.First(c => c.Alive && c.HouseId == houses[3].Id); justice.CareerTrack = "law"; justice.CareerRank = LadderSystem.JusticeRank; justice.NatureTraits.Clear(); justice.NatureTraits.Add("Honorable");
        foreach (var c in w.Characters.Values.Where(c => c.Id != justice.Id && c.CareerTrack == "law" && c.CareerRank >= LadderSystem.JusticeRank)) c.CareerRank = 1;
        Assert.Contains("every credit the house paid", Render(w, Content.Texts["the_appeal_goes_your_way"].Body));   // an old save
        string Appeal(int credits)
        {
            w.OfficeWork.Add(new OfficeBusiness { Id = "bent_" + w.Turn, RungId = "praetor", HolderId = praetor.Id, Kind = LadderSystem.Case, Turn = w.Turn, HouseA = mine.Id, HouseB = winner.Id, RightId = mine.Id, Choice = LadderSystem.Gift, WinnerId = winner.Id });
            winner.Treasury.Credits = credits; w.Turn++; LadderSystem.Tick(w, Content.Offices, Content.Policies);
            Assert.True(w.HasFlag(LadderSystem.OverturnedForUsFlag));
            string said = Render(w, Content.Texts["the_appeal_goes_your_way"].Body);
            Assert.Contains($"This morning the justice {justice.Name} struck from the rolls, in four lines, the ruling {praetor.Name} gave for {winner.Name} over ", said); Plain(said);
            return said;
        }
        // a house that can pay it all back does
        Assert.Contains($", and the money has come back, every credit of the {Money.Credits(LadderSystem.Damages)} the house paid, carried up your steps", Appeal(LadderSystem.Damages + 40));
        // and one whose treasury is empty sends back nothing, and the report does not say every credit came back
        string none = Appeal(0);
        Assert.Contains($", and {winner.Name} has sent back nothing of the {Money.Credits(LadderSystem.Damages)} the house paid, for its treasury was empty.", none); Assert.DoesNotContain("every credit", none);
        Assert.Contains(w.History, h => h.Turn == w.Turn && h.Text.Contains($"{winner.Name} had nothing to pay {mine.Name} back with"));   // nor does the chronicle
        _ = me;
    }

    [Fact]
    public void The_riot_on_the_day_of_the_count_is_in_the_capital_by_name()
    {
        var w = New(); string capital = w.Galaxy!.System(w.Galaxy.Capital)!.Name;
        string said = Render(w, Content.Texts["a_riot_on_the_day_of_the_count"].Body);
        Assert.Contains($"stones at the voting booths in {capital} and a crowd", said); Plain(said);
    }

    [Fact]
    public void A_venture_wound_up_is_named_in_its_report_with_where_the_rest_went()
    {
        var w = New("the_new_man", 1); var tc = new TurnController(w, Content); tc.BeginTurn(); tc.EndTurn(); tc.BeginTurn();
        w.Protagonist!.Age = Math.Min(w.Protagonist.Age, 45); var mine = w.House(w.Protagonist.HouseId)!;
        var sys = w.HoldingsOf(mine.Id).Select(h => h.SystemId).FirstOrDefault(s => s.Length > 0) ?? w.Galaxy!.Capital;
        var b = FoundBusinessCommand.Open(w, mine, Content.Businesses.Def("commodity_warehouse")!, w.Galaxy!.System(sys)!); b.Founded = w.Turn - 3; b.LosingYears = VentureSystem.FailsAfter - 1;
        b.Level = 0;   // it earns nothing at all
        tc.EndTurn(); tc.BeginTurn();
        Assert.Null(w.Business(b.Id));
        Assert.Equal($"The {b.Name}", w.Facts[Said.VentureWoundUp]);
        string said = Render(w, Content.Texts["a_venture_fails"].Body);
        Assert.StartsWith($"The {b.Name} has gone three years without earning anything", said);
        Assert.Contains(w.Facts[Said.VentureRest] + ".", said); Assert.Matches("(come back to (the treasury|your own purse|.+'s purse)|went to those the house owes|Nothing of it was left)", w.Facts[Said.VentureRest]);
        Plain(said);
    }

    [Fact]
    public void The_suit_lost_to_a_rival_says_who_is_to_marry_whom()
    {
        var w = New("the_new_man"); var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!;
        var t = CourtshipSystem.Prospects(w, me).Select(x => x.person).First(c => c.Age >= 16);
        Assert.True(Do(w, new CourtCommand(me.Id, me.Id, t.Id)), CourtshipSystem.BeginRefusal(w, me, me, t));
        var c = w.Courtships.Single(x => x.SuitorId == me.Id && x.TargetId == t.Id); c.Favour = 20; c.Consent = 20;
        var rival = w.LivingCharacters().Where(x => x.HouseId != me.HouseId && x.HouseId != t.HouseId && x.Age >= 16 && CourtshipSystem.Bar(w, x, t) == null).OrderBy(x => x.Id, StringComparer.Ordinal).First();
        Assert.True(CourtshipSystem.Intercept(w, rival, t)); c.RivalStanding = 70;
        tc.EndTurn();
        Assert.True(w.HasFlag(CourtshipSystem.JiltedFlag));
        string said = Render(w, Content.Texts["jilted"].Body);
        Assert.StartsWith($"It is settled, and not in your favour: {t.Name} of {w.House(t.HouseId)!.Name} is to marry {rival.Name} of {w.House(rival.HouseId)!.Name}. The letter", said);
        Plain(said);
    }

    [Fact]
    public void The_great_war_says_who_leads_each_side_and_where_the_house_stands_with_nothing_to_bring()
    {
        var (_, w, _, mine) = Start();
        Assert.Contains("Every house of the Reach is on it", Render(w, Content.Texts["the_war_of_the_reach"].Body));   // before the sides are drawn
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        foreach (var h in w.Houses.Values) h.Bloc = "";
        var lead = others[0]; lead.Bloc = GreatCrisisSystem.HegemonBloc; others[1].Bloc = GreatCrisisSystem.AllianceBloc; others[2].Bloc = GreatCrisisSystem.AllianceBloc;
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id).ToList()) w.Fleets.Remove(f.Id);
        Assert.Equal(0, FleetSystem.StrengthOf(w, mine.Id));
        string side = GreatCrisisSystem.SideSays(w);
        Assert.StartsWith($"{lead.Name} leads one side, ", side); Assert.Contains("; two houses stand against it, ", side);
        Assert.EndsWith("Your house is on neither side: it has no hulls and no worlds to bring, and neither side has counted it", side);
        mine.Bloc = GreatCrisisSystem.AllianceBloc;
        Assert.EndsWith($"Your house is with those against {lead.Name}, though it has no hulls to put on the order of battle: what it holds will be fought over all the same", GreatCrisisSystem.SideSays(w));
        string said = Render(w, Content.Texts["the_war_of_the_reach"].Body);
        Assert.Contains("pinned the order of battle to the wall of your study. " + GreatCrisisSystem.SideSays(w) + ". “It will take", said); Plain(said);
    }

    [Fact]
    public void A_host_of_a_nation_sailing_is_named_in_the_line_under_its_report()
    {
        var w = New(); NationSystem.Seed(w, Content.Nations); var d = Content.Nations.Def("concord")!;
        w.WorldFlags.Add("nation_host_sails:concord");
        string line = ReportFacts.For(w, Def("two_fleets_through_the_marches"), Content);
        Assert.Equal($"The host of {Counted.Mid(d.Name)} is bound for a world of the Reach.", line); Assert.DoesNotContain("The host of The", line);
        // a host whose own name names the nation is not led by the nation's name again (the Institute playthrough, 2026-12-16)
        var host = new Fleet { Id = "host_concord", Name = "The Host of " + Counted.Mid(d.Name), OwnerId = w.Nations.First(x => x.Id == "concord").HouseId };
        w.Fleets[host.Id] = host; w.Log($"{host.Name} is through the march and bound for the Veil: 7 hulls.");
        Assert.Equal($"{host.Name} is through the march and bound for the Veil: 7 hulls.", ReportFacts.For(w, Def("two_fleets_through_the_marches"), Content));
    }

    [Fact]
    public void A_favour_lapsed_with_a_war_is_told_to_you_and_written_in_the_chronicle_in_the_third_person()
    {
        var (tc, w, _, mine) = Start("the_imperial_court");
        var theirs = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        WealthSystem.OweFor(w, theirs.Id, mine.Id); tc.Fleets.DeclareWar(w, mine.Id, theirs.Id); w.News.Clear();
        WealthSystem.Tick(w);
        Assert.False(WealthSystem.FavourOwed(w, theirs.Id, mine.Id));
        Assert.Contains(w.News, n => n.Text.StartsWith($"You are at war with {theirs.Name}: the vote it owed your house will not be given", StringComparison.Ordinal));
        Assert.Contains(w.History, h => h.Text == $"{mine.Name} was at war with {theirs.Name}: the vote {theirs.Name} owed it would not be given, and the favour was gone.");
        Assert.DoesNotContain(w.History, h => h.Text.StartsWith("You are at war", StringComparison.Ordinal));
    }

    // ---------------- 2: no fleet, no world ----------------

    /// <summary>What the events audit reads as the house's own fleet (src/Tools/EventsAudit.cs, HullsOf).</summary>
    private static readonly System.Text.RegularExpressions.Regex HouseFleet = new(@"\byour (?:own )?(?:hulls?|fleets?|ships|squadrons?)\b|\bthe house's (?:hulls?|fleets?|ships|squadrons?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    [Theory]
    [InlineData("the_rumblings")]
    [InlineData("the_war_of_the_reach")]
    [InlineData("two_fleets_through_the_marches")]
    [InlineData("the_great_khan_comes")]
    public void A_card_that_may_come_to_a_house_with_no_fleet_does_not_speak_of_its_fleet(string id)
    {
        Assert.Empty(Def(id).Conditions.OfType<FleetStrengthCondition>());   // it may come to any house
        foreach (var s in Words(id)) Assert.DoesNotMatch(HouseFleet, s);
    }

    [Fact]
    public void The_refused_petition_speaks_of_the_squares_of_the_houses_worlds_only_to_a_house_that_has_one()
    {
        var (_, w, me, mine) = Start(); w.WorldFlags.Add("petition_refused"); mine.Treasury.Credits = 100;
        var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
        Assert.True(w.HoldingsOf(mine.Id).Any(h => h.IsPlanet));
        Assert.Contains(engine.GatherEligible(w, d => d.Id == "the_petition_refused"), e => e.def.Id == "the_petition_refused");
        var other = w.Houses.Values.First(h => h.Id != mine.Id && !World.Outsider(h.Id));
        foreach (var h in w.HoldingsOf(mine.Id).ToList()) h.OwnerId = other.Id;
        Assert.DoesNotContain(engine.GatherEligible(w, d => d.Id == "the_petition_refused"), e => e.def.Id == "the_petition_refused");
        _ = me;
    }

    // ---------------- 3: the days between come when they are meant to ----------------

    [Fact]
    public void The_days_between_has_both_answers_open_to_a_head_on_the_first_rung()
    {
        var (_, w, me, _) = Start("the_new_man"); me.CareerRank = 1; me.AptitudeTraits.Clear();
        var def = Def("the_quiet_competence"); var ctx = new EvalContext(w, new Binding(me.Id), new SplitMix64Rng(0), Content);
        Assert.True(def.Conditions.All(c => c.Evaluate(ctx)));
        Assert.Equal(2, EventEngine.OpenAnswers(def, ctx, w));
    }

    // ---------------- 4: no start opens with its ambition won ----------------

    [Theory]
    [InlineData("the_old_lion")]
    [InlineData("the_new_man")]
    [InlineData("the_fallen_house")]
    [InlineData("the_circling_heir")]
    [InlineData("the_risen_officer")]
    [InlineData("the_imperial_court")]
    [InlineData("the_institute")]
    [InlineData("the_academy")]
    public void No_start_opens_with_the_heads_ambition_already_won(string scenario)
    {
        foreach (int seed in new[] { 1, 7 })
        {
            var w = New(scenario, seed); new TurnController(w, Content).BeginTurn(); var p = w.Protagonist!;
            var aim = OwnAim.For(w, p);
            if (aim != null) Assert.False(aim.Had, $"{scenario} (seed {seed}) opens with {p.Ambition} won: {aim.Stands}");
        }
    }

    [Fact]
    public void The_old_lion_wants_the_consulship_he_has_not_held()
    {
        var w = New(); new TurnController(w, Content).BeginTurn(); var p = w.Protagonist!;
        Assert.Equal(OwnAim.HoldConsulship, p.Ambition);
        var aim = OwnAim.For(w, p)!; Assert.False(aim.Had); Assert.Equal("senate:offices", aim.Target);
        // he leads his bench, but has not been consul: the Senate is not his yet (persona round 5: it was had in the third year)
        var senate = OwnAim.For(w, p, "master_the_senate")!; Assert.False(senate.Had);
        Assert.StartsWith("Stand for consul", senate.Next);
    }

    // ---------------- the newcomer's D3: a fortune made, not moved ----------------

    [Fact]
    public void A_fortune_is_made_and_not_taken_from_the_treasury()
    {
        var (_, w, me, mine) = Start("the_new_man"); me.Ambition = "amass_a_fortune"; me.Purse = 0; mine.Treasury.Credits = AmbitionSystem.FortuneAt + 20;
        int half = AmbitionSystem.FortuneAt / 2;
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Move, "", AmbitionSystem.FortuneAt.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Equal(AmbitionSystem.FortuneAt, me.Purse);
        var aim = OwnAim.For(w, me)!; Assert.False(aim.Had); Assert.Equal(0, aim.Progress);
        Assert.Contains("all of it taken from the treasury", aim.Stands); Assert.DoesNotContain("allowance", aim.Next); Plain(aim.Stands);
        // what goes back into the treasury is taken no longer, and what the head makes counts
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Move, "", (-half).ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Equal(half, WealthSystem.Taken(w, me));
        me.Purse += half;   // earned in the service
        aim = OwnAim.For(w, me)!; Assert.Equal(50, aim.Progress); Assert.Contains($"of which {Money.Credits(half)} was taken from the treasury", aim.Stands);
        me.Ambition = OwnAim.DoubleFortune; Assert.Equal(25, OwnAim.For(w, me)!.Progress);
        me.Ambition = "amass_a_fortune"; me.Purse += half; Assert.True(OwnAim.For(w, me)!.Had);
        // all of it put back, and nothing is counted as taken
        Assert.True(Do(w, new WealthCommand(me.Id, WealthCommand.Move, "", (-me.Purse).ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Equal(0, WealthSystem.Taken(w, me)); Assert.DoesNotContain(WealthSystem.TakenKey(me.Id), w.WorldCounters.Keys);
    }

    // ---------------- the veteran's D10: after the top of the ladder, ambitions with teeth ----------------

    private static void Worlds(World w, House mine, int n)
    {
        foreach (var h in w.Holdings.Values.Where(h => h.Kind == Holding.Planet && h.OwnerId != mine.Id && h.OwnerId.Length > 0 && !World.Outsider(h.OwnerId)).OrderBy(h => h.Id, StringComparer.Ordinal).Take(Math.Max(0, n - Goals.WorldsHeld(w, mine.Id))).ToList())
            h.OwnerId = mine.Id;
    }

    [Fact]
    public void A_head_who_has_had_the_rest_is_offered_six_worlds_and_a_war_won_before_the_purse()
    {
        var (_, w, me, mine) = Start(); me.CareerTrack = "law"; Worlds(w, mine, OwnAim.WorldsAt);
        me.Ambition = "master_the_senate"; w.WorldCounters[OwnAim.WonKey(me, me.Ambition)] = w.Turn - 1;
        foreach (var id in new[] { OwnAim.HoldConsulship, OwnAim.MakeHouseFirst, OwnAim.ActStands, OwnAim.RaiseHeir }) w.WorldCounters[OwnAim.WonKey(me, id)] = 1;   // had them all
        Assert.Equal(new[] { OwnAim.HoldManyWorlds, OwnAim.WinWar, OwnAim.DoubleFortune }, OwnAim.Offered(w, me));
        Assert.All(OwnAim.Offered(w, me), id => Assert.NotNull(Content.Traits.AmbitionOf(id)));
        // six worlds wins the one
        var six = OwnAim.For(w, me, OwnAim.HoldManyWorlds)!; Assert.False(six.Had); Assert.Equal(Goals.WorldsHeld(w, mine.Id) * 100 / OwnAim.ManyWorldsAt, six.Progress); Assert.Contains("of the 6", six.Stands);
        Worlds(w, mine, OwnAim.ManyWorldsAt); Assert.True(OwnAim.For(w, me, OwnAim.HoldManyWorlds)!.Had);
        // a war won before the head set out after one is not the war wanted
        var foe = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        War Won(int ended) { var x = new War { HouseA = mine.Id, HouseB = foe.Id, Since = ended - 2, ScoreA = 6, ScoreB = 1, Ended = ended, NameA = mine.Name, NameB = foe.Name, Ending = "peace" }; w.PastWars.Add(x); return x; }
        Won(w.Turn - 3);
        Assert.True(Do(w, new NextAmbitionCommand(me.Id, OwnAim.WinWar))); Assert.Equal(OwnAim.WinWar, me.Ambition);
        var war = OwnAim.For(w, me)!; Assert.False(war.Had); Assert.Equal(0, war.Progress); Assert.Contains("at war with no one", war.Stands); Plain(war.Stands);
        w.Turn += 2; Won(w.Turn);
        war = OwnAim.For(w, me)!; Assert.True(war.Had); Assert.Equal($"The war with {foe.Name} ended in year {w.Turn}, and went your house's way.", war.Stands);
    }

    // ---------------- the newcomer's D1: the reckoning put off comes ----------------

    [Fact]
    public void The_sum_taken_from_the_margin_is_read_some_years_later()
    {
        var (_, w, me, _) = Start("the_new_man"); var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
        if (!me.AptitudeTraits.Contains("Greedy")) me.AptitudeTraits.Add("Greedy");   // the margin is the greedy one's answer
        engine.Resolve(new FiredEvent(Def("the_governors_seat"), new Binding(me.Id)), w, "govern_for_profit");
        Assert.Contains("took_the_margin", me.Flags);
        var reckoning = Def("the_margin_is_read");
        bool Comes() => reckoning.Conditions.All(c => c.Evaluate(new EvalContext(w, new Binding(me.Id), new SplitMix64Rng(0), Content)));
        for (int y = 0; y < 3; y++) { w.Turn++; Assert.False(Comes(), $"year {y + 1} after"); }
        w.Turn++; Assert.True(Comes());                                                                 // from the fourth year after
        Assert.Equal(2, EventEngine.OpenAnswers(reckoning, new EvalContext(w, new Binding(me.Id), new SplitMix64Rng(0), Content), w));
        string said = Render(w, Content.Texts["the_margin_is_read"].Body); Assert.Contains("read the margins", said); Plain(said);
        engine.Resolve(new FiredEvent(reckoning, new Binding(me.Id)), w, "let_it_stand");
        Assert.DoesNotContain("took_the_margin", me.Flags); Assert.False(Comes());
        Assert.Contains(w.History, h => h.Text.Contains($"found the sum {me.Name} had taken as governor"));
        // one who governed honestly has no reckoning to come
        var (_, w2, me2, _) = Start("the_new_man"); new EventEngine(Content, WorldBuilder.RngFor(w2)).Resolve(new FiredEvent(Def("the_governors_seat"), new Binding(me2.Id)), w2, "govern_justly");
        w2.Turn += 10; Assert.False(reckoning.Conditions.All(c => c.Evaluate(new EvalContext(w2, new Binding(me2.Id), new SplitMix64Rng(0), Content))));
    }

    // ---------------- 5: a level of a skill is said once ----------------

    [Fact]
    public void A_level_of_a_skill_lost_to_the_years_and_won_back_is_not_said_twice()
    {
        var w = New(); var kin = w.Characters["corvin_castellan"]; Assert.Equal(w.Protagonist!.HouseId, kin.HouseId);
        string skill = EducationSystem.All.First(s => EducationSystem.Ceiling(kin, s) >= 6);
        kin.Skills.Clear(); kin.Skills[skill] = 5; kin.Age = 64;
        int Said() => w.History.Count(h => h.Text == $"{kin.Name} had become {EducationSystem.LevelName(6)} in {skill}, at 6 of 10.");
        Assert.True(EducationSystem.Step(w, kin, skill)); Assert.Equal(1, Said());
        new DynastySystem().Tick(w, new SplitMix64Rng(1));                       // 65: the sharpest skill dulls
        Assert.True(kin.Alive); Assert.Equal(5, kin.Skill(skill));
        Assert.True(EducationSystem.Step(w, kin, skill)); Assert.Equal(6, kin.Skill(skill));
        Assert.Equal(1, Said());                                                  // won back: not news
        Assert.True(EducationSystem.Step(w, kin, skill) || EducationSystem.Ceiling(kin, skill) < 7);
        if (kin.Skill(skill) == 7) Assert.Contains(w.History, h => h.Text == $"{kin.Name} had become {EducationSystem.LevelName(7)} in {skill}, at 7 of 10.");   // a new level is

        // the head's mastery is marked once for each level, not again when it is won back
        var p = w.Protagonist!; string own = EducationSystem.All.First(s => EducationSystem.Ceiling(p, s) >= 5);
        p.Skills[own] = 4; Assert.True(EducationSystem.Step(w, p, own)); Assert.True(w.HasFlag(EducationSystem.MasteryFlag));
        w.WorldFlags.Remove(EducationSystem.MasteryFlag); p.Skills[own] = 4;
        Assert.True(EducationSystem.Step(w, p, own)); Assert.False(w.HasFlag(EducationSystem.MasteryFlag));
    }
}
