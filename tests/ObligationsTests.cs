using Praetoria.Core;
using Praetoria.Core.Data;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;
using Praetoria.Core.Systems;
using Xunit;

namespace Praetoria.Tests;

/// <summary>What your house has promised and is owed, on You (docs/QOL_PLAYTEST.md, item 22): every word on a vote given or taken, every
/// repeal promised, the favours either way, each with where it stands.</summary>
public class ObligationsTests
{
    private static readonly ContentDatabase Content = ContentLoader.LoadFromDirectory(ContentLocator.FindContentDir());
    private static (World w, House mine, House a, House b) Start()
    {
        var w = WorldBuilder.FromScenario(ScenarioLoader.LoadFromContent(ContentLocator.FindContentDir(), "the_old_lion"), 7UL);
        new TurnController(w, Content); w.Turn = 5;
        var mine = w.House(w.Protagonist!.HouseId)!;
        var others = w.Houses.Values.Where(h => h.Id != mine.Id && !World.Outsider(h.Id) && !w.Foreign(h.Id) && !WealthSystem.Apart(w, h.Id, mine.Id) && Economy.HeadOf(w, h) != null)
            .OrderBy(h => h.Id, StringComparer.Ordinal).ToList();
        return (w, mine, others[0], others[1]);
    }
    private static Motion Open(World w, House by, string id)
    {
        var kind = Content.Motions.Defs.First(d => d.Target is not ("house" or "region" or "nation" or "edict"));
        var m = new Motion { Id = id, Kind = kind.Id, ProposerHouseId = by.Id, ProposedTurn = w.Turn }; w.Motions.Add(m); Assert.True(m.Open); return m;
    }

    [Fact]
    public void Nothing_promised_is_an_empty_list()
    {
        var (w, _, _, _) = Start();
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WealthSystem.FavourPrefix)).ToList()) w.WorldCounters.Remove(k);
        w.VotePledges.Clear();
        Assert.Empty(Obligations.Of(w, Content));
    }

    [Fact]
    public void A_word_on_a_vote_says_whether_the_house_vote_keeps_it()
    {
        var (w, mine, a, b) = Start(); var m = Open(w, a, "m_test");
        w.VotePledges.Add(new VotePledge { ByHouseId = mine.Id, ToHouseId = a.Id, MotionId = m.Id, Side = 1, Turn = w.Turn }); m.Votes[mine.Id] = 1;
        var o = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.YourVote);
        Assert.Equal(a.Id, o.HouseId); Assert.Equal("good", o.Tone);
        Assert.StartsWith("Your vote for ", o.What); Assert.EndsWith($"promised to {a.Name}", o.What);
        Assert.Contains("kept at the count", o.Status);
        m.Votes[mine.Id] = -1;
        o = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.YourVote);
        Assert.Equal("warn", o.Tone); Assert.Contains("broken at the count unless you vote for it", o.Status);
        m.Votes.Remove(mine.Id);
        Assert.Contains("has not voted on it", Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.YourVote).Status);
        // a word given to you
        w.VotePledges.Add(new VotePledge { ByHouseId = b.Id, ToHouseId = mine.Id, MotionId = m.Id, Side = -1, Turn = w.Turn }); m.Votes[b.Id] = -1;
        var theirs = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.TheirVote);
        Assert.Equal($"{b.Name} promised its vote against {Obligations.MotionName(w, m, Content)}", theirs.What); Assert.Equal("good", theirs.Tone);
        // once the motion is counted the word is judged and gone from the list
        m.ResolvedTurn = w.Turn; m.Resolved = true;
        Assert.DoesNotContain(Obligations.Of(w, Content), x => x.Kind is Obligations.YourVote or Obligations.TheirVote);
    }

    [Fact]
    public void Favours_either_way_say_when_they_are_called_and_when_forgotten()
    {
        var (w, mine, a, b) = Start();
        foreach (var k in w.WorldCounters.Keys.Where(k => k.StartsWith(WealthSystem.FavourPrefix)).ToList()) w.WorldCounters.Remove(k);
        w.WorldCounters[WealthSystem.FavourKey(mine.Id, a.Id)] = 3; w.WorldCounters[WealthSystem.FavourKey(b.Id, mine.Id)] = 4;
        var list = Obligations.Of(w, Content);
        var owe = Assert.Single(list, x => x.Kind == Obligations.YouOwe); var owed = Assert.Single(list, x => x.Kind == Obligations.OwedYou);
        Assert.Equal($"Your house owes {a.Name} a favour, since year 3", owe.What); Assert.Equal(3 + WealthSystem.FavourYears, owe.Due);
        Assert.Contains($"no longer spoken of in year {3 + WealthSystem.FavourYears}", owe.Status);
        Assert.Equal($"{b.Name} owes your house a favour, since year 4", owed.What); Assert.Contains("the next motion your house moves", owed.Status);
        // its motion before the Senate calls the favour in
        var m = Open(w, a, "m_called");
        owe = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.YouOwe);
        Assert.Equal("warn", owe.Tone); Assert.Contains("Called in at the count of its motion", owe.Status); Assert.Contains(Obligations.MotionName(w, m, Content), owe.Status);
        // yours spends what is owed you
        Open(w, mine, "m_mine");
        Assert.Contains("votes for your motion now before the Senate", Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.OwedYou).Status);
        // what you owe first, then what is owed you
        list = Obligations.Of(w, Content);
        Assert.True(list.FindIndex(x => x.Kind == Obligations.YouOwe) < list.FindIndex(x => x.Kind == Obligations.OwedYou));
    }

    [Fact]
    public void A_repeal_promised_says_from_when_and_by_when_and_the_word_to_the_bench_is_listed()
    {
        var (w, mine, a, _) = Start();
        var law = SenateActs.Of(w).Laws.First();
        w.WorldCounters[VoteMarks.RepealKey(a.Id, law.Id, law.DefaultOption.Id)] = w.Turn;
        var o = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.Repeal);
        Assert.StartsWith("Move the repeal of ", o.What); Assert.EndsWith($"promised to {a.Name}", o.What);
        Assert.Equal(w.Turn + VoteMarks.RepealYears - 1, o.Due);
        Assert.Contains($"by year {o.Due}", o.Status);
        w.WorldCounters[VoteMarks.StandKey(a.Id)] = w.Turn;
        var stand = Assert.Single(Obligations.Of(w, Content), x => x.Kind == Obligations.Stand);
        Assert.Contains($"that {a.Name} votes in", stand.What);
        Assert.All(Obligations.Of(w, Content), x => { Assert.DoesNotContain("—", x.What + x.Status); Assert.DoesNotContain("(s)", x.What + x.Status); });
    }
}
