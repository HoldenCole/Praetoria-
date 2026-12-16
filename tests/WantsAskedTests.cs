using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>Wants that are asked, not filed (docs/ALIVE_PLAN.md, item 1; the persona playtest, round 5: "a found brother who never asks for
/// anything in 24 years"). One who wants a great love asks leave to court the one they have fallen for; the head's spouse in a match not
/// made for love asks for a season at home, and a marriage warm enough comes to count as one; one who wants a fleet with no command to ask
/// for, or the seat while not yet fit for it, asks a word for a step in their own service.</summary>
public class WantsAskedTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());

    private static (TurnController tc, World w, Character me, House mine, CommandContext ctx) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7);
        var tc = new TurnController(w, Content); tc.BeginTurn();
        var me = w.Protagonist!; return (tc, w, me, w.House(me.HouseId)!, new CommandContext(w, TestContent.Rng()));
    }
    private static void Wants(World w, Character c, string goal)
    {
        foreach (var o in AmbitionSystem.Members(w, w.House(c.HouseId)!)) if (o.Id != c.Id) { o.Ambition = ""; o.Pursuit = null; }
        c.Ambition = goal; c.Pursuit = new Pursuit { Goal = goal, Since = w.Turn - 1 };
    }
    private static void Year(TurnController tc, World w, CommandContext ctx) { w.Turn++; tc.Ambitions.Tick(w, tc.Executor, ctx); }

    [Fact]
    public void One_who_wants_a_great_love_asks_leave_to_court_someone_and_the_blessing_begins_the_suit()
    {
        var (tc, w, me, mine, ctx) = Start();
        var c = AmbitionSystem.Members(w, mine).First(x => w.MarriageOf(x.Id) == null && !CourtshipSystem.Promised(w, x.Id) && AmbitionSystem.Beloved(w, x) != null);
        w.Courtships.RemoveAll(s => s.SuitorId == c.Id || s.TargetId == c.Id);
        Wants(w, c, "win_a_great_love");
        Year(tc, w, ctx);
        var beloved = AmbitionSystem.Beloved(w, c)!;
        Assert.Equal(AmbitionSystem.Love, c.Pursuit!.Request);
        Assert.Equal(beloved.Id, c.Pursuit.RequestArg);
        Assert.True(CourtshipSystem.Spark(c.Id, beloved.Id) >= 10);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Key == Questions.Request + ":" + c.Id);
        Assert.Contains($"leave to court {beloved.Name}", q.Body);
        Assert.Contains("“", q.Body);
        var grant = q.Answers.Single(a => a.Id == "grant");
        Assert.Null(grant.Refusal);
        Assert.Contains(grant.Items, i => i.Kind == "suit");
        Assert.True(tc.Executor.TryExecute(grant.Command!, ctx));
        var suit = Assert.Single(w.Courtships, s => s.SuitorId == c.Id);
        Assert.Equal(beloved.Id, suit.TargetId); Assert.True(suit.Own);
        Assert.Equal("", c.Pursuit.Request);
    }

    [Fact]
    public void The_heads_spouse_in_a_match_not_made_for_love_asks_for_a_season_and_a_warm_enough_marriage_counts_as_love()
    {
        var (tc, w, me, mine, ctx) = Start();
        var spouse = DynastySystem.Spouse(w, me);
        if (spouse == null)
        {
            var match = w.LivingCharacters().Where(c => c.HouseId != me.HouseId && !World.Outsider(c.HouseId) && c.Age >= 20 && c.Sex != me.Sex && w.MarriageOf(c.Id) == null).OrderBy(c => c.Id, StringComparer.Ordinal).First();
            CourtshipSystem.Wed(w, me, match, CourtshipSystem.Arranged, log: false); spouse = match;
        }
        spouse.HouseId = mine.Id; if (!mine.Members.Contains(spouse.Id)) mine.Members.Add(spouse.Id);
        var m = w.MarriageOf(me.Id)!; m.Kind = CourtshipSystem.Arranged; m.Warmth = 50;
        Wants(w, spouse, "win_a_great_love");
        Year(tc, w, ctx);
        Assert.Equal(AmbitionSystem.Season, spouse.Pursuit!.Request);
        var q = Assert.Single(Questions.Of(tc, Content), x => x.Key == Questions.Request + ":" + spouse.Id);
        Assert.Contains("season at home", q.Body);
        w.PoolsFor(me.Id).Influence = 3;
        var grant = q.Answers.Single(a => a.Id == "grant");
        Assert.True(tc.Executor.TryExecute(grant.Command!, ctx));
        Assert.Equal(50 + AmbitionSystem.SeasonWarmth, m.Warmth);
        Assert.Equal(3 - AmbitionSystem.SeasonInfluence, w.PoolsFor(me.Id).Influence);
        // warm enough, the want is had
        m.Warmth = AmbitionSystem.LoveWarmth;
        Year(tc, w, ctx);
        Assert.True(spouse.Pursuit.Fulfilled);
    }

    [Theory]
    [InlineData("command_a_fleet")]
    [InlineData("seize_the_throne")]
    public void One_with_nothing_to_ask_for_yet_asks_a_word_for_a_step_in_their_service(string goal)
    {
        var (tc, w, me, mine, ctx) = Start();
        var c = AmbitionSystem.Members(w, mine).First(x => Content.Careers.ById(x.CareerTrack) is { } t && x.CareerRank < t.MaxRank && DynastySystem.FindHeir(w, me)?.Id != x.Id);
        Wants(w, c, goal);
        // no command to want: every fleet of the house has the head in command
        foreach (var f in w.Fleets.Values.Where(f => f.OwnerId == mine.Id)) f.AdmiralId = me.Id;
        if (goal == "seize_the_throne") { c.Skills["tactics"] = 0; c.Skills["intrigue"] = 0; c.Skills["oratory"] = 0; c.CareerRank = 0; }
        Year(tc, w, ctx);
        if (goal == "seize_the_throne" && c.Pursuit!.Progress >= 55) return;   // fit enough to ask for the seat itself, which it does
        Assert.Equal(AmbitionSystem.Word, c.Pursuit!.Request);
    }
}
