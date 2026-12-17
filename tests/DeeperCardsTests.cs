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
        Assert.Contains("The last time she asked, you told her not yet.", body);
        Assert.DoesNotContain("has not asked you", body);
        Assert.DoesNotContain("a step toward", body);   // a season at home is not a step toward an ambition
    }
}
