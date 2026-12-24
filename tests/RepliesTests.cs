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
                    Assert.True(r.By.Length == 0 || r.By == Replies.Nobody || def.Roles.Any(x => x.Name == r.By), def.Id);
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

    [Fact]
    public void WhatYouDid_IsBroughtUpOnce_WhenYouMeetAgain()
    {
        var w = New(); var me = w.Protagonist!; var foe = Other(w); foe.Age = Math.Max(foe.Age, 30);
        FiredEvent Of(string id, string role) => new(Content.Event(id)!, new Binding(me.Id).With(role, foe.Id));
        // the first report whose answer moves its one person far, and whose chronicle line names them
        var def = Content.Events.First(e => e.Roles.Count == 1 && StartPlot.NameOf(e) == null && FamilyThread.NameOf(e) == null && e.Choices.Any(Deep));
        var pick = def.Choices.First(Deep); string role = def.Roles[0].Name;
        bool Deep(Choice c) => c.Effects.OfType<AdjustRelationshipEffect>().Any(r => r.To == "self" && r.From != "self" && Math.Abs(r.Delta) >= Recollection.Deep) && c.Effects.OfType<LogEffect>().Any(l => l.Text.Contains(".name}") && !l.Text.StartsWith("{self"));
        Recollection.Keep(w, Content, Of(def.Id, role), pick.Id);
        var kept = Assert.Single(foe.Recalls); Assert.DoesNotContain("{", kept.Line);
        var next = Content.Events.First(e => e.Id != def.Id && e.Roles.Count == 1 && StartPlot.NameOf(e) == null && FamilyThread.NameOf(e) == null && Content.Campaigns.ChapterOf(e.Id) == null);
        var met = Of(next.Id, next.Roles[0].Name);
        Assert.Null(Recollection.For(w, Content, met));                  // too soon
        w.Turn += Recollection.After;
        Assert.Same(kept, Recollection.For(w, Content, met)!.Value.What);
        Recollection.Told(w, Content, met);
        Assert.Same(kept, Recollection.For(w, Content, met)!.Value.What);   // still there when the report is read again
        w.Turn++; Assert.Null(Recollection.For(w, Content, met));
        var back = SaveSystem.Deserialize(SaveSystem.Serialize(w)); Assert.Equal(kept.Line, back.Char(foe.Id)!.Recalls.Single().Line);
    }

    [Fact]
    public void InAFewGames_SomebodyBringsSomethingUp()
    {
        int said = 0, years = 0;
        foreach (var start in new[] { "the_circling_heir", "the_new_man" })
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, start), 11); var tc = new TurnController(w, Content); tc.BeginTurn();
            for (int y = 0; y < 15; y++, years++)
            {
                foreach (var b in tc.Briefing.Where(b => !b.Resolved).ToList())
                {
                    if (Recollection.For(w, Content, b.Fired) != null) said++;
                    foreach (var o in tc.Offer(b).Where(o => o.Available)) if (tc.Resolve(b, o.Choice.Id)) break;
                }
                tc.EndTurn(); tc.BeginTurn();
            }
        }
        Assert.InRange(said, 2, years);
    }

    [Fact]
    public void AKinsmanGoneOver_IsAlwaysAScene_TheYearAfter()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(Root, "the_circling_heir"), seed); var tc = new TurnController(w, Content); tc.BeginTurn();
            var me = w.Protagonist!; var kin = w.Characters.Values.First(c => c.Alive && c.HouseId == me.HouseId && c.Id != me.Id && c.Age >= 18);
            var to = w.Characters.Values.First(c => c.Alive && c.HouseId != me.HouseId && w.House(c.HouseId) != null);
            FamilySystem.Defect(w, kin, to, w.House(me.HouseId)!);
            tc.EndTurn(); tc.BeginTurn();
            Assert.Contains(tc.Briefing, b => b.Fired.Def.Id == "the_kin_who_left" && b.Fired.Binding.All.Values.Contains(kin.Id));
        }
    }
}
