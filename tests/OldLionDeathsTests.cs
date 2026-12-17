using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The Old Lion played twelve years in the browser (2026-12-16): the old head's funeral came a year late, behind a reactor's log;
/// the uncle who took up the old head's quarrel died to two cards, one calling him your enemy and one your friend, and his plate said
/// "of the house" of a man of House Oriel; the brother the report called "your younger brother" was "your kin" on his plate; and a mother
/// already courting asked leave to court, which could not be granted.</summary>
public class OldLionDeathsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, TurnController tc, Character me) Start(ulong seed = 7)
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), seed);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        return (w, tc, w.Protagonist!);
    }

    [Fact]
    public void An_old_enemy_outlived_is_one_card_that_says_enemy_and_never_a_second_that_says_friend()
    {
        var (w, _, me) = Start();
        var maren = w.Char("maren_oriel")!;
        me.Life ??= new Life(); me.Life.Enemies[maren.Id] = w.Turn - LifeSystem.OldTieYears;   // an enmity as old as the start says
        RegardBook.Set(w, maren.Id, me.Id, -60, RegardBook.Inherited, "x");
        DynastySystem.Die(w, maren.Id);
        Assert.Contains(me.Life.Deeds, d => d.Kind == "friend" && d.About == maren.Id && d.Text.StartsWith("Outlived ", StringComparison.Ordinal));
        w.Turn++; YearInBrief.Mark(w);
        var cards = YearMoments.For(w, Content).Where(m => m.Lead.Any(f => f.Id == maren.Id)).ToList();
        Assert.Contains(cards, m => m.Kind == YearMoments.Enemy);
        Assert.DoesNotContain(cards, m => m.Kind == YearMoments.Friend);
    }

    [Fact]
    public void The_old_heads_funeral_is_the_first_report_of_the_year_after_his_death_whatever_the_dice()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (w, _, me) = Start(seed);
            DynastySystem.Die(w, me.Id);
            Assert.NotEqual(me.Id, w.ProtagonistId);
            var engine = new EventEngine(Content, WorldBuilder.RngFor(w));
            var first = engine.SelectBriefing(w, 1);
            Assert.Equal("a_death_in_the_house", Assert.Single(first).Def.Id);
        }
    }

    [Fact]
    public void A_brother_written_down_by_the_start_is_your_younger_brother_to_the_head_and_your_uncle_to_his_son()
    {
        var (w, _, me) = Start();
        var bastien = w.Char("bastien_castellan")!; var corvin = w.Char("corvin_castellan")!;
        Assert.Equal("your younger brother", Kinship.Of(w, me, bastien));
        Assert.Equal("your uncle", Kinship.Of(w, corvin, bastien));
        Assert.Equal("", Kinship.Of(w, w.Char("maren_oriel")!, bastien));   // the start's words name nobody of hers
    }

    [Fact]
    public void A_head_who_held_the_seat_before_the_start_is_buried_as_head_for_all_those_years()
    {
        var (w, _, me) = Start();
        var took = Assert.Single(me.Life!.Deeds, d => d.Kind == "head");
        Assert.Equal(68 - 46, took.Age); Assert.Equal("Became head of House Castellan.", took.Text);
        Assert.StartsWith($"Aurel Castellan is dead at {me.Age}, head of House Castellan for {w.Turn - took.Turn} years.", LifeSystem.Eulogy(w, me).Lines[0]);
    }

    [Fact]
    public void A_step_in_the_service_is_said_once_at_the_graveside_with_the_rank_it_reached()
    {
        var (w, _, me) = Start();
        me.Life ??= new Life();
        me.Life.Deeds.Add(new Deed { Turn = 4, Age = 71, Kind = "office", Text = "Went up a step after 4 years in command." });
        me.Life.Deeds.Add(new Deed { Turn = 4, Age = 71, Kind = "rank", Text = "Rose to Fleet Admiral." });
        var f = LifeSystem.Eulogy(w, me);
        Assert.Contains("At 71: rose to Fleet Admiral after 4 years in command.", f.Lines);
        Assert.DoesNotContain(f.Lines, l => l.Contains("went up a step", StringComparison.Ordinal));
        Assert.Single(f.Lines, l => l.StartsWith("At 71:", StringComparison.Ordinal));
    }

    [Fact]
    public void Deeds_of_the_same_age_are_one_line_at_the_graveside()
    {
        var (w, _, me) = Start();
        me.Life ??= new Life(); me.Life.Deeds.Clear();
        me.Life.Deeds.Add(new Deed { Turn = 3, Age = 61, Kind = "office", Text = "Sat as a judge and ruled on the law." });
        me.Life.Deeds.Add(new Deed { Turn = 3, Age = 61, Kind = "rank", Text = "Rose to Justice." });
        var f = LifeSystem.Eulogy(w, me);
        // was "At 61: sat as a judge and ruled on the law. At 61: rose to Justice." (the Old Lion playthrough of 2026-12-17)
        var line = Assert.Single(f.Lines, l => l.StartsWith("At 61:", StringComparison.Ordinal));
        Assert.Equal("At 61: sat as a judge and ruled on the law, and rose to Justice.", line);
    }

    [Fact]
    public void A_suit_begun_answers_the_leave_asked_to_court_and_one_asking_leave_does_not_court_another_meanwhile()
    {
        var (w, _, me) = Start();
        var corvin = w.Char("corvin_castellan")!; var maren = w.Char("maren_oriel")!;
        corvin.Pursuit = new Pursuit { Goal = "win_a_great_love", Request = AmbitionSystem.Love, RequestArg = maren.Id, RequestSince = w.Turn };
        corvin.Flags.Add(AmbitionSystem.AskingChar);
        CourtshipSystem.Begin(w, corvin, maren, own: true);
        Assert.Equal("", corvin.Pursuit.Request);
        Assert.DoesNotContain(AmbitionSystem.AskingChar, corvin.Flags);
    }
}
