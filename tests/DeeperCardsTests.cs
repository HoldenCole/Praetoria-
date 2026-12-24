using Praetoria.Core;
using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The slights and the requests, the barest cards of the card audit of 2026-12-17 (a line and a quote): each now says what lies
/// under it and what came before.</summary>
public class DeeperCardsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static Character Rival(World w, House mine) =>
        w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && Economy.HeadOf(w, h) is { Alive: true } && !w.AtWar(mine.Id, h.Id))
            .OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => Economy.HeadOf(w, h)!).First();
    private static void Slighted(TurnController tc, World w, Character by, Character to, CommandContext ctx)
    {
        w.PoolsFor(by.Id).Influence = 5;
        Assert.True(tc.Executor.TryExecute(new NeedleRivalCommand(by.Id, to.Id), ctx));
        w.Turn++;
    }
    private static Question SlightCard(TurnController tc) => Assert.Single(Questions.Of(tc, Content), x => x.Kind == Questions.Slight);

    [Fact]
    public void A_slight_says_what_lies_under_it_and_how_the_houses_stand()
    {
        var (tc, w, me, mine, ctx) = Start(); var by = Rival(w, mine); string first = by.Name.Split(' ')[0];
        RegardBook.Set(w, by.Id, me.Id, -30, RegardBook.Vote);
        Slighted(tc, w, by, me, ctx);
        var paras = SlightCard(tc).Body.Split('\n');
        Assert.Equal(3, paras.Length);
        Assert.StartsWith($"With {first}, it comes down to how you have voted in the chamber.", paras[2]);
        Assert.Contains(Counted.Mid(w.House(by.HouseId)!.Name), paras[2]);
        Assert.Matches("stands (above|below) your house|stand about level", paras[2]);
        Assert.DoesNotContain("The last time", paras[2]);   // nothing came before
    }

    [Fact]
    public void A_slight_from_one_with_no_quarrel_says_so_and_the_next_remembers_the_last_answer()
    {
        var (tc, w, me, mine, ctx) = Start(); var by = Rival(w, mine); string first = by.Name.Split(' ')[0];
        RegardBook.Set(w, by.Id, me.Id, 10, RegardBook.Vote);
        Slighted(tc, w, by, me, ctx);
        Assert.Contains($"{first} has no quarrel with you that you know of", SlightCard(tc).Body);
        Assert.True(tc.Executor.TryExecute(new AnswerSlightCommand(me.Id, by.Id, me.Id, SlightSystem.InKind), ctx));
        w.Turn++;   // a new year, when a slight may be asked again
        Slighted(tc, w, by, me, ctx);
        Assert.Contains($"The last time, you answered {Pronoun.Him(by)} in kind.", SlightCard(tc).Body);
    }

    [Fact]
    public void A_slight_names_whose_quarrel_was_handed_down_and_says_slight_for_slight_once_it_is()
    {
        // the Old Lion and Imperial Court playthroughs, 2026-12-18: "what the head before you did", no head named; and "old slights, given
        // and returned" from four heads of house in one game
        var (tc, w, me, mine, ctx) = Start(); var by = Rival(w, mine); string first = by.Name.Split(' ')[0];
        var old = new Character { Id = "deep_old_head", Name = "Old Test", HouseId = mine.Id, Age = 70, Sex = "male", Alive = false };
        w.Characters[old.Id] = old;
        foreach (var n in RegardBook.Notes(w, by.Id, me.Id).ToList()) RegardBook.Move(w, by.Id, me.Id, -n.Amount, n.Cause, n.Detail);
        RegardBook.Set(w, by.Id, me.Id, -30, RegardBook.Inherited, old.Id);
        Slighted(tc, w, by, me, ctx);
        Assert.Contains($"{first}'s quarrel was with Old Test, and it passed to you with the house.", SlightCard(tc).Body);
        Assert.DoesNotContain("what the head before you did", SlightCard(tc).Body);

        var (tc2, w2, me2, mine2, ctx2) = Start(); var by2 = Rival(w2, mine2); string first2 = by2.Name.Split(' ')[0];
        RegardBook.Set(w2, by2.Id, me2.Id, -5, RegardBook.Vote);
        Slighted(tc2, w2, by2, me2, ctx2);
        Assert.True(tc2.Executor.TryExecute(new AnswerSlightCommand(me2.Id, by2.Id, me2.Id, SlightSystem.InKind), ctx2));
        RegardBook.Move(w2, by2.Id, me2.Id, -40, RegardBook.Slight, by2.Id);   // the slights the worst of it now
        w2.Turn++;
        Slighted(tc2, w2, by2, me2, ctx2);
        string body = SlightCard(tc2).Body;
        Assert.Contains($"With {first2}, it is slight for slight now: your house has paid {Pronoun.Him(by2)} back once", body);
        Assert.DoesNotContain("old slights, given and returned", body);
    }

    private static (TurnController tc, World w, Character c) Asker(Pursuit u)
    {
        var (tc, w, me, house, _) = Start();
        var c = new Character { Id = "deep_ask", Name = "Iris Test", HouseId = house.Id, Age = 30, Sex = "female", Ambition = u.Goal, FatherId = me.Sex == "female" ? "" : me.Id, MotherId = me.Sex == "female" ? me.Id : "" };
        w.Characters[c.Id] = c; house.Members.Add(c.Id); c.Pursuit = u;
        return (tc, w, c);
    }
    private static string Body(TurnController tc, Character c) => Questions.Of(tc, Content).Single(q => q.Key == Questions.Request + ":" + c.Id).Body;

    [Fact]
    public void A_request_opens_on_a_scene_and_says_what_it_is_for_and_how_you_answered_before()
    {
        var (tc, w, c) = Asker(new Pursuit { Goal = "amass_a_fortune", Request = AmbitionSystem.Stake, RequestArg = "20" });
        w.Turn = Math.Max(w.Turn, 5); c.Pursuit!.Since = 1;   // a wish older than the story is not dated from its first year
        Assert.Contains("It is a step toward what she has wanted for as long as anyone here can remember: a fortune of her own.", Body(tc, c));
        c.Pursuit!.Since = w.Turn - 3;
        string body = Body(tc, c);
        Assert.StartsWith("Iris ", body);
        Assert.True(body.IndexOf('“') > body.IndexOf("asks the house to stake", StringComparison.Ordinal), "the scene is told, not said");
        Assert.Contains("It is a step toward what she has wanted these three years: a fortune of her own.", body);
        Assert.Contains("She has not asked you for anything toward it before.", body);
        c.Pursuit.Helped = 1; c.Pursuit.Refused = 2; c.Pursuit.Setbacks = 1;
        body = Body(tc, c);
        Assert.Contains("She has tried for it once already, and failed.", body);
        Assert.Contains("Of what she has asked toward it, you have helped once and said no twice.", body);
        Assert.DoesNotContain("has not asked you", body);
    }

    [Fact]
    public void A_request_put_off_says_you_said_not_yet_and_not_that_it_is_the_first()
    {
        var (tc, w, c) = Asker(new Pursuit { Goal = "win_a_great_love", Request = AmbitionSystem.Season, Deferred = true });
        string body = Body(tc, c);
        Assert.Contains("year after you told her not yet", body);
        Assert.Equal(1, body.Split("not yet").Length - 1);   // told once, in the scene, and not again at the end
        Assert.DoesNotContain("has not asked you", body);
        Assert.DoesNotContain("a step toward", body);   // a season at home is not a step toward an ambition
    }

    [Fact]
    public void A_command_asked_again_after_not_yet_is_a_new_scene_in_new_words()
    {
        // the Old Lion playthrough, 2026-12-18: Tamsin's ask for the Lion's Fleet in years 10 and 11 had the same scene and the same words
        var (tc, w, c) = Asker(new Pursuit { Goal = "command_a_fleet", Request = AmbitionSystem.Command });
        var fleet = w.Fleets.Values.Where(f => f.OwnerId == c.HouseId).OrderBy(f => f.Id, StringComparer.Ordinal).First();
        c.Pursuit!.RequestArg = fleet.Id;
        string first = Body(tc, c);
        c.Pursuit.Deferred = true; w.Turn++;
        string again = Body(tc, c);
        string Quote(string body) => body[body.IndexOf('“')..(body.LastIndexOf('”') + 1)];
        Assert.NotEqual(Quote(first), Quote(again));
        Assert.Contains("year after you told her not yet", again);
        Assert.DoesNotContain("not yet", first);
    }
}
