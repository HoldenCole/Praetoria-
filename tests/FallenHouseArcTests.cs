using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What follows from how the Fallen House answered its fall (content/events/fallen.json): each of the three answers to
/// "How the House Fell" opens a road of its own in the years after, with House Harrow at the end of it. Before 2026-12-16 the answers
/// were said once and nothing came of them.</summary>
public class FallenHouseArcTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static readonly string[] Roads = { "a_page_in_another_hand", "what_the_oath_asks", "an_offer_from_harrow" };

    private static (World w, EventEngine e) Opened()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 7);
        FallenHouse.Open(w);
        return (w, new EventEngine(Content, WorldBuilder.RngFor(w)));
    }

    private static List<string> Eligible(World w, EventEngine e)
    {
        var me = w.Protagonist!; w.House(me.HouseId)!.Treasury.Credits = Math.Max(100, w.House(me.HouseId)!.Treasury.Credits); w.House(me.HouseId)!.Treasury.Influence = 9; w.PoolsFor(me.Id).Influence = 9;
        return e.GatherEligible(w).Select(x => x.def.Id).ToList();
    }

    private static void Answer(World w, EventEngine e, string eventId, string choice)
    {
        var (def, binding) = e.GatherEligible(w).First(x => x.def.Id == eventId);
        e.Resolve(new FiredEvent(def, binding), w, choice);
    }

    private static Character Harrow(World w) => w.Characters["harrow_drusus"];

    [Theory]
    [InlineData("sign_the_last_ledger", "a_page_in_another_hand")]
    [InlineData("harrow_will_answer", "what_the_oath_asks")]
    [InlineData("let_the_fall_lie", "an_offer_from_harrow")]
    public void Each_answer_to_the_fall_opens_its_own_road_some_years_on(string answer, string road)
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, answer);
        Assert.DoesNotContain(road, Eligible(w, e));   // not in the year it is answered
        w.Turn = 5;
        var now = Eligible(w, e);
        Assert.Contains(road, now);
        foreach (var other in Roads.Where(r => r != road)) Assert.DoesNotContain(other, now);
    }

    [Fact]
    public void The_page_laid_before_the_Senate_brings_the_case_to_court_and_the_court_can_clear_the_name()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "sign_the_last_ledger");
        w.Turn = 4;
        int theirs = w.House(Harrow(w).HouseId)!.Legitimacy;
        Answer(w, e, "a_page_in_another_hand", "lay_the_page_before_the_senate");
        Assert.True(w.HasFlag("anvil_case_reopened"));
        Assert.True(w.House(Harrow(w).HouseId)!.Legitimacy < theirs);

        w.Turn = 5;
        Assert.Contains("the_case_of_anvils_rest", Eligible(w, e));
        Answer(w, e, "the_case_of_anvils_rest", "ask_only_for_the_name");
        Assert.Contains("name_cleared", w.Protagonist!.Flags);
        Assert.DoesNotContain("the_case_of_anvils_rest", Eligible(w, e));
    }

    [Fact]
    public void A_page_sold_to_Harrow_is_paid_for_out_of_Harrows_treasury_and_no_case_follows()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "sign_the_last_ledger");
        w.Turn = 4;
        var mine = w.House(w.Protagonist!.HouseId)!; var theirs = w.House(Harrow(w).HouseId)!;
        Eligible(w, e);
        int before = mine.Treasury.Credits, had = theirs.Treasury.Credits;
        Answer(w, e, "a_page_in_another_hand", "sell_the_page_to_harrow");
        Assert.Equal(before + 10, mine.Treasury.Credits); Assert.Equal(had - 10, theirs.Treasury.Credits);
        w.Turn = 6;
        Assert.DoesNotContain("the_case_of_anvils_rest", Eligible(w, e));
    }

    [Fact]
    public void An_oath_kept_for_the_fleet_comes_due_only_when_the_house_has_the_hulls()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "harrow_will_answer");
        w.Turn = 5;
        Answer(w, e, "what_the_oath_asks", "when_the_hulls_are_ready");
        Assert.Contains("oath_waits_on_the_fleet", w.Protagonist!.Flags);
        w.Turn = 6;
        Assert.DoesNotContain("the_hulls_are_ready", Eligible(w, e));   // one tired squadron

        w.Fleets["fleet_voss_home"].Strength = 5;
        Assert.Contains("the_hulls_are_ready", Eligible(w, e));
        Answer(w, e, "the_hulls_are_ready", "keep_the_oath");
        Assert.Contains(w.Wars, x => x.Involves(w.Protagonist!.HouseId) && x.Involves(Harrow(w).HouseId));
        Assert.DoesNotContain("oath_waits_on_the_fleet", w.Protagonist!.Flags);
    }

    [Fact]
    public void An_oath_released_is_asked_no_more()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "harrow_will_answer");
        w.Turn = 5;
        Answer(w, e, "what_the_oath_asks", "release_the_household");
        Assert.DoesNotContain("sworn_against_harrow", w.Protagonist!.Flags);
        w.Fleets["fleet_voss_home"].Strength = 5; w.Turn = 8;
        var now = Eligible(w, e);
        Assert.DoesNotContain("the_hulls_are_ready", now); Assert.DoesNotContain("what_the_oath_asks", now);
    }

    [Fact]
    public void A_letter_sent_back_sealed_turns_the_let_lie_road_into_the_oath()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "let_the_fall_lie");
        w.Turn = 5;
        Answer(w, e, "an_offer_from_harrow", "send_it_back_sealed");
        Assert.Contains("sworn_against_harrow", w.Protagonist!.Flags);
        w.Turn = 6;
        Assert.Contains("what_the_oath_asks", Eligible(w, e));
    }

    [Fact]
    public void An_oath_pressed_in_the_Senate_brings_Harrow_to_answer_it_and_his_sum_ends_the_oath()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "harrow_will_answer");
        w.Turn = 4;
        Answer(w, e, "what_the_oath_asks", "ask_it_every_sitting");
        Assert.Contains("oath_pressed", w.Protagonist!.Flags);
        w.Turn = 5; Assert.DoesNotContain("harrow_answers", Eligible(w, e));
        w.Turn = 6; Assert.Contains("harrow_answers", Eligible(w, e));
        Answer(w, e, "harrow_answers", "take_the_sum");
        Assert.DoesNotContain("sworn_against_harrow", w.Protagonist!.Flags); Assert.DoesNotContain("oath_pressed", w.Protagonist!.Flags);
    }

    [Fact]
    public void A_page_kept_comes_out_of_the_strongbox_years_later_and_can_still_reopen_the_case()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "sign_the_last_ledger");
        w.Turn = 4;
        Answer(w, e, "a_page_in_another_hand", "keep_the_page");
        w.Turn = 6; Assert.DoesNotContain("the_page_in_the_strongbox", Eligible(w, e));
        w.Turn = 7; Assert.Contains("the_page_in_the_strongbox", Eligible(w, e));
        Answer(w, e, "the_page_in_the_strongbox", "lay_it_before_the_senate_now");
        Assert.False(w.HasFlag("anvil_page_kept")); Assert.True(w.HasFlag("anvil_case_reopened"));
        w.Turn = 8; Assert.Contains("the_case_of_anvils_rest", Eligible(w, e));
    }

    [Fact]
    public void Nothing_of_the_road_is_drawn_once_Drusus_Harrow_is_dead()
    {
        var (w, e) = Opened();
        Answer(w, e, FallenHouse.OpeningFlag, "let_the_fall_lie");
        Harrow(w).Alive = false; w.Turn = 5;
        Assert.DoesNotContain("an_offer_from_harrow", Eligible(w, e));
    }

    [Fact]
    public void The_marks_of_the_fall_each_say_what_they_are()
    {
        foreach (var flag in new[] { FallenHouse.FellFlag, "took_anvils_rest", "sworn_against_harrow", "oath_waits_on_the_fleet", "oath_pressed", "name_cleared" })
        {
            Assert.True(Marks.Shown(flag), flag);
            Assert.Contains("Anvil's Rest", Marks.Tip(flag));
        }
    }
}
