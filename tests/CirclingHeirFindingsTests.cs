using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What the Circling Heir playthrough of 2026-12-16 found: five suits in seven years told in the same three openings, a wedding
/// said to come "a year after he first asked" in the one year the suit was known, the head of the house that hated you most dying in a line
/// of The people, an answer that shamed a house not saying so in what came of it, and an envoy sent on with nothing done told that "what it
/// does comes at the year's end".</summary>
public class CirclingHeirFindingsTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);

    private static (World w, TurnController tc, Character me, House house) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (w, tc, me, w.House(me.HouseId)!);
    }

    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) != null).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();

    [Fact]
    public void Suits_one_after_another_are_each_told_in_a_telling_not_lately_read()
    {
        var (w, _, me, house) = Start();
        var other = Others(w, house).First(h => w.LivingCharacters().Any(c => c.HouseId == h.Id && c.Id != Economy.HeadOf(w, h)!.Id && c.Age >= 18));
        var suitor = w.LivingCharacters().First(c => c.HouseId == other.Id && c.Id != Economy.HeadOf(w, other)!.Id && c.Age >= 18);
        var told = new List<string>();
        for (int i = 0; i < Questions.SuitTellings; i++)
        {
            var s = new Courtship { Id = "ch_suit_" + i, SuitorId = suitor.Id, TargetId = me.Id, Incoming = true, Since = w.Turn };
            Questions.TellSuit(w, s);
            told.Add(Questions.SuitorSays(w, s, me, suitor, me, true));
        }
        string Opening(string said) => said.Contains("comes to your door") ? "door" : said.Contains("A letter comes") ? "letter" : said.Contains("travelling case") ? "envoy"
            : said.Contains("steward calls with a list") ? "steward" : said.Contains("finds you in the crowd") ? "crowd" : said.Contains("A note from") ? "note" : said;
        Assert.Equal(Questions.SuitTellings, told.Select(Opening).Distinct().Count());   // six suits, six openings
        foreach (var said in told) { Assert.Contains(suitor.Name, said); Assert.Contains("“", said); Assert.DoesNotContain("  ", said); }
    }

    [Fact]
    public void A_suit_asked_as_the_year_ended_and_taken_the_next_is_taken_the_same_year_it_was_heard()
    {
        var (w, _, me, house) = Start();
        var other = Others(w, house)[0]; var suitor = Economy.HeadOf(w, other)!;
        var s = new Courtship { Id = "ch_heard", SuitorId = suitor.Id, TargetId = me.Id, Incoming = true, Since = w.Turn - 1 };
        w.Courtships.Add(s);
        Assert.Equal(w.Turn, CourtshipSystem.HeardIn(s));
        Assert.Contains("the same year", CourtshipSystem.CourtedSays(w, suitor, me));
        Assert.DoesNotContain("a year after", CourtshipSystem.CourtedSays(w, suitor, me));
        // a suit of the house's own is counted from the year it was begun, as before
        Assert.Equal(5, CourtshipSystem.HeardIn(new Courtship { Since = 5, Incoming = false }));
    }

    [Fact]
    public void The_death_of_the_head_of_a_house_that_hated_you_is_a_card_though_someone_else_hated_you_more()
    {
        var (w, _, me, house) = Start();
        var others = Others(w, house); var foeHouse = others[0]; var foe = Economy.HeadOf(w, foeHouse)!; foeHouse.HeadId = foe.Id;
        var worse = w.LivingCharacters().First(c => c.HouseId == others[1].Id && c.Id != Economy.HeadOf(w, others[1])!.Id);
        foreach (var r in w.Relationships.Where(r => r.ToId == me.Id)) r.Disposition = Math.Max(r.Disposition, 0);
        w.Relationship(foe.Id, me.Id).Disposition = -47; w.Relationship(worse.Id, me.Id).Disposition = -86;
        YearMoments.NoteFoe(w, foe);
        Assert.True(w.WorldCounters.ContainsKey(YearMoments.ChiefFoeDiedPrefix + foe.Id));
        Assert.True(w.WorldCounters.ContainsKey(YearMoments.ChiefFoeHeadedPrefix + foe.Id));
        // one who heads no house, and thinks less ill than the worst, is still a line, not a card
        var lesser = w.LivingCharacters().First(c => c.HouseId == others[2].Id && c.Id != Economy.HeadOf(w, others[2])!.Id);
        w.Relationship(lesser.Id, me.Id).Disposition = -47;
        YearMoments.NoteFoe(w, lesser);
        Assert.False(w.WorldCounters.ContainsKey(YearMoments.ChiefFoeDiedPrefix + lesser.Id));
    }

    [Fact]
    public void What_came_of_an_answer_says_the_legitimacy_another_house_lost_by_it()
    {
        var (w, _, _, house) = Start();
        var them = Others(w, house)[0]; int was = them.Legitimacy;
        var before = Changes.Take(w, Content);
        them.Legitimacy = was - 2;
        var item = Assert.Single(Changes.Since(w, Content, before), x => x.Kind == "legitimacy:" + them.Id);
        Assert.Equal(-2, item.Amount); Assert.Contains($"{them.Name}'s legitimacy −2", item.Words); Assert.True(item.Good);
    }

    [Fact]
    public void A_count_of_the_Reachs_past_met_is_not_an_effect_to_come_at_the_years_end()
    {
        var (w, _, _, _) = Start();
        var before = Changes.Take(w, Content);
        w.WorldCounters[Lore.SeenKey] = w.Counter(Lore.SeenKey) + 1;
        Assert.False(Changes.Pending(w, before));
        w.WorldFlags.Add("a_mark_some_rule_reads");
        Assert.True(Changes.Pending(w, before));
    }

    [Fact]
    public void An_appeal_says_what_the_case_was_about_and_what_turned_on_it()
    {
        var (w, tc, me, house) = Start();
        var others = Others(w, house);
        var praetor = w.LivingCharacters().First(c => c.HouseId == others[2].Id);
        var b = new OfficeBusiness { Id = "ch_appeal", Kind = LadderSystem.Appeal, HolderId = me.Id, Turn = w.Turn, HouseA = others[0].Id, HouseB = others[1].Id, RightId = others[0].Id,
            SubjectId = praetor.Id, Stake = 10, Matter = "debt", Weight = LadderSystem.Plain };
        string says = LadderSystem.DutySays(w, Content.Policies, b);
        Assert.Contains($", over {LadderSystem.MatterOf(b)}, with {Money.Credits(10)} on it.", says);
        Assert.Contains("was in the right.", says);
        // and who is before the bench is on the card: the house that appeals, and the praetor whose ruling it is
        w.OfficeWork.RemoveAll(x => x.HolderId == me.Id); w.OfficeWork.Add(b);
        var cast = tc.QuestionOf(Questions.Bench + ":" + b.Id)!.Question!.Cast;
        Assert.Equal(praetor.Id, cast["praetor"]); Assert.Equal(Economy.HeadOf(w, others[0])!.Id, cast["appeals"]);
    }
}
