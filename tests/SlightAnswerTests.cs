using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Answering a rival (docs/ALIVE_PLAN.md, item 1): a slight dealt to the head, or to one of the head's close family in the house, by
/// one of another house waits a year on the answer, as a question of the year: in kind, before the Senate, with a gift that shames, or let go.
/// Each does what it says; the heads who think well or ill of the slighter read it; and the one slighted, where it was not the head, sees
/// whether the head stood up for them.</summary>
public class SlightAnswerTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static List<House> Others(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true } && !w.AtWar(mine.Id, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
    private static int Regard(World w, Character from, Character to) => Opinion.Of(w, from.Id, to.Id);

    /// <summary>One of another house slights <paramref name="to"/>, and the year turns, so the slight is asked.</summary>
    private static void Slighted(TurnController tc, World w, Character by, Character to, CommandContext ctx)
    {
        w.PoolsFor(by.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(by.Id, to.Id), ctx));
        w.Turn++;
    }

    /// <summary>A grown child of the head, in the house.</summary>
    private static Character Child(World w, Character me, House mine)
    {
        var c = new Character { Id = "slight_child", Name = "Iris " + mine.Name.Replace("House ", ""), HouseId = mine.Id, Age = 20, Sex = "female" };
        if (me.Sex == "female") c.MotherId = me.Id; else c.FatherId = me.Id;
        w.Characters[c.Id] = c; mine.Members.Add(c.Id); return c;
    }

    // The price trend, 2026-12-24: "the second Slight has the same four answers and the same picture".
    [Fact]
    public void The_next_slights_are_not_the_first_card_again()
    {
        var cards = new List<Question>();
        for (int n = 0; n < 4; n++)
        {
            var (tc, w, me, mine, ctx) = Start(); var by = Economy.HeadOf(w, Others(w, mine)[0])!; w.WorldCounters[SlightSystem.AnsweredKey] = n; Slighted(tc, w, by, me, ctx);
            var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight); cards.Add(q);
            Assert.Equal(5, q.Answers.Count); Assert.Equal(SlightSystem.Field, q.Answers[0].Id); Assert.Equal(SlightSystem.InKind, q.Answers[1].Id); Assert.Equal(SlightSystem.Let, q.Answers[4].Id);
            Assert.All(q.Answers, a => { Assert.StartsWith("“", a.Label); Assert.InRange(a.Label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, 5, RequestVoice.LabelWords); });
        }
        Assert.Equal(4, cards.Select(c => c.Scene).Distinct().Count()); Assert.Equal(4, cards.Select(c => string.Join(",", c.Answers.Select(a => a.Id))).Distinct().Count());
    }

    [Fact]
    public void Asking_at_the_door_mends_a_little_unless_the_door_is_shut_and_a_story_told_better_wins_clout()
    {
        var (tc, w, me, mine, ctx) = Start(); var by = Economy.HeadOf(w, Others(w, mine)[0])!; Slighted(tc, w, by, me, ctx);
        int before = Regard(w, by, me), influence = w.PoolsFor(me.Id).Influence;
        Assert.True(tc.Executor.TryExecute(new AnswerSlightCommand(me.Id, by.Id, me.Id, SlightSystem.Ask), ctx));
        Assert.Equal(SlightSystem.AskRegard, Regard(w, by, me) - before); Assert.Equal(influence - 1, w.PoolsFor(me.Id).Influence); Assert.Equal(1, w.Counter(SlightSystem.AnsweredKey));
        var (tc2, w2, me2, mine2, ctx2) = Start(); var by2 = Economy.HeadOf(w2, Others(w2, mine2)[0])!; Slighted(tc2, w2, by2, me2, ctx2);
        RegardBook.Move(w2, by2.Id, me2.Id, -100, RegardBook.Answered, me2.Id, "Hates."); int clout = mine2.Treasury.Influence;
        Assert.Equal($"{by2.Name} would not open the door to you", new AnswerSlightCommand(me2.Id, by2.Id, me2.Id, SlightSystem.Ask).Refusal(ctx2));
        Assert.True(tc2.Executor.TryExecute(new AnswerSlightCommand(me2.Id, by2.Id, me2.Id, SlightSystem.Joke), ctx2)); Assert.Equal(clout + SlightSystem.JokeClout, mine2.Treasury.Influence);
        foreach (var lines in new[] { Enumerable.Range(1, 12).Select(t => SlightSystem.AskSays(me, by, t)), Enumerable.Range(1, 12).Select(t => SlightSystem.JokeSays(me, by, t)) }) Assert.Equal(3, lines.Distinct().Count());
    }

    [Fact]
    public void A_slight_from_another_house_waits_a_year_as_a_question_with_five_answers()
    {
        var (tc, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var by = Economy.HeadOf(w, them)!;
        Slighted(tc, w, by, me, ctx);
        var sl = Assert.Single(SlightSystem.Waiting(w));
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        Assert.Equal($"A Slight from {by.Name}", q.Title);
        Assert.Equal(new[] { SlightSystem.Field, SlightSystem.InKind, SlightSystem.Senate, SlightSystem.Gift, SlightSystem.Let }, q.Answers.Select(a => a.Id).ToArray());
        // the deed is told to the head as "you", never by the head's own name
        Assert.DoesNotContain(me.Name, q.Body);
        Assert.Matches(@"\b(you|your)\b", q.Body.Split('\n')[0]);
        Assert.Contains(by.Name, q.Body);
        Assert.All(q.Answers, a => Assert.False(string.IsNullOrWhiteSpace(a.Says)));
        Assert.DoesNotContain("—", q.Body + q.Facts + string.Join(" ", q.Answers.Select(a => a.Says)));
        // each answer is said in the head's own voice, then the act, within the label's words
        Assert.All(q.Answers, a => { Assert.StartsWith("“", a.Label); Assert.InRange(a.Label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, 5, RequestVoice.LabelWords); });
        Assert.EndsWith("Let it go, and say nothing.", q.Answers[4].Label);
        // unanswered, it is gone the year after
        w.Turn++;
        Assert.Empty(SlightSystem.Waiting(w));
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
    }

    [Theory]
    [InlineData(SlightSystem.InKind)]
    [InlineData(SlightSystem.Senate)]
    [InlineData(SlightSystem.Gift)]
    [InlineData(SlightSystem.Let)]
    public void Each_answer_does_what_it_says_and_the_rest_of_the_Reach_reads_it(string how)
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine); var them = others[0]; var by = Economy.HeadOf(w, them)!;
        // one head who thinks well of the slighter, and one who thinks ill, each thinking nothing of the head yet
        var friend = Economy.HeadOf(w, others[1])!; var foe = Economy.HeadOf(w, others[2])!;
        foreach (var h in w.Houses.Values.Where(h => h.Id != mine.Id && h.Id != them.Id && !World.Outsider(h.Id)))
            if (Economy.HeadOf(w, h) is { } head) w.Relationship(head.Id, by.Id).Disposition = 0;
        w.Relationship(friend.Id, by.Id).Disposition = 80; w.Relationship(foe.Id, by.Id).Disposition = -80;
        w.Relationship(friend.Id, me.Id).Disposition = 0; w.Relationship(foe.Id, me.Id).Disposition = 0;
        var (friends, foes) = SlightSystem.Watchers(w, by);
        Assert.Contains(friend, friends); Assert.Contains(foe, foes);
        Slighted(tc, w, by, me, ctx);
        w.Relationship(by.Id, me.Id).Disposition = 0;
        w.PoolsFor(me.Id).Influence = 5; mine.Treasury.Credits = 100; mine.Legitimacy = 50; them.Legitimacy = 50;
        int fr0 = Regard(w, friend, me), fo0 = Regard(w, foe, me), by0 = Regard(w, by, me);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        var answer = q.Answers.Single(a => a.Id == how);
        Assert.Null(answer.Refusal);
        Assert.True(tc.Executor.TryExecute(answer.Command!, ctx));
        Assert.Empty(SlightSystem.Waiting(w));
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        var (fr, fo) = SlightSystem.Read(how);
        Assert.Equal(fr, Regard(w, friend, me) - fr0);
        Assert.Equal(fo, Regard(w, foe, me) - fo0);
        switch (how)
        {
            case SlightSystem.InKind:
                Assert.Equal(4, w.PoolsFor(me.Id).Influence);
                Assert.Equal(-NeedleRivalCommand.TheyThink, Regard(w, by, me) - by0);
                break;
            case SlightSystem.Senate:
                Assert.Equal(5 - SlightSystem.SenateInfluence, w.PoolsFor(me.Id).Influence);
                Assert.Equal(50 - SlightSystem.SenateTheirs, them.Legitimacy); Assert.Equal(50 + SlightSystem.SenateOurs, mine.Legitimacy);
                Assert.Equal(SlightSystem.SenateRegard, Regard(w, by, me) - by0);
                break;
            case SlightSystem.Gift:
                Assert.Equal(100 - SlightSystem.GiftCredits, mine.Treasury.Credits);
                Assert.Equal(50 - SlightSystem.GiftTheirs, them.Legitimacy);
                Assert.Equal(SlightSystem.GiftRegard, Regard(w, by, me) - by0);
                break;
            default:
                Assert.Equal(5, w.PoolsFor(me.Id).Influence); Assert.Equal(100, mine.Treasury.Credits); Assert.Equal(50, them.Legitimacy);
                Assert.Equal(0, Regard(w, by, me) - by0);
                break;
        }
        // the answer says what the rest will make of it, and Undo names it
        Assert.Contains(by.Name, answer.Says);
        Assert.Contains(by.Name, answer.Command!.Said(w));
    }

    [Theory]
    [InlineData(SlightSystem.Gift, SlightSystem.StoodRegard)]
    [InlineData(SlightSystem.Let, SlightSystem.LeftRegard)]
    public void A_slight_to_the_heads_child_is_answered_for_them_and_they_see_it(string how, int moved)
    {
        var (tc, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var by = Economy.HeadOf(w, them)!;
        var child = Child(w, me, mine); w.Relationship(child.Id, me.Id).Disposition = 0;
        Slighted(tc, w, by, child, ctx);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        Assert.Equal($"A Slight to {child.Name}", q.Title);
        Assert.Contains(child.Name.Split(' ')[0], q.Body);
        mine.Treasury.Credits = 100; int before = Regard(w, child, me);
        Assert.True(tc.Executor.TryExecute(q.Answers.Single(a => a.Id == how).Command!, ctx));
        Assert.Equal(moved, Regard(w, child, me) - before);
    }

    [Fact]
    public void One_slight_is_asked_a_year_the_heads_own_first_and_none_from_the_house_itself()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine);
        var a = Economy.HeadOf(w, others[0])!; var b = Economy.HeadOf(w, others[1])!; var child = Child(w, me, mine);
        w.PoolsFor(a.Id).Influence = 5; w.PoolsFor(b.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(a.Id, child.Id), ctx));
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(b.Id, me.Id), ctx));
        // one of the head's own house slighting the head is the house's own business, not a question
        var cousin = new Character { Id = "slight_cousin", Name = "Corin " + mine.Name.Replace("House ", ""), HouseId = mine.Id, Age = 30, Sex = "male" };
        w.Characters[cousin.Id] = cousin; mine.Members.Add(cousin.Id); w.PoolsFor(cousin.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(cousin.Id, me.Id), ctx));
        w.Turn++;
        Assert.Equal(2, SlightSystem.Waiting(w).Count);
        Assert.DoesNotContain(SlightSystem.Waiting(w), s => s.ById == cousin.Id);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        Assert.Equal($"A Slight from {b.Name}", q.Title);
        // once it is answered no other is asked that year: the one to the child goes by (the playthrough: three slights one after another)
        Assert.True(tc.Executor.TryExecute(new AnswerSlightCommand(me.Id, b.Id, me.Id, SlightSystem.Let), ctx));
        Assert.Single(SlightSystem.Waiting(w));
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
    }

    [Fact]
    public void A_slight_dealt_in_the_year_one_was_answered_is_felt_but_not_asked_so_one_comes_every_other_year_at_most()
    {
        var (tc, w, me, mine, ctx) = Start(); var others = Others(w, mine);
        var a = Economy.HeadOf(w, others[0])!; var b = Economy.HeadOf(w, others[1])!;
        Slighted(tc, w, a, me, ctx);
        Assert.True(tc.Executor.TryExecute(new AnswerSlightCommand(me.Id, a.Id, me.Id, SlightSystem.Let), ctx));
        // the same year, after the answer, another house slights the head (the playthrough: one a year for eleven years)
        w.PoolsFor(b.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(b.Id, me.Id), ctx));
        Assert.Equal(SlightSystem.Quiet, w.SlightsDealt.Last().Answer);
        w.Turn++;
        Assert.Empty(SlightSystem.Waiting(w));
        Assert.DoesNotContain(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        // a year with no answer given asks the next one
        w.PoolsFor(b.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(b.Id, me.Id), ctx));
        Assert.Equal("", w.SlightsDealt.Last().Answer);
        w.Turn++;
        Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
    }

    [Theory]
    [InlineData(SlightSystem.Gift, true)]
    [InlineData(SlightSystem.Let, true)]
    [InlineData(SlightSystem.InKind, false)]
    public void A_slight_let_go_or_answered_with_a_gift_rests_the_next_from_the_same_one_and_one_answered_in_kind_does_not(string how, bool rests)
    {
        var (tc, w, me, mine, ctx) = Start(); var a = Economy.HeadOf(w, Others(w, mine)[0])!;
        w.PoolsFor(me.Id).Influence = 10; me.Purse = 0; w.House(mine.Id)!.Treasury.Credits = 100;
        Slighted(tc, w, a, me, ctx);
        Assert.True(tc.Executor.TryExecute(new AnswerSlightCommand(me.Id, a.Id, me.Id, how), ctx));
        w.Turn += 2;   // two years on, the same one slights the head again
        w.PoolsFor(a.Id).Influence = 5; Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(a.Id, me.Id), ctx));
        w.Turn++;
        Assert.Equal(rests, !SlightSystem.Waiting(w).Any(s => s.ById == a.Id));
    }

    [Fact]
    public void A_slight_answered_in_kind_is_a_slight_of_the_heads_own_and_is_told_as_one()
    {
        var (tc, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var by = Economy.HeadOf(w, them)!;
        Slighted(tc, w, by, me, ctx);
        w.PoolsFor(me.Id).Influence = 5;
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        Assert.True(tc.Executor.TryExecute(q.Answers.Single(a => a.Id == SlightSystem.InKind).Command!, ctx));
        // kept under the slighter's note of slights, as the head's deed
        Assert.Contains(RegardBook.Notes(w, by.Id, me.Id), n => n.Cause == RegardBook.Slight && n.Detail == me.Id);
        // and the head's slight is not itself a question for the slighter's house
        Assert.Empty(SlightSystem.Waiting(w));
    }
}

