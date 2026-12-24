using Praetoria.Core.Data;
using Praetoria.Core.Events;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>The person in a report answers back (docs/EVENTS.md, "They answer").</summary>
public class RepliesTests
{
    private static readonly string Root = ContentLocator.FindContentDir();
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(Root);
    private static World New() => WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_old_lion"), 5);

    /// <summary>A bare report with one answer that moves the other's opinion by so much.</summary>
    private static FiredEvent Asked(World w, Character who, int delta) =>
        new(new EventDef { Id = "test_ask", Choices = new[] { new Choice { Id = "yes", Effects = new IEffect[] { new AdjustRelationshipEffect("other", Binding.Self, delta) } } } },
            new Binding(w.ProtagonistId).With("other", who.Id));

    private static Character Other(World w) => w.Characters.Values.First(c => c.Alive && c.Id != w.ProtagonistId && c.Age >= 30);

    [Fact]
    public void WhoeverTheAnswerMoved_SaysSo_WithTheFaceToMatch_AndNeverTheSameLineTwice()
    {
        var w = New(); var who = Other(w); var said = new HashSet<string>();
        for (int i = 0; i < 40; i++)
        {
            w.Turn = 1 + i;
            if (Replies.To(w, Content, Asked(w, who, -5), "yes") is not { } r) { Assert.True(i >= 6); break; }   // the pool runs out before a line comes back
            Assert.Equal(who.Id, r.Id); Assert.Equal("proud", r.Mood); Assert.True(said.Add(r.Says), r.Says);
        }
        Assert.True(said.Count >= 6);
        Assert.Equal("warm", Replies.To(w, Content, Asked(w, who, 20), "yes")!.Mood);
        Assert.Equal("stern", Replies.To(w, Content, Asked(w, who, -20), "yes")!.Mood);
    }

    [Fact]
    public void NobodySpeaks_WhereTheAnswerMovedNobody_OrTheyAreDead()
    {
        var w = New(); var who = Other(w);
        Assert.Null(Replies.To(w, Content, Asked(w, who, 1), "yes"));
        who.Alive = false; Assert.Null(Replies.To(w, Content, Asked(w, who, 20), "yes"));
    }

    [Fact]
    public void EveryWrittenReply_IsForAnAnswerOfItsReport_BySomeoneInIt()
    {
        int n = 0;
        foreach (var def in Content.Events)
            if (Content.Text(def.Id) is { Replies.Count: > 0 } t)
                foreach (var (choice, r) in t.Replies)
                {
                    n++; Assert.NotNull(def.Choice(choice)); Assert.False(string.IsNullOrWhiteSpace(r.Says));
                    Assert.True(r.By.Length == 0 || def.Roles.Any(x => x.Name == r.By), def.Id);
                    Assert.Contains(r.Mood, new[] { "", "calm", "warm", "proud", "stern" });
                    Assert.DoesNotContain("—", r.Says);
                }
        Assert.True(n >= 120, n.ToString());
    }

    [Fact]
    public void TheReply_IsKeptWithTheReport_WhenTheYearIsSavedHalfway()
    {
        var w = New(); var tc = new TurnController(w, Content); tc.BeginTurn(); var who = Other(w);
        for (int y = 0; y < 12; y++)
        {
            foreach (var b in tc.Briefing.Where(b => !b.Resolved).ToList())
                foreach (var o in tc.Offer(b).Where(o => o.Available)) if (tc.Resolve(b, o.Choice.Id)) break;
            if (tc.Briefing.FirstOrDefault(b => b.Reply != null) is { } heard)
            {
                var back = new TurnController(SaveSystem.Deserialize(tc.SaveMidYear()), Content); back.Resume();
                Assert.Equal(heard.Reply, back.Briefing.First(b => b.Fired.Def.Id == heard.Fired.Def.Id).Reply);
                return;
            }
            tc.EndTurn(); tc.BeginTurn();
        }
        Assert.Fail("nobody answered in twelve years");
    }

    [Fact]
    public void APeaceIsAskedAbout_WithTheSiegeItWouldLift()
    {
        var w = New(); var me = w.Protagonist!; var foe = w.Characters.Values.First(c => c.Alive && c.HouseId != me.HouseId && w.House(c.HouseId) is { } h && Economy.HeadOf(w, h)?.Id == c.Id && w.HoldingsOf(h.Id).Any());
        var def = Content.Event("the_envoy_of_peace")!; var fired = new FiredEvent(def, new Binding(me.Id).With("envoy", foe.Id));
        Assert.Null(PeaceAsk.For(w, fired, "accept_peace"));   // no war, nothing to ask
        w.Wars.Add(new War { HouseA = me.HouseId, HouseB = foe.HouseId, ScoreA = 5, ScoreB = 2 });
        var world = w.HoldingsOf(foe.HouseId).First();
        w.Sieges[world.Id] = new Siege { HoldingId = world.Id, BesiegerId = me.HouseId, Turns = 1, Required = 2 };
        var ask = PeaceAsk.For(w, fired, "accept_peace")!.Value;
        Assert.Contains("5 to 2", ask.Text); Assert.Contains(world.Name, ask.Text); Assert.Contains("1 more year", ask.Text);
        Assert.Null(PeaceAsk.For(w, fired, "refuse_terms"));
    }
}
