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

    [Fact]
    public void A_slight_from_another_house_waits_a_year_as_a_question_with_four_answers()
    {
        var (tc, w, me, mine, ctx) = Start(); var them = Others(w, mine)[0]; var by = Economy.HeadOf(w, them)!;
        Slighted(tc, w, by, me, ctx);
        var sl = Assert.Single(SlightSystem.Waiting(w));
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);
        Assert.Equal($"A Slight from {by.Name}", q.Title);
        Assert.Equal(new[] { SlightSystem.InKind, SlightSystem.Senate, SlightSystem.Gift, SlightSystem.Let }, q.Answers.Select(a => a.Id).ToArray());
        // the deed is told to the head as "you", never by the head's own name
        Assert.DoesNotContain(me.Name, q.Body);
        Assert.Matches(@"\b(you|your)\b", q.Body.Split('\n')[0]);
        Assert.Contains(by.Name, q.Body);
        Assert.All(q.Answers, a => Assert.False(string.IsNullOrWhiteSpace(a.Says)));
        Assert.DoesNotContain("—", q.Body + q.Facts + string.Join(" ", q.Answers.Select(a => a.Says)));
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