/// <summary>Slights that know what has happened (docs/ALIVE_PLAN.md, item 1): a wound, a war lost or a battle won, a wedding, a birth, a death
/// in the family, or a war between the two houses brings a slight about it, ahead of the rest, while the house has not read it lately.</summary>
public class SlightsThatKnowTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (World w, Character me, Character by) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn(); var me = w.Protagonist!;
        var them = w.Houses.Values.Where(h => h.Id != me.HouseId && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true } && !w.AtWar(me.HouseId, h.Id)).OrderBy(h => h.Id, StringComparer.Ordinal).First();
        return (w, me, Economy.HeadOf(w, them)!);
    }
    private static int Picked(World w, Character by, Character to)
    {
        var (deed, _) = RegardDeeds.SlightTold(w, by, to);
        return Enumerable.Range(0, RegardDeeds.Pool.Length).Single(i => deed.StartsWith(RegardDeeds.Fill(w, RegardDeeds.Pool[i].Deed, by, to) + " ", StringComparison.Ordinal));
    }

    [Fact]
    public void A_wound_brings_a_slight_about_the_wound_and_none_comes_without_one()
    {
        var (w, me, by) = Start();
        me.Flags.Remove(LifeSystem.WoundedChar);
        for (int i = 0; i < 6; i++) Assert.NotEqual(RegardDeeds.Wounded, RegardDeeds.Pool[Picked(w, by, me)].When);
        me.Flags.Add(LifeSystem.WoundedChar);
        Assert.Equal(RegardDeeds.Wounded, RegardDeeds.Pool[Picked(w, by, me)].When);
    }

    [Fact]
    public void A_war_between_the_houses_is_known()
    {
        var (w, me, by) = Start();
        w.Wars.Add(new War { HouseA = by.HouseId, HouseB = me.HouseId, Since = w.Turn });
        Assert.True(RegardDeeds.Happened(w, RegardDeeds.AtWar, by, me));
        Assert.Equal(RegardDeeds.AtWar, RegardDeeds.Pool[Picked(w, by, me)].When);
    }

    [Fact]
    public void Each_that_knows_is_read_once_in_twenty_years_and_then_the_house_hears_the_others()
    {
        var (w, me, by) = Start();
        me.Flags.Add(LifeSystem.WoundedChar);
        int wounds = RegardDeeds.Pool.Count(p => p.When == RegardDeeds.Wounded);
        var seen = Enumerable.Range(0, wounds).Select(_ => Picked(w, by, me)).ToList();
        Assert.Equal(wounds, seen.Distinct().Count());
        Assert.All(seen, i => Assert.Equal(RegardDeeds.Wounded, RegardDeeds.Pool[i].When));
        // all read: the next is one of the rest, not a wound line again
        Assert.NotEqual(RegardDeeds.Wounded, RegardDeeds.Pool[Picked(w, by, me)].When);
    }

    [Fact]
    public void Every_line_that_knows_names_a_thing_that_can_happen()
    {
        var kinds = new[] { RegardDeeds.Wounded, RegardDeeds.Lost, RegardDeeds.Won, RegardDeeds.Wed, RegardDeeds.Feasted, RegardDeeds.Upstart, RegardDeeds.Born, RegardDeeds.Mourning, RegardDeeds.AtWar };
        Assert.All(RegardDeeds.Pool.Where(p => p.When.Length > 0), p => Assert.Contains(p.When, kinds));
        Assert.All(kinds, k => Assert.True(RegardDeeds.Pool.Count(p => p.When == k) >= 2, k));
    }

    /// <summary>A slight answered twice the same way is not written up in the same words twice (the Old Lion playthrough of 2026-12-17: "and the
    /// capital talked of nothing else for a week", years 5 and 9).</summary>
    [Fact]
    public void A_slight_answered_the_same_way_in_other_years_is_not_always_written_the_same()
    {
        var me = new Character { Id = "me", Name = "Corvin Castellan", Sex = "male" }; var by = new Character { Id = "by", Name = "Maren Oriel", Sex = "female" };
        var gifts = Enumerable.Range(1, 12).Select(t => SlightSystem.GiftSays(me, by, t)).Distinct().ToList();
        var senates = Enumerable.Range(1, 12).Select(t => SlightSystem.SenateSays(me, by, null, "House Oriel", t)).Distinct().ToList();
        Assert.True(gifts.Count >= 2); Assert.True(senates.Count >= 2);
        Assert.All(gifts.Concat(senates), l => { Assert.StartsWith("Corvin Castellan ", l); Assert.Contains("Maren Oriel", l); Assert.EndsWith(".", l); });
    }
}
