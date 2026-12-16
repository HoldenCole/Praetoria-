using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.Rng;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the players of the persona round wrote down in passing, as they played (docs/PERSONA_PLAYTEST.md, round 5): the coming of
/// age kept for a married daughter of twenty-six, "your heir" said of the third in line, an adopted sister "kinswoman by marriage", an
/// Aspirant of eighteen years at eighteen, the birth of the heir unannounced, a mentor's death one line in the brief, a war won with no
/// hull lost said to have kept the yards busy, a triumph voted to the protégé who had the fleet that year, and in-laws' levies sent into
/// the line against the house they are bound to.</summary>
public class PersonaLogFixesTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static World Fallen() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_fallen_house"), 7);
    private static Character Add(World w, string houseId, string id, int age, string sex = "female")
    {
        var c = new Character { Id = id, Name = "Test " + id, HouseId = houseId, Age = age, Sex = sex, Health = 90, Alive = true };
        w.Characters[id] = c; w.House(houseId)!.Members.Add(id); return c;
    }

    [Fact]
    public void The_coming_of_age_is_this_years_news_and_nobody_elses_ten_years_on()
    {
        var w = Fallen(); var me = w.Protagonist!;
        var kid = Add(w, me.HouseId, "t_kid", 15); kid.FatherId = me.Id;
        new DynastySystem().Tick(w, new SplitMix64Rng(1));
        Assert.Equal(16, kid.Age); Assert.Contains(DynastySystem.ComeOfAgeFlag, kid.Flags);
        new DynastySystem().Tick(w, new SplitMix64Rng(1));
        Assert.Equal(17, kid.Age); Assert.DoesNotContain(DynastySystem.ComeOfAgeFlag, kid.Flags);
    }

    [Fact]
    public void The_first_rung_counts_from_the_year_of_majority_not_from_birth()
    {
        var w = Fallen(); var me = w.Protagonist!; w.Turn = 21;
        var asp = Add(w, me.HouseId, "t_aspirant", 18); asp.CareerTrack = "law"; asp.CareerRank = 0; asp.RankSeen = 0; asp.RankTurn = 3;
        Assert.Equal(2, DynastySystem.YearsInRank(w, asp));   // an Aspirant at eighteen has been one two years, not eighteen
        asp.CareerRank = 1; asp.RankSeen = 1;
        Assert.Equal(18, DynastySystem.YearsInRank(w, asp));   // a rung above the first is counted as it was marked
    }

    [Fact]
    public void A_report_that_says_the_heir_finds_the_first_in_line_only()
    {
        var w = Fallen(); var me = w.Protagonist!;
        var line = DynastySystem.Line(w, me);
        Assert.True(line.Count >= 1);
        var first = line[0];
        var cond = new InLineCondition("heir", "self", true, first: true);
        Assert.True(cond.Evaluate(new EvalContext(w, new Binding(me.Id).With("heir", first.Id), TestContent.Rng(), Content)));
        var later = Add(w, me.HouseId, "t_younger", 3); later.FatherId = me.Id;
        if (DynastySystem.FindHeir(w, me)?.Id != later.Id)
        {
            Assert.True(new InLineCondition("heir", "self", true).Evaluate(new EvalContext(w, new Binding(me.Id).With("heir", later.Id), TestContent.Rng(), Content)));
            Assert.False(cond.Evaluate(new EvalContext(w, new Binding(me.Id).With("heir", later.Id), TestContent.Rng(), Content)));
        }
        // The Handover may name one further down the line (one struck out or above the head is passed over), so its words no longer say the
        // one it names "waits in the natural order of things": the family player read that as "your heir" of the third in line
        Assert.DoesNotContain("natural order", Content.Text("the_abdication")!.Body);
    }

    [Fact]
    public void An_adopted_child_is_sister_or_brother_to_the_children_of_the_one_who_adopted_them()
    {
        var w = Fallen(); var me = w.Protagonist!; me.Sex = "female";
        var mira = Add(w, me.HouseId, "t_mira", 26); mira.MotherId = me.Id;
        var sabina = Add(w, me.HouseId, "t_sabina", 18); sabina.AdoptedById = me.Id; sabina.BornHouseId = "elsewhere";
        Assert.Equal("adopted by you", Kinship.Of(w, me, sabina));
        Assert.Equal("your sister by adoption", Kinship.Of(w, mira, sabina));
        Assert.Equal("your sister by adoption", Kinship.Of(w, sabina, mira));
        Assert.Equal("your adoptive mother", Kinship.Of(w, sabina, me));
        Assert.Equal(Ties.Sibling, Ties.Of(w, mira, sabina).Kind);
    }

    [Fact]
    public void A_child_of_your_own_is_a_card_and_a_grandchild_a_notice()
    {
        Assert.True(YearMoments.ChildBorn >= YearMoments.CardAt);
        Assert.True(YearMoments.GrandchildBorn < YearMoments.CardAt);
    }

    [Fact]
    public void A_war_won_with_the_purse_and_no_hull_lost_is_dear_not_costly()
    {
        var w = Fallen(); var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var foe = w.Houses.Values.First(h => h.Id != mine.Id && !World.Outsider(h.Id));
        var war = new War { HouseA = mine.Id, HouseB = foe.Id, Since = w.Turn, ClosedThrough = w.Turn, DeclaredHullsA = 6 }; w.Wars.Add(war);
        mine.Treasury.Credits = 500; WarLedger.Cost(w, mine.Id, 200, 0);
        Assert.Equal(2, WarLedger.Toll(w, war, mine.Id));
        Assert.DoesNotContain(MomentWords.Pools[MomentWords.WarWonDear], l => l.Contains("yards", StringComparison.Ordinal) || l.Contains("lighter than it left", StringComparison.Ordinal) || l.Contains("names of the lost", StringComparison.Ordinal));
    }

    [Fact]
    public void A_triumph_is_voted_to_the_one_who_won_the_victories_not_to_whoever_has_the_fleet_now()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; var mine = w.House(me.HouseId)!;
        var protege = Add(w, mine.Id, "t_protege", 28, "male"); protege.CareerTrack = "military"; protege.CareerRank = 2; w.Pools[protege.Id] = ActionPools.ForNpc();
        foreach (var f in w.Fleets.Values.Where(f => f.AdmiralId == me.Id)) f.AdmiralId = protege.Id;   // the fleet handed on
        w.WorldCounters[CaesarSystem.LaurelKey(me.Id)] = 3;
        Assert.Equal(me.Id, CaesarSystem.Laureate(w, mine)?.Id);
        Assert.Null(tc.Caesar.TriumphRefusal(w, mine));
        tc.Caesar.TriumphVoted(w, mine, null, passed: true);
        Assert.NotNull(TriumphSystem.Waiting(w, me.Id));
        Assert.Null(TriumphSystem.Waiting(w, protege.Id));
    }
}
