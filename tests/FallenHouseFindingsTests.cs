using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the Fallen House playthrough of 2026-12-16 found: a suitor's house was told "Mira is willing" in the year Mira asked your
/// leave to marry somebody else, and neither question said the other was waiting.</summary>
public class FallenHouseFindingsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    [Fact]
    public void Two_matches_for_one_hand_in_one_year_each_say_the_other()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var sister = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Sex == "female" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var men = w.LivingCharacters().Where(c => c.HouseId != house.Id && c.HouseId.Length > 0 && !World.Outsider(c.HouseId) && c.Sex == "male" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var loved = men.First(); var suitor = men.First(c => c.HouseId != loved.HouseId);
        w.Courtships.RemoveAll(x => x.SuitorId == sister.Id || x.TargetId == sister.Id);
        w.Courtships.Add(new Courtship { Id = "own_t", SuitorId = sister.Id, TargetId = loved.Id, Own = true, AskingSince = w.Turn, Since = w.Turn, Favour = 70, Wish = 70 });
        w.Courtships.Add(new Courtship { Id = "door_t", SuitorId = suitor.Id, TargetId = sister.Id, Incoming = true, Since = w.Turn, Favour = 40 });

        string door = tc.QuestionOf(Questions.Suitor + ":door_t")!.Question!.Body;
        Assert.DoesNotContain(" is willing.", door);
        Assert.Contains($"has asked your leave to marry {loved.Name} of {CourtshipSystem.HouseSaid(w.House(loved.HouseId))}, and would rather have that match.", door);

        string leave = tc.QuestionOf(Questions.Leave + ":own_t")!.Question!.Body;
        Assert.Contains($"has asked for her hand for {suitor.Name} this year as well.", leave);
    }

    [Fact]
    public void A_suitor_at_the_door_with_no_other_match_waiting_is_said_as_before()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var sister = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Sex == "female" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var suitor = w.LivingCharacters().First(c => c.HouseId != house.Id && c.HouseId.Length > 0 && !World.Outsider(c.HouseId) && c.Sex == "male" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        w.Courtships.RemoveAll(x => x.SuitorId == sister.Id || x.TargetId == sister.Id);
        w.Courtships.Add(new Courtship { Id = "door_t", SuitorId = suitor.Id, TargetId = sister.Id, Incoming = true, Since = w.Turn, Favour = 40 });
        Assert.Contains(" is willing.", tc.QuestionOf(Questions.Suitor + ":door_t")!.Question!.Body);
    }

    [Fact]
    public void A_suitor_for_a_widow_is_told_she_is_one()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        var sister = w.LivingCharacters().First(c => c.HouseId == house.Id && c.Id != me.Id && c.Sex == "female" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null);
        var men = w.LivingCharacters().Where(c => c.HouseId != house.Id && c.HouseId.Length > 0 && !World.Outsider(c.HouseId) && c.Sex == "male" && c.Age >= 18 && DynastySystem.Spouse(w, c) == null)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var husband = men.First(); var suitor = men.First(c => c.HouseId != husband.HouseId);
        w.Courtships.RemoveAll(x => x.SuitorId == sister.Id || x.TargetId == sister.Id);
        CourtshipSystem.Wed(w, sister, husband, CourtshipSystem.Arranged, log: false);
        husband.Alive = false; w.DiedIn[husband.Id] = w.Turn - 1; CourtshipSystem.Bereave(w, husband);
        Assert.Null(DynastySystem.Spouse(w, sister));
        w.Courtships.Add(new Courtship { Id = "door_t", SuitorId = suitor.Id, TargetId = sister.Id, Incoming = true, Since = w.Turn, Favour = 40 });
        string body = tc.QuestionOf(Questions.Suitor + ":door_t")!.Question!.Body;
        Assert.Contains($"has been a widow since {husband.Name} died in year {w.Turn - 1}.", body);
    }

    [Theory]
    [InlineData("the_fallen_house", false)]
    [InlineData("the_old_lion", false)]
    [InlineData("the_new_man", true)]
    [InlineData("the_risen_officer", true)]
    public void A_sneer_at_a_new_name_is_made_only_of_a_new_house(string start, bool upstart)
    {
        // the Fallen House run: "So bright. So new." of a barony that had sat in the Senate for generations
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var by = w.LivingCharacters().First(c => c.HouseId != me.HouseId && c.HouseId.Length > 0 && !World.Outsider(c.HouseId));
        Assert.Equal(upstart, RegardDeeds.Happened(w, RegardDeeds.Upstart, by, me));
        Assert.Equal(RegardDeeds.Upstart, RegardDeeds.Pool.Single(l => l.Said.Contains("So new.")).When);
        Assert.Equal(RegardDeeds.Upstart, RegardDeeds.Pool.Single(l => l.Deed.Contains("which of the seven ships")).When);
        Assert.DoesNotContain(RegardDeeds.Pool, l => l.When != RegardDeeds.Upstart && (l.Said + l.Again).Contains("new name"));
    }

    [Fact]
    public void A_house_is_rich_again_only_when_it_is_as_rich_as_the_middle_of_the_Reach()
    {
        // the Fallen House run: "rich again" in year 5 by waiting, the house 23rd of 31 in worth, as every house grew richer
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_fallen_house"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var house = w.House(me.HouseId)!;
        me.Ambition = "restore_house_fortunes"; house.Debt = 0; house.Treasury.Credits = 100;
        var others = w.Houses.Values.Where(h => h.Id != house.Id && !World.Outsider(h.Id) && PolitySystem.InReach(w, h.Id)).ToList();
        house.Wealth = AmbitionSystem.RestoredAt + 10;
        foreach (var h in others) h.Wealth = AmbitionSystem.RestoredAt * 2;
        int kept = AmbitionSystem.RestoredBar(w); w.WorldCounters.Remove(Goals.RestoredBarKey); w.WorldCounters.Remove(Goals.StartWorthKey);   // the figure is set as the saga begins; here it is reckoned again
        Assert.True(kept >= AmbitionSystem.RestoredAt);
        var aim = OwnAim.For(w, me)!;
        Assert.False(aim.Had);
        Assert.Contains("the figure does not move", aim.Stands);
        Assert.Equal(AmbitionSystem.RestoredAt * 2, AmbitionSystem.RestoredBar(w));
        // a Reach poorer than the figure: the figure stands
        foreach (var h in others) h.Wealth = AmbitionSystem.RestoredAt / 2;
        Assert.Equal(AmbitionSystem.RestoredAt, AmbitionSystem.RestoredBar(w));
        Assert.True(OwnAim.For(w, me)!.Had);
    }
}
