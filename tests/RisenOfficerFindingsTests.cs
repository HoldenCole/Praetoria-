using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the Risen Officer playthrough of 2026-12-16 found: a rival "came to your wedding in white" of a wedding signed before two
/// witnesses and a clerk; "The contract is signed" opened the wedding of a love match; and the suit before this one was told with a
/// semicolon and a colon in one sentence.</summary>
public class RisenOfficerFindingsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    [Fact]
    public void A_slight_made_at_a_wedding_or_its_feast_is_not_said_of_a_wedding_that_had_no_guests()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_risen_officer"), 7);
        var me = w.Protagonist!;
        var by = w.LivingCharacters().First(c => c.HouseId != me.HouseId && c.HouseId.Length > 0);
        w.Marriages.RemoveAll(m => m.Has(me.Id));
        var other = w.LivingCharacters().First(c => c.Id != me.Id && c.Id != by.Id && w.MarriageOf(c.Id) == null);
        w.Turn = 3;   // a marriage that stood before the saga began is no wedding to come back from
        w.Marriages.Add(new Marriage { A = me.Id, B = other.Id, Since = w.Turn, Kind = "love" });

        Assert.True(RegardDeeds.Happened(w, RegardDeeds.Feasted, by, me));
        me.Flags.Add(RegardDeeds.PlainWedding);
        Assert.False(RegardDeeds.Happened(w, RegardDeeds.Feasted, by, me));
        Assert.True(RegardDeeds.Happened(w, RegardDeeds.Wed, by, me));   // a gift can still be sent to a wedding nobody came to

        // the two lines that need guests ask for a feast; the gift asks only for a wedding
        Assert.Equal(RegardDeeds.Feasted, RegardDeeds.Pool.Single(l => l.Deed.Contains("wedding in white")).When);
        Assert.Equal(RegardDeeds.Feasted, RegardDeeds.Pool.Single(l => l.Deed.Contains("marriage at the feast")).When);
        Assert.Equal(RegardDeeds.Wed, RegardDeeds.Pool.Single(l => l.Deed.Contains("wedding gift")).When);
    }

    [Theory]
    [InlineData("a_feast_the_city_will_remember", false)]
    [InlineData("the_two_families_at_one_table", true)]
    [InlineData("sign_and_be_done", true)]
    public void The_wedding_day_writes_down_whether_there_were_guests(string choice, bool plain)
    {
        var effects = Content.Event("the_wedding_day")!.Choice(choice)!.Effects.OfType<SetCharFlagEffect>().Where(e => e.Flag == RegardDeeds.PlainWedding).ToList();
        Assert.Equal(new[] { "self", "spouse" }, effects.Select(e => e.Role).OrderBy(r => r, StringComparer.Ordinal));
        Assert.All(effects, e => Assert.Equal(plain, e.Value));
        Assert.False(Marks.Shown(RegardDeeds.PlainWedding));
    }

    [Fact]
    public void The_wedding_day_does_not_open_on_a_contract()
    {
        var body = Content.Text("the_wedding_day")!.Body;
        Assert.DoesNotContain("contract", body);
    }

    [Fact]
    public void A_demand_to_step_down_gives_its_reason_before_saying_the_province_is_yours_for_life()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var house = w.House(w.Protagonist!.HouseId)!;
        var (planet, idx) = w.ProvincesOf(house.Id).First(x => x.h.OwnerId != house.Id);
        w.SeatDemands.Add(new SeatDemand { Id = "demand_t", HoldingId = planet.Id, Province = idx, ById = planet.OwnerId, AgainstId = house.Id, ForId = planet.OwnerId, Turn = w.Turn,
            Why = "you have given it no cause: it has no other war to fight, it is at least your match in arms, and it wants the province" });
        w.WorldFlags.Add(ProvinceSystem.DemandFlag);
        var body = Assert.Single(tc.Questions, x => x.Question!.Key == "seat:demand_t").Question!.Body;
        Assert.Contains("for itself. You have given it no cause:", body);
        Assert.Contains("and it wants the province. The province is yours for life.", body);
        Assert.DoesNotContain("It is yours for life", body);
    }

    [Fact]
    public void A_suit_in_the_years_moments_is_heard_in_a_year_by_its_number_not_this_year()
    {
        // the moments of year 12 are read as year 13 opens, under "YEAR XII IN BRIEF": "heard at the end of this year" read as year 12
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_risen_officer"), 7);
        var mine = w.Protagonist!.HouseId;
        var them = w.Houses.Values.First(h => h.Id != mine && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).Id;
        w.Turn = 13;
        w.OfficeWork.Add(new OfficeBusiness { Id = "suit_t", Kind = LadderSystem.Case, HouseA = them, HouseB = mine, PlaintiffId = them, Matter = "debt", Stake = 1500, Held = true, Turn = 12 });
        var m = Assert.Single(YearMoments.For(w, Content), x => x.Key == "suit:suit_t");
        Assert.Contains("at the end of year 13", m.Text);
        Assert.Contains("at the end of year 13", m.Line);
        Assert.DoesNotContain("this year", m.Text + m.Line);
        Assert.DoesNotContain("next year", m.Text + m.Line);
    }
}
