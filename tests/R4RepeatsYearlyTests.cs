using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Round 4 of the playtests, the yearly loop (the newcomer's report): the Treasurer's figures move with the Reach; a Minister's
/// desk has a choice of its own; a praetor's case says what it is over and is titled by it; a death that changes your world is not one
/// sentence for every consul, nor "nor does X" of one who knows you; a standing order that does nothing says it may be stopped and then
/// keeps quiet; a report of a city or a dig comes only to a house with people on a world; the household's servant is the chamberlain,
/// not the council's Steward; and three cards whose weak answers had no reason to exist now have one.</summary>
public class R4RepeatsYearlyTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, House house, Character me) Start(string scenario = "the_old_lion", ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), scenario), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, w.House(me.HouseId)!, me);
    }
    private static List<House> Others(World w, House mine) => w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static Character Person(World w, House h, string id, string sex = "male", int age = 40)
    {
        var c = new Character { Id = id, Name = (sex == "female" ? "Livia " : "Gaius ") + id.Replace("_", ""), HouseId = h.Id, Age = age, Sex = sex };
        w.Characters[id] = c; h.Members.Add(id); return c;
    }
    private static void Plain(string s)
    {
        Assert.DoesNotContain("—", s); Assert.DoesNotContain("–", s); Assert.DoesNotContain("(s)", s); Assert.DoesNotContain("  ", s);
    }

    [Fact]
    public void The_treasurers_figures_move_with_the_prosperity_the_lawlessness_and_the_allegiance_of_the_reach()
    {
        var (w, _, _, _) = Start();
        var landed = LadderSystem.Landed(w); Assert.NotEmpty(landed); int was = LadderSystem.LevyOn(w, landed);
        // a house whose worlds prosper by 25 pays half its levy again: 100 credits more, where every head used to be a count times 200
        foreach (var x in w.HoldingsOf(landed[0].Id).Where(x => x.IsPlanet)) x.Prosperity += 25;
        Assert.Equal(was + 1, LadderSystem.LevyOn(w, landed));
        // the lanes: 200 for a region at 20, more the more lawless; the loose regions: about 200 just under 60, a half more at 30
        foreach (var r in w.Regions.Values) { r.Lawlessness = 0; r.Allegiance = 80; }
        var first = w.Regions.Values.First(); var second = w.Regions.Values.Skip(1).First();
        Assert.Equal(0, LadderSystem.LanesCall(w)); Assert.Equal(0, LadderSystem.ReliefCalled(w));
        first.Lawlessness = 20; Assert.Equal(LadderSystem.LaneCall, LadderSystem.LanesCall(w));
        first.Lawlessness = 60; Assert.Equal(LadderSystem.LaneCall * 2, LadderSystem.LanesCall(w));
        second.Lawlessness = 30; Assert.Equal(LadderSystem.LaneCall * 2 + 3, LadderSystem.LanesCall(w));   // 2.5 more, summed before it is rounded
        first.Allegiance = 59; Assert.Equal(LadderSystem.ReliefCall, LadderSystem.ReliefCalled(w));
        first.Allegiance = 30; Assert.Equal(LadderSystem.ReliefCall * 3 / 2, LadderSystem.ReliefCalled(w));
    }

    [Fact]
    public void A_ministers_desk_has_a_choice_of_its_own_and_a_governors_has_not()
    {
        var (w, _, house, me) = Start();
        w.OfficeWork.RemoveAll(b => b.HolderId == me.Id && b.Kind == LadderSystem.Desk);
        var low = new OfficeBusiness { Id = "desk_low", RungId = LadderSystem.Desk, HolderId = me.Id, Kind = LadderSystem.Desk, Turn = w.Turn };
        Assert.DoesNotContain(LadderSystem.Inspect, LadderSystem.ChoicesOf(Content.Offices, low));
        var high = new OfficeBusiness { Id = "desk_high", RungId = LadderSystem.Desk, HolderId = me.Id, Kind = LadderSystem.Desk, Turn = w.Turn, Matter = LadderSystem.HighDesk };
        Assert.Equal(new[] { LadderSystem.Assess, LadderSystem.Press, LadderSystem.Inspect, LadderSystem.Skim }, LadderSystem.ChoicesOf(Content.Offices, high));
        Assert.NotEqual(LadderSystem.DutySays(w, Content.Policies, low), LadderSystem.DutySays(w, Content.Policies, high));
        string says = LadderSystem.DutyChoiceSays(w, Content.Policies, high, LadderSystem.Inspect); Plain(says); Assert.Contains("inspectors", says);
        w.OfficeWork.Add(high);
        house.Treasury.Credits = 1; Assert.NotNull(LadderSystem.DutyRefusal(w, Content.Offices, me, LadderSystem.Desk, LadderSystem.Inspect));   // the wages are to be had
        house.Treasury.Credits = 50; int trust = LadderSystem.Trust(w);
        Assert.Null(LadderSystem.DutyRefusal(w, Content.Offices, me, LadderSystem.Desk, LadderSystem.Inspect));
        LadderSystem.DecideDuty(w, Content.Offices, Content.Policies, me, LadderSystem.Desk, LadderSystem.Inspect);
        Assert.Equal(50 - LadderSystem.InspectCredits, house.Treasury.Credits);
        Assert.True(LadderSystem.Trust(w) > trust || trust >= LadderSystem.TrustCeiling);
        Assert.Contains(w.History, h => h.Text.Contains("sends inspectors round the governors"));
    }

    [Fact]
    public void A_praetors_case_says_what_its_contract_was_for_and_is_titled_by_what_it_is_over()
    {
        var words = Enumerable.Range(0, 60).Select(i => LadderSystem.MatterOf(new OfficeBusiness { Id = "biz_" + i, Kind = LadderSystem.Case, Matter = "contract" })).Distinct().ToList();
        Assert.True(words.Count >= 4, string.Join(" / ", words)); foreach (var s in words) { Plain(s); Assert.Contains("contract", s); }
        var kinds = new[] { "boundary", "debt", "contract", "inheritance", "salvage", LadderSystem.Prize, LadderSystem.Charter, LadderSystem.Violence, LadderSystem.AppealMatter };
        var titles = kinds.Select(k => LadderSystem.CaseTitle(new OfficeBusiness { Kind = LadderSystem.Case, Matter = k })).ToList();
        Assert.Equal(kinds.Length, titles.Distinct().Count()); Assert.DoesNotContain("A Case for Your Ruling", titles);
        Assert.Equal("A Case for Your Ruling", LadderSystem.CaseTitle(new OfficeBusiness { Kind = LadderSystem.Case }));
    }

    [Fact]
    public void A_death_that_changes_your_world_is_not_one_sentence_for_every_consul_nor_nor_does_of_one_who_knows_you()
    {
        var (w, _, house, me) = Start(); var other = Others(w, house)[0];
        var next = Person(w, other, "fallen_next", "female");
        var said = Enumerable.Range(0, 12).Select(i => { var dead = Person(w, other, "fallen_" + i); return YearMoments.FallenWhy(w, dead, next, 0, 0, YearMoments.AsConsul).Replace(dead.Name, "X"); }).Distinct().ToList();
        Assert.True(said.Count >= 2, string.Join(" / ", said)); foreach (var s in said) { Plain(s); Assert.Contains(next.Name, s); }
        // one who has had dealings with you knows your name
        RegardBook.Move(w, next.Id, me.Id, 2, RegardBook.Duty);
        var dead2 = Person(w, other, "fallen_known");
        string known = YearMoments.FallenWhy(w, dead2, next, 0, 0, YearMoments.AsConsul);
        Assert.Contains($"{next.Name} knows it well enough", known); Assert.DoesNotContain("Nor does", known);
    }

    [Fact]
    public void A_standing_order_that_does_nothing_says_it_may_be_stopped_and_then_is_said_only_every_fifth_year()
    {
        var (w, _, house, _) = Start(); var t = Content.Trade;
        house.Treasury.Helium3 = 0; StandingOrders.Set(w, Content.Market, house.Id, Resource.Helium3, true, 3);
        var o = StandingOrders.Find(w, house.Id, Resource.Helium3)!;
        int Told() => w.News.Count(n => n.Text.StartsWith("Your standing order to sell 3", StringComparison.Ordinal));
        var said = new List<bool>();
        for (int y = 1; y <= 6; y++) { w.Turn++; int before = Told(); house.Treasury.Helium3 = 0; StandingOrders.Run(w, t); said.Add(Told() > before); }
        Assert.Equal(new[] { true, true, false, false, true, false }, said);
        Assert.Contains("“Stop it” on the Exchange ends the order.", w.News.Last(n => n.Text.StartsWith("Your standing order to sell 3", StringComparison.Ordinal)).Text);
        Assert.DoesNotContain("Stop it", w.News.First(n => n.Text.StartsWith("Your standing order to sell 3", StringComparison.Ordinal)).Text);
        Assert.Equal(6, o.Idle); Assert.Contains("It has sold nothing for six years.", o.LastSays);
        house.Treasury.Helium3 = 5; w.Turn++; StandingOrders.Run(w, t); Assert.Equal(0, o.Idle);   // it sold: the count starts again
    }

    [Fact]
    public void A_report_of_a_city_or_a_dig_comes_only_to_a_house_with_people_on_a_world_and_our_world_names_a_peopled_one()
    {
        var (w, _, house, me) = Start();
        var planets = w.HoldingsOf(house.Id).Where(x => x.IsPlanet).ToList(); Assert.NotEmpty(planets);
        var ctx = new EvalContext(w, new Binding(me.Id), TestContent.Rng(), Content);
        var peopled = new HoldingCondition("self", "", HoldingCondition.Peopled, CompareOp.Gte, 1);
        foreach (var x in planets) x.Population = 0;
        Assert.False(peopled.Evaluate(ctx)); Assert.True(new HoldingCondition("self", "", "planet", CompareOp.Gte, 1).Evaluate(ctx));
        planets[^1].Population = 5; Assert.True(peopled.Evaluate(ctx));
        foreach (var id in new[] { "landing_day", "under_the_terraces" })
            Assert.Contains(Content.Event(id)!.Conditions, c => c is HoldingCondition { Kind: HoldingCondition.Peopled });
    }

    [Fact]
    public void A_child_with_nowhere_to_go_has_lost_a_parent_and_is_never_one_with_both_at_home()
    {
        // the Imperial Court playthrough of 2026-12-17: a child of the Empress's own house, both parents living, was "a family that cannot
        // keep him, or will not", sitting on the registry steps
        var (w, _, house, me) = Start();
        var other = Others(w, house)[0];
        var father = Person(w, other, "fa_1"); var mother = Person(w, other, "mo_1", "female");
        var child = Person(w, other, "ch_1", age: 9); child.FatherId = father.Id; child.MotherId = mother.Id;
        var role = Content.Event("a_child_with_nowhere_to_go")!.Roles.Single(r => r.Name == "child");
        var gate = Assert.Single(role.Constraints.OfType<ParentsCondition>());
        var ctx = new EvalContext(w, new Binding(me.Id).With("child", child.Id), TestContent.Rng(), Content);
        Assert.Equal(2, ParentsCondition.Living(w, child)); Assert.False(gate.Evaluate(ctx));
        father.Alive = false; Assert.Equal(1, ParentsCondition.Living(w, child)); Assert.True(gate.Evaluate(ctx));
        mother.Alive = false; Assert.True(gate.Evaluate(ctx));
    }

    [Fact]
    public void The_households_servant_is_the_chamberlain_in_the_cards_that_had_him_dust_shelves_as_the_steward()
    {
        foreach (var id in new[] { "the_unsigned_ledger", "word_of_the_outrider", "a_hand_that_was_not_there", "a_letter_unanswered", "the_wedding_day", "widowed", "a_child_with_nowhere_to_go", "a_place_at_the_table" })
        {
            string body = Content.Text(id)!.Body;
            Assert.DoesNotContain("steward", body, StringComparison.OrdinalIgnoreCase); Assert.Contains("chamberlain", body);
        }
    }

    [Fact]
    public void Three_cards_whose_weak_answers_had_no_reason_now_give_every_answer_a_price()
    {
        // the merchants' gift: the quiet purse costs legitimacy that shows; the declared one costs the factors' goodwill, not influence
        var gift = Content.Event("the_merchants_gift")!;
        var accept = gift.Choices.Single(c => c.Id == "accept"); var declare = gift.Choices.Single(c => c.Id == "accept_and_declare");
        Assert.Contains(accept.Effects, e => e is AdjustLegitimacyEffect { Delta: < 0 });
        Assert.True(declare.Cost == null || declare.Cost.Count == 0);
        Assert.Contains(declare.Effects, e => e is AdjustCounterEffect { Key: "estate_offset:merchants", Delta: < 0 });
        // the work of years: going back to work earns something, and teaching costs evenings
        var work = Content.Event("the_work_of_years")!;
        Assert.Contains(work.Choices.Single(c => c.Id == "keep_at_it").Effects, e => e is AdjustResourceEffect { Delta: > 0 });
        Assert.Contains(work.Choices.Single(c => c.Id == "pass_it_on").Effects, e => e is AdjustStressEffect { Delta: > 0 });
        // forty pages of figures: the figures can lose, and win only for one who can carry them
        var figures = Content.Event("the_ministers_dilemma")!;
        Assert.Contains(figures.Choices, c => c.Id == "lose_on_the_figures" && !c.Effects.Any(e => e is AdvanceCareerEffect));
        Assert.NotEmpty(figures.Choices.Single(c => c.Id == "sound_policy").Requirements);
        Assert.Equal(figures.Choices.Select(c => c.Id).OrderBy(x => x), Content.Text("the_ministers_dilemma")!.Choices.Keys.OrderBy(x => x));
    }
}
